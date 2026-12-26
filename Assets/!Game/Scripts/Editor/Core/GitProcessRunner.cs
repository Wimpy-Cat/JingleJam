using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace CoopGame.Editor.Core
{
    public readonly struct GitCommandResult
    {
        private readonly bool _succeeded;
        private readonly int _exitCode;
        private readonly string _standardOutput;
        private readonly string _standardError;
        private readonly bool _timedOut;

        public bool Succeeded => _succeeded;
        public int ExitCode => _exitCode;
        public string StandardOutput => _standardOutput;
        public string StandardError => _standardError;
        public bool TimedOut => _timedOut;

        public GitCommandResult(
            bool succeeded,
            int exitCode,
            string standardOutput,
            string standardError,
            bool timedOut)
        {
            _succeeded = succeeded;
            _exitCode = exitCode;
            _standardOutput = standardOutput ?? string.Empty;
            _standardError = standardError ?? string.Empty;
            _timedOut = timedOut;
        }
    }

    public sealed class GitRepositoryContext
    {
        private readonly string _repositoryRoot;
        private readonly string _unityProjectRoot;
        private readonly string _unitySubfolderPrefix;

        public string RepositoryRoot => _repositoryRoot;
        public string UnityProjectRoot => _unityProjectRoot;
        public string UnitySubfolderPrefix => _unitySubfolderPrefix;

        public GitRepositoryContext(string repositoryRoot, string unityProjectRoot, string unitySubfolderPrefix)
        {
            _repositoryRoot = repositoryRoot;
            _unityProjectRoot = unityProjectRoot;
            _unitySubfolderPrefix = unitySubfolderPrefix ?? string.Empty;
        }

        public string ToRepoRelativePath(string unityAssetPath)
        {
            if (string.IsNullOrWhiteSpace(unityAssetPath))
            {
                return string.Empty;
            }

            string normalized = unityAssetPath.Trim().Replace('\\', '/').TrimStart('/');
            if (string.IsNullOrEmpty(_unitySubfolderPrefix))
            {
                return normalized;
            }

            return $"{_unitySubfolderPrefix}{normalized}";
        }

        public bool TryToUnityAssetPath(string repoRelativePath, out string unityAssetPath)
        {
            unityAssetPath = string.Empty;
            if (string.IsNullOrWhiteSpace(repoRelativePath))
            {
                return false;
            }

            string normalized = UnquoteGitPath(repoRelativePath).Replace('\\', '/').TrimStart('/');
            if (!string.IsNullOrEmpty(_unitySubfolderPrefix))
            {
                if (!normalized.StartsWith(_unitySubfolderPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                normalized = normalized.Substring(_unitySubfolderPrefix.Length);
            }

            if (!normalized.Equals("Assets", StringComparison.OrdinalIgnoreCase) &&
                !normalized.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) &&
                !normalized.StartsWith("ProjectSettings/", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            unityAssetPath = normalized;
            return true;
        }

        public static string UnquoteGitPath(string rawPath)
        {
            if (string.IsNullOrEmpty(rawPath))
            {
                return string.Empty;
            }

            string trimmed = rawPath.Trim();
            if (trimmed.Length >= 2 && trimmed[0] == '"' && trimmed[trimmed.Length - 1] == '"')
            {
                return trimmed.Substring(1, trimmed.Length - 2);
            }

            return trimmed;
        }
    }

    public static class GitProcessRunner
    {
        public static string GetUnityProjectRootMainThread()
        {
            return Directory.GetParent(Application.dataPath)?.FullName ?? string.Empty;
        }

        public static bool TryResolveRepositoryContext(
            string unityProjectRoot,
            out GitRepositoryContext context,
            int timeoutMilliseconds = 5000)
        {
            context = null;
            if (string.IsNullOrWhiteSpace(unityProjectRoot) || !Directory.Exists(unityProjectRoot))
            {
                return false;
            }

            GitCommandResult result = RunGit(
                unityProjectRoot,
                "rev-parse --show-toplevel",
                timeoutMilliseconds);

            if (!result.Succeeded || string.IsNullOrWhiteSpace(result.StandardOutput))
            {
                return false;
            }

            string rawRepoRoot = result.StandardOutput.Trim();
            string fullRepoRoot;
            string fullUnityRoot;
            try
            {
                fullRepoRoot = Path.GetFullPath(rawRepoRoot).Replace('\\', '/').TrimEnd('/');
                fullUnityRoot = Path.GetFullPath(unityProjectRoot).Replace('\\', '/').TrimEnd('/');
            }
            catch (Exception)
            {
                return false;
            }

            if (!Directory.Exists(fullRepoRoot))
            {
                return false;
            }

            string prefix = string.Empty;
            if (fullUnityRoot.Length > fullRepoRoot.Length &&
                fullUnityRoot.StartsWith(fullRepoRoot + "/", StringComparison.OrdinalIgnoreCase))
            {
                prefix = fullUnityRoot.Substring(fullRepoRoot.Length + 1) + "/";
            }

            context = new GitRepositoryContext(fullRepoRoot, fullUnityRoot, prefix);
            return true;
        }

        public static GitCommandResult RunGit(
            string workingDirectory,
            string arguments,
            int timeoutMilliseconds = 10000)
        {
            try
            {
                ProcessStartInfo startInfo = CreateGitStartInfo(workingDirectory, arguments);
                using (Process process = Process.Start(startInfo))
                {
                    if (process == null)
                    {
                        return new GitCommandResult(false, -1, string.Empty, "Не удалось запустить процесс git.", false);
                    }

                    Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync();
                    Task<string> stderrTask = process.StandardError.ReadToEndAsync();

                    bool exited = process.WaitForExit(timeoutMilliseconds);
                    if (!exited)
                    {
                        TryKillProcess(process);
                        return new GitCommandResult(false, -1, string.Empty, "Превышено время ожидания git.", true);
                    }

                    Task.WaitAll(new Task[] { stdoutTask, stderrTask }, 2000);
                    string stdoutText = stdoutTask.IsCompleted ? stdoutTask.Result : string.Empty;
                    string stderrText = stderrTask.IsCompleted ? stderrTask.Result : string.Empty;
                    int exitCode = process.ExitCode;

                    return new GitCommandResult(exitCode == 0, exitCode, stdoutText, stderrText, false);
                }
            }
            catch (Exception exception)
            {
                return new GitCommandResult(false, -1, string.Empty, exception.Message, false);
            }
        }

        public static bool RunGitStreamingLines(
            string workingDirectory,
            string arguments,
            Action<string> handleLine,
            int timeoutMilliseconds = 20000)
        {
            if (handleLine == null)
            {
                return false;
            }

            try
            {
                ProcessStartInfo startInfo = CreateGitStartInfo(workingDirectory, arguments);
                using (Process process = Process.Start(startInfo))
                {
                    if (process == null)
                    {
                        return false;
                    }

                    Task<string> stderrTask = process.StandardError.ReadToEndAsync();
                    Task readerTask = Task.Run(delegate
                    {
                        string currentLine;
                        while ((currentLine = process.StandardOutput.ReadLine()) != null)
                        {
                            handleLine(currentLine);
                        }
                    });

                    bool exited = process.WaitForExit(timeoutMilliseconds);
                    if (!exited)
                    {
                        TryKillProcess(process);
                        return false;
                    }

                    Task.WaitAll(new Task[] { readerTask, stderrTask }, 3000);
                    return process.ExitCode == 0;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static ProcessStartInfo CreateGitStartInfo(string workingDirectory, string arguments)
        {
            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                FileName = "git",
                Arguments = arguments,
                WorkingDirectory = workingDirectory,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            startInfo.EnvironmentVariables["GIT_TERMINAL_PROMPT"] = "0";
            startInfo.EnvironmentVariables["GCM_INTERACTIVE"] = "never";
            startInfo.EnvironmentVariables["LC_ALL"] = "C.UTF-8";
            return startInfo;
        }

        private static void TryKillProcess(Process process)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill();
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
