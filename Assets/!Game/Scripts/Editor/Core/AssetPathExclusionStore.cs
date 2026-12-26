using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CoopGame.Editor.Core
{
    [Serializable]
    public sealed class AssetPathExclusionEntry
    {
        public string path;
        public string guid;
        public bool isFolder;
        public int scopeFlags;
    }

    [Serializable]
    internal sealed class AssetPathExclusionData
    {
        public List<AssetPathExclusionEntry> entries = new List<AssetPathExclusionEntry>();
    }

    public class AssetPathExclusionStore
    {
        private static readonly List<WeakReference<AssetPathExclusionStore>> ActiveStores =
            new List<WeakReference<AssetPathExclusionStore>>();

        private readonly string _storageRelativePath;
        private readonly string _logTag;
        private readonly List<AssetPathExclusionEntry> _entries = new List<AssetPathExclusionEntry>();
        private readonly Dictionary<string, int> _excludedAssetScopeByGuid =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> _excludedAssetScopeByPath =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly List<FolderPrefixRule> _excludedFolders = new List<FolderPrefixRule>();

        private bool _cacheDirty = true;

        public event Action Changed;

        public string StorageRelativePath => _storageRelativePath;
        public IReadOnlyList<AssetPathExclusionEntry> Entries => _entries;

        private readonly struct FolderPrefixRule
        {
            public readonly string FolderPath;
            public readonly string FolderPrefix;
            public readonly int ScopeFlags;

            public FolderPrefixRule(string folderPath, int scopeFlags)
            {
                FolderPath = folderPath;
                FolderPrefix = folderPath + "/";
                ScopeFlags = scopeFlags;
            }
        }

        public AssetPathExclusionStore(string storageRelativePath, string logTag)
        {
            _storageRelativePath = storageRelativePath;
            _logTag = string.IsNullOrWhiteSpace(logTag) ? "ExclusionStore" : logTag;
            RegisterStoreInstance(this);
        }

        public static void NotifyAssetsMovedGlobal()
        {
            for (int index = ActiveStores.Count - 1; index >= 0; index--)
            {
                if (!ActiveStores[index].TryGetTarget(out AssetPathExclusionStore store))
                {
                    ActiveStores.RemoveAt(index);
                    continue;
                }

                if (store._entries.Count > 0)
                {
                    store.RefreshMovedPaths(saveIfChanged: true);
                }
            }
        }

        public void Load()
        {
            _entries.Clear();
            _cacheDirty = true;

            string fullPath = GetStorageFullPath();
            if (!File.Exists(fullPath))
            {
                RebuildLookupCache();
                return;
            }

            try
            {
                string json = File.ReadAllText(fullPath);
                if (!string.IsNullOrWhiteSpace(json))
                {
                    AssetPathExclusionData loadedData = JsonUtility.FromJson<AssetPathExclusionData>(json);
                    if (loadedData != null && loadedData.entries != null)
                    {
                        for (int index = 0; index < loadedData.entries.Count; index++)
                        {
                            AssetPathExclusionEntry entry = loadedData.entries[index];
                            if (entry == null)
                            {
                                continue;
                            }

                            entry.path = NormalizeAssetPath(entry.path);
                            entry.guid = entry.guid?.Trim() ?? string.Empty;

                            if (string.IsNullOrEmpty(entry.path) && string.IsNullOrEmpty(entry.guid))
                            {
                                continue;
                            }

                            _entries.Add(entry);
                        }
                    }
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[{_logTag}] Не удалось прочитать {_storageRelativePath}: {exception.Message}");
            }

            RefreshMovedPaths(saveIfChanged: false);
            RebuildLookupCache();
        }

        public void Save()
        {
            try
            {
                string fullPath = GetStorageFullPath();
                string directoryPath = Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrEmpty(directoryPath) && !Directory.Exists(directoryPath))
                {
                    Directory.CreateDirectory(directoryPath);
                }

                AssetPathExclusionData data = new AssetPathExclusionData
                {
                    entries = new List<AssetPathExclusionEntry>(_entries)
                };

                string json = JsonUtility.ToJson(data, prettyPrint: true);
                File.WriteAllText(fullPath, json);
            }
            catch (Exception exception)
            {
                Debug.LogError($"[{_logTag}] Не удалось сохранить {_storageRelativePath}: {exception.Message}");
            }
        }

        public bool AddPath(string rawPath, int scopeFlags = 0)
        {
            string normalized = NormalizeAssetPath(rawPath);
            if (!IsValidProjectPath(normalized))
            {
                return false;
            }

            bool isFolder = AssetDatabase.IsValidFolder(normalized);
            string guid = AssetDatabase.AssetPathToGUID(normalized) ?? string.Empty;

            for (int index = 0; index < _entries.Count; index++)
            {
                AssetPathExclusionEntry existing = _entries[index];
                if (existing.isFolder != isFolder)
                {
                    continue;
                }

                bool matchesGuid = !string.IsNullOrEmpty(guid) &&
                                   string.Equals(existing.guid, guid, StringComparison.OrdinalIgnoreCase);
                bool matchesPath = string.Equals(existing.path, normalized, StringComparison.OrdinalIgnoreCase);
                if (matchesGuid || matchesPath)
                {
                    int mergedScope = MergeScopeFlags(existing.scopeFlags, scopeFlags);
                    bool metadataChanged = !string.Equals(existing.path, normalized, StringComparison.Ordinal) ||
                                           (!string.IsNullOrEmpty(guid) && string.IsNullOrEmpty(existing.guid)) ||
                                           existing.scopeFlags != mergedScope;
                    if (metadataChanged)
                    {
                        existing.path = normalized;
                        existing.guid = guid;
                        existing.scopeFlags = mergedScope;
                        _cacheDirty = true;
                        Save();
                        RaiseChanged();
                    }

                    return false;
                }
            }

            _entries.Add(new AssetPathExclusionEntry
            {
                path = normalized,
                guid = guid,
                isFolder = isFolder,
                scopeFlags = scopeFlags
            });

            SortEntries();
            _cacheDirty = true;
            Save();
            RaiseChanged();
            return true;
        }

        public void SetEntryScopeFlags(int index, int scopeFlags)
        {
            if (index < 0 || index >= _entries.Count)
            {
                return;
            }

            if (_entries[index].scopeFlags == scopeFlags)
            {
                return;
            }

            _entries[index].scopeFlags = scopeFlags;
            _cacheDirty = true;
            Save();
            RaiseChanged();
        }

        public bool RemoveAt(int index)
        {
            if (index < 0 || index >= _entries.Count)
            {
                return false;
            }

            _entries.RemoveAt(index);
            _cacheDirty = true;
            Save();
            RaiseChanged();
            return true;
        }

        public void Clear()
        {
            if (_entries.Count == 0)
            {
                return;
            }

            _entries.Clear();
            _cacheDirty = true;
            Save();
            RaiseChanged();
        }

        public void RefreshMovedPaths(bool saveIfChanged = true)
        {
            bool changed = false;

            for (int index = 0; index < _entries.Count; index++)
            {
                AssetPathExclusionEntry entry = _entries[index];
                if (!string.IsNullOrEmpty(entry.guid))
                {
                    string livePath = NormalizeAssetPath(AssetDatabase.GUIDToAssetPath(entry.guid));
                    if (!string.IsNullOrEmpty(livePath) &&
                        !string.Equals(livePath, entry.path, StringComparison.Ordinal))
                    {
                        entry.path = livePath;
                        entry.isFolder = AssetDatabase.IsValidFolder(livePath);
                        changed = true;
                    }
                }
                else if (!string.IsNullOrEmpty(entry.path))
                {
                    string resolvedGuid = AssetDatabase.AssetPathToGUID(entry.path);
                    if (!string.IsNullOrEmpty(resolvedGuid))
                    {
                        entry.guid = resolvedGuid;
                        entry.isFolder = AssetDatabase.IsValidFolder(entry.path);
                        changed = true;
                    }
                }
            }

            if (changed)
            {
                SortEntries();
                _cacheDirty = true;
                if (saveIfChanged)
                {
                    Save();
                }

                RaiseChanged();
            }
        }

        public bool IsExcluded(string assetPath, string assetGuid = null, int requiredScopeMask = 0)
        {
            if (_entries.Count == 0 || string.IsNullOrEmpty(assetPath))
            {
                return false;
            }

            if (_cacheDirty)
            {
                RebuildLookupCache();
            }

            if (!string.IsNullOrEmpty(assetGuid) &&
                _excludedAssetScopeByGuid.TryGetValue(assetGuid, out int guidScope) &&
                MatchesScope(guidScope, requiredScopeMask))
            {
                return true;
            }

            string normalized = NormalizeAssetPath(assetPath);
            if (_excludedAssetScopeByPath.TryGetValue(normalized, out int pathScope) &&
                MatchesScope(pathScope, requiredScopeMask))
            {
                return true;
            }

            for (int index = 0; index < _excludedFolders.Count; index++)
            {
                FolderPrefixRule folderRule = _excludedFolders[index];
                if (!MatchesScope(folderRule.ScopeFlags, requiredScopeMask))
                {
                    continue;
                }

                if (normalized.StartsWith(folderRule.FolderPrefix, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(normalized, folderRule.FolderPath, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        public bool ExistsInProject(AssetPathExclusionEntry entry)
        {
            if (entry == null)
            {
                return false;
            }

            if (!string.IsNullOrEmpty(entry.guid))
            {
                string livePath = AssetDatabase.GUIDToAssetPath(entry.guid);
                if (!string.IsNullOrEmpty(livePath))
                {
                    if (entry.isFolder)
                    {
                        return AssetDatabase.IsValidFolder(livePath);
                    }

                    return File.Exists(ToFullDiskPath(livePath)) || AssetDatabase.LoadMainAssetAtPath(livePath) != null;
                }
            }

            if (string.IsNullOrEmpty(entry.path))
            {
                return false;
            }

            if (entry.isFolder)
            {
                return AssetDatabase.IsValidFolder(entry.path);
            }

            return !string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(entry.path));
        }

        public static string NormalizeAssetPath(string rawPath)
        {
            if (string.IsNullOrWhiteSpace(rawPath))
            {
                return string.Empty;
            }

            string normalized = rawPath.Trim().Replace('\\', '/').TrimEnd('/');
            if (normalized.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
            {
                normalized = normalized.Substring(0, normalized.Length - 5);
            }

            return normalized;
        }

        public static bool IsValidProjectPath(string normalizedPath)
        {
            if (string.IsNullOrEmpty(normalizedPath))
            {
                return false;
            }

            if (!normalizedPath.Equals("Assets", StringComparison.OrdinalIgnoreCase) &&
                !normalizedPath.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return AssetDatabase.IsValidFolder(normalizedPath) ||
                   !string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(normalizedPath));
        }

        public static string ToFullDiskPath(string relativeAssetPath)
        {
            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? string.Empty;
            return Path.Combine(projectRoot, relativeAssetPath);
        }

        private static bool MatchesScope(int entryScopeFlags, int requiredScopeMask)
        {
            if (requiredScopeMask == 0 || entryScopeFlags == 0)
            {
                return true;
            }

            return (entryScopeFlags & requiredScopeMask) != 0;
        }

        private static int MergeScopeFlags(int existingFlags, int addedFlags)
        {
            if (existingFlags == 0 || addedFlags == 0)
            {
                return 0;
            }

            return existingFlags | addedFlags;
        }

        private static void RegisterStoreInstance(AssetPathExclusionStore store)
        {
            for (int index = ActiveStores.Count - 1; index >= 0; index--)
            {
                if (!ActiveStores[index].TryGetTarget(out AssetPathExclusionStore existing))
                {
                    ActiveStores.RemoveAt(index);
                    continue;
                }

                if (ReferenceEquals(existing, store))
                {
                    return;
                }
            }

            ActiveStores.Add(new WeakReference<AssetPathExclusionStore>(store));
        }

        private void RebuildLookupCache()
        {
            _excludedAssetScopeByGuid.Clear();
            _excludedAssetScopeByPath.Clear();
            _excludedFolders.Clear();

            for (int index = 0; index < _entries.Count; index++)
            {
                AssetPathExclusionEntry entry = _entries[index];
                if (entry.isFolder)
                {
                    if (!string.IsNullOrEmpty(entry.path))
                    {
                        _excludedFolders.Add(new FolderPrefixRule(entry.path, entry.scopeFlags));
                    }
                }
                else
                {
                    if (!string.IsNullOrEmpty(entry.guid))
                    {
                        _excludedAssetScopeByGuid[entry.guid] = entry.scopeFlags;
                    }

                    if (!string.IsNullOrEmpty(entry.path))
                    {
                        _excludedAssetScopeByPath[entry.path] = entry.scopeFlags;
                    }
                }
            }

            _cacheDirty = false;
        }

        private void SortEntries()
        {
            _entries.Sort(delegate(AssetPathExclusionEntry first, AssetPathExclusionEntry second)
            {
                if (first.isFolder != second.isFolder)
                {
                    return first.isFolder ? -1 : 1;
                }

                return string.Compare(first.path, second.path, StringComparison.OrdinalIgnoreCase);
            });
        }

        private string GetStorageFullPath()
        {
            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? string.Empty;
            return Path.Combine(projectRoot, _storageRelativePath);
        }

        private void RaiseChanged()
        {
            Changed?.Invoke();
        }
    }

    internal sealed class AssetPathExclusionMoveTracker : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths)
        {
            if (movedAssets != null && movedAssets.Length > 0)
            {
                AssetPathExclusionStore.NotifyAssetsMovedGlobal();
            }
        }
    }
}
