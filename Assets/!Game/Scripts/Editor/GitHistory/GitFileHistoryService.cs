using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace CoopGame.Editor.GitHistory
{
    public enum GitLocalStatus
    {
        TrackedClean,
        Modified,
        Untracked
    }

    public sealed class GitFileHistoryEntry
    {
        public string CreatedAuthor { get; }
        public DateTime CreatedLocalTime { get; }
        public string ModifiedAuthor { get; }
        public DateTime ModifiedLocalTime { get; }
        public string LastCommitSubject { get; }
        public GitLocalStatus LocalStatus { get; }
        public bool HasCommitHistory { get; }

        public string CreatedDisplay { get; }
        public string ModifiedDisplay { get; }
        public GUIContent HoverTooltipContent { get; }

        public GitFileHistoryEntry(
            string createdAuthor,
            DateTime createdLocalTime,
            string modifiedAuthor,
            DateTime modifiedLocalTime,
            string lastCommitSubject,
            GitLocalStatus localStatus,
            bool hasCommitHistory)
        {
            CreatedAuthor = createdAuthor;
            CreatedLocalTime = createdLocalTime;
            ModifiedAuthor = modifiedAuthor;
            ModifiedLocalTime = modifiedLocalTime;
            LastCommitSubject = lastCommitSubject;
            LocalStatus = localStatus;
            HasCommitHistory = hasCommitHistory;

            if (hasCommitHistory)
            {
                CreatedDisplay = $"{createdAuthor} • {createdLocalTime.ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.InvariantCulture)}";
                ModifiedDisplay = $"{modifiedAuthor} • {modifiedLocalTime.ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.InvariantCulture)}";
            }
            else
            {
                CreatedDisplay = "Локальный файл (нет в Git)";
                ModifiedDisplay = "—";
            }

            string statusSuffix = localStatus switch
            {
                GitLocalStatus.Modified => "\nСтатус: есть локальные изменения",
                GitLocalStatus.Untracked => "\nСтатус: не добавлен в Git",
                _ => string.Empty
            };

            string commitLine = !string.IsNullOrEmpty(lastCommitSubject)
                ? $"\nКоммит: {lastCommitSubject}"
                : string.Empty;

            HoverTooltipContent = new GUIContent(
                string.Empty,
                $"Создал: {CreatedDisplay}\nИзменил: {ModifiedDisplay}{commitLine}{statusSuffix}");
        }
    }

    [InitializeOnLoad]
    public static class GitFileHistoryService
    {
        private static readonly ConcurrentDictionary<string, GitFileHistoryEntry> BulkCache =
            new ConcurrentDictionary<string, GitFileHistoryEntry>(StringComparer.OrdinalIgnoreCase);

        private static readonly ConcurrentDictionary<string, GitFileHistoryEntry> FollowCache =
            new ConcurrentDictionary<string, GitFileHistoryEntry>(StringComparer.OrdinalIgnoreCase);

        private static readonly ConcurrentDictionary<string, byte> PendingFollowPaths =
            new ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase);

        private static readonly SynchronizationContext MainThreadContext;

        private static volatile bool _isRefreshing;
        private static volatile bool _hasGitRepo = true;
        private static string _repoRoot;

        public static bool IsRefreshing => _isRefreshing;
        public static bool HasGitRepo => _hasGitRepo;

        private static DateTime _lastRefreshUtc = DateTime.MinValue;

        static GitFileHistoryService()
        {
            MainThreadContext = SynchronizationContext.Current;
            EditorApplication.focusChanged += OnEditorFocusChanged;
            RefreshAsync();
        }

        private static void OnEditorFocusChanged(bool hasFocus)
        {
            if (hasFocus && (DateTime.UtcNow - _lastRefreshUtc).TotalSeconds > 20)
            {
                RefreshAsync();
            }
        }

        [MenuItem("Tools/CoopGame/Git History/Refresh Cache", false, 50)]
        public static void RefreshAsync()
        {
            if (_isRefreshing)
            {
                return;
            }

            _isRefreshing = true;
            _lastRefreshUtc = DateTime.UtcNow;
            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? string.Empty;

            Task.Run(() => BuildCacheWorker(projectRoot));
        }

        public static bool TryGetHistory(string assetPath, out GitFileHistoryEntry entry)
        {
            entry = null;
            if (string.IsNullOrEmpty(assetPath))
            {
                return false;
            }

            string normalized = assetPath.Replace('\\', '/');
            if (FollowCache.TryGetValue(normalized, out entry))
            {
                return true;
            }

            return BulkCache.TryGetValue(normalized, out entry);
        }

        public static void RequestFollowLookupAsync(string assetPath)
        {
            if (!_hasGitRepo || string.IsNullOrEmpty(assetPath) || string.IsNullOrEmpty(_repoRoot))
            {
                return;
            }

            string normalized = assetPath.Replace('\\', '/');
            if (AssetDatabase.IsValidFolder(normalized) ||
                FollowCache.ContainsKey(normalized) ||
                !PendingFollowPaths.TryAdd(normalized, 0))
            {
                return;
            }

            string repoRootSnapshot = _repoRoot;
            Task.Run(() =>
            {
                try
                {
                    string output = RunGit(
                        repoRootSnapshot,
                        $"-c core.quotepath=false log --follow --format=\"%an|%at|%s\" -- \"{normalized}\"");

                    if (string.IsNullOrWhiteSpace(output))
                    {
                        return;
                    }

                    string[] lines = output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    if (lines.Length == 0)
                    {
                        return;
                    }

                    ParseCommitHeader(lines[0], out string modAuthor, out DateTime modTime, out string lastSubject);
                    ParseCommitHeader(lines[lines.Length - 1], out string crtAuthor, out DateTime crtTime, out _);

                    GitLocalStatus status = BulkCache.TryGetValue(normalized, out GitFileHistoryEntry existing)
                        ? existing.LocalStatus
                        : GitLocalStatus.TrackedClean;

                    FollowCache[normalized] = new GitFileHistoryEntry(
                        crtAuthor,
                        crtTime,
                        modAuthor,
                        modTime,
                        lastSubject,
                        status,
                        hasCommitHistory: true);

                    MainThreadContext?.Post(_ => InternalRepaint(), null);
                }
                finally
                {
                    PendingFollowPaths.TryRemove(normalized, out _);
                }
            });
        }

        private static void BuildCacheWorker(string workingDir)
        {
            try
            {
                if (string.IsNullOrEmpty(workingDir) || !Directory.Exists(workingDir))
                {
                    _hasGitRepo = false;
                    return;
                }

                string topLevel = RunGit(workingDir, "rev-parse --show-toplevel")?.Trim();
                if (string.IsNullOrEmpty(topLevel) || !Directory.Exists(topLevel))
                {
                    _hasGitRepo = false;
                    return;
                }

                _repoRoot = topLevel;
                _hasGitRepo = true;

                // 1) Local status for Assets
                var statusByPath = new Dictionary<string, GitLocalStatus>(StringComparer.OrdinalIgnoreCase);
                string statusOutput = RunGit(_repoRoot, "-c core.quotepath=false status --porcelain -- Assets");
                if (!string.IsNullOrEmpty(statusOutput))
                {
                    string[] statusLines = statusOutput.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    for (int i = 0; i < statusLines.Length; i++)
                    {
                        string line = statusLines[i];
                        if (line.Length < 4)
                        {
                            continue;
                        }

                        string code = line.Substring(0, 2);
                        string relPath = line.Substring(3).Trim().Trim('"').Replace('\\', '/');
                        if (relPath.EndsWith("/", StringComparison.Ordinal))
                        {
                            continue;
                        }

                        statusByPath[relPath] = code == "??"
                            ? GitLocalStatus.Untracked
                            : GitLocalStatus.Modified;
                    }
                }

                // 2) Full Assets commit log in one invocation
                string logOutput = RunGit(
                    _repoRoot,
                    "-c core.quotepath=false log --no-renames --name-status --format=\"@@@%an|%at|%s\" -- Assets");

                var tempEntries = new Dictionary<string, TempHistory>(StringComparer.OrdinalIgnoreCase);

                if (!string.IsNullOrEmpty(logOutput))
                {
                    string currentAuthor = string.Empty;
                    DateTime currentTime = DateTime.MinValue;
                    string currentSubject = string.Empty;

                    using (var reader = new StringReader(logOutput))
                    {
                        string line;
                        while ((line = reader.ReadLine()) != null)
                        {
                            if (line.StartsWith("@@@", StringComparison.Ordinal))
                            {
                                ParseCommitHeader(
                                    line.Substring(3),
                                    out currentAuthor,
                                    out currentTime,
                                    out currentSubject);
                                continue;
                            }

                            if (string.IsNullOrWhiteSpace(line))
                            {
                                continue;
                            }

                            int tabIdx = line.IndexOf('\t');
                            if (tabIdx <= 0 || tabIdx >= line.Length - 1)
                            {
                                continue;
                            }

                            string filePath = line.Substring(tabIdx + 1).Trim().Replace('\\', '/');
                            if (!tempEntries.TryGetValue(filePath, out TempHistory th))
                            {
                                // Commits arrive newest -> oldest: first seen is Modified
                                th = new TempHistory
                                {
                                    ModifiedAuthor = currentAuthor,
                                    ModifiedTime = currentTime,
                                    LastSubject = currentSubject,
                                    CreatedAuthor = currentAuthor,
                                    CreatedTime = currentTime
                                };
                                tempEntries[filePath] = th;
                            }
                            else
                            {
                                // Update Created as we walk backwards in time
                                th.CreatedAuthor = currentAuthor;
                                th.CreatedTime = currentTime;
                            }
                        }
                    }
                }

                BulkCache.Clear();
                FollowCache.Clear();

                foreach (KeyValuePair<string, TempHistory> kvp in tempEntries)
                {
                    GitLocalStatus status = statusByPath.TryGetValue(kvp.Key, out GitLocalStatus st)
                        ? st
                        : GitLocalStatus.TrackedClean;

                    TempHistory th = kvp.Value;
                    BulkCache[kvp.Key] = new GitFileHistoryEntry(
                        th.CreatedAuthor,
                        th.CreatedTime,
                        th.ModifiedAuthor,
                        th.ModifiedTime,
                        th.LastSubject,
                        status,
                        hasCommitHistory: true);
                }

                foreach (KeyValuePair<string, GitLocalStatus> kvp in statusByPath)
                {
                    if (!BulkCache.ContainsKey(kvp.Key))
                    {
                        BulkCache[kvp.Key] = new GitFileHistoryEntry(
                            string.Empty,
                            DateTime.MinValue,
                            string.Empty,
                            DateTime.MinValue,
                            string.Empty,
                            kvp.Value,
                            hasCommitHistory: false);
                    }
                }

                MainThreadContext?.Post(_ => InternalRepaint(), null);
            }
            catch (Exception)
            {
                _hasGitRepo = false;
            }
            finally
            {
                _isRefreshing = false;
            }
        }

        private static void InternalRepaint()
        {
            EditorApplication.RepaintProjectWindow();
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }

        private static void ParseCommitHeader(
            string header,
            out string author,
            out DateTime localTime,
            out string subject)
        {
            author = "Unknown";
            localTime = DateTime.MinValue;
            subject = string.Empty;

            int firstSep = header.IndexOf('|');
            if (firstSep < 0)
            {
                return;
            }

            int secondSep = header.IndexOf('|', firstSep + 1);
            author = header.Substring(0, firstSep);

            string unixStr = secondSep > firstSep
                ? header.Substring(firstSep + 1, secondSep - firstSep - 1)
                : header.Substring(firstSep + 1);

            if (long.TryParse(unixStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out long unixSec))
            {
                localTime = DateTimeOffset.FromUnixTimeSeconds(unixSec).LocalDateTime;
            }

            if (secondSep >= 0 && secondSep + 1 < header.Length)
            {
                subject = header.Substring(secondSep + 1);
            }
        }

        private static string RunGit(string workingDirectory, string arguments)
        {
            var psi = new ProcessStartInfo
            {
                FileName = "git",
                Arguments = arguments,
                WorkingDirectory = workingDirectory,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            using (Process proc = Process.Start(psi))
            {
                if (proc == null)
                {
                    return string.Empty;
                }

                string stdout = proc.StandardOutput.ReadToEnd();
                proc.WaitForExit(10000);
                return proc.ExitCode == 0 ? stdout : string.Empty;
            }
        }

        private sealed class TempHistory
        {
            public string CreatedAuthor;
            public DateTime CreatedTime;
            public string ModifiedAuthor;
            public DateTime ModifiedTime;
            public string LastSubject;
        }
    }
}
