using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CoopGame.Editor.AssetOrganizer
{
    [Serializable]
    public sealed class AssetOrganizerExclusionEntry
    {
        public string path;
        public string guid;
        public bool isFolder;
    }

    [Serializable]
    internal sealed class AssetOrganizerExclusionData
    {
        public List<AssetOrganizerExclusionEntry> entries = new List<AssetOrganizerExclusionEntry>();
    }

    /// <summary>
    /// Persists excluded files and folders for Asset Folder Organizer in ProjectSettings.
    /// </summary>
    public sealed class AssetOrganizerExclusionStore
    {
        public const string StorageRelativePath = "ProjectSettings/AssetOrganizerExclusions.json";

        private static AssetOrganizerExclusionStore _shared;

        private readonly List<AssetOrganizerExclusionEntry> _entries = new List<AssetOrganizerExclusionEntry>();
        private readonly HashSet<string> _excludedAssetGuids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _excludedAssetPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> _excludedFolderPaths = new List<string>();
        private readonly List<string> _excludedFolderPrefixes = new List<string>();

        private bool _isLoaded;
        private bool _cacheDirty = true;

        public static AssetOrganizerExclusionStore Shared
        {
            get
            {
                if (_shared == null)
                {
                    _shared = new AssetOrganizerExclusionStore();
                }

                _shared.EnsureLoaded();
                return _shared;
            }
        }

        public IReadOnlyList<AssetOrganizerExclusionEntry> Entries => _entries;

        public void EnsureLoaded()
        {
            if (!_isLoaded)
            {
                Load();
            }
        }

        public void Load()
        {
            _entries.Clear();
            _cacheDirty = true;
            _isLoaded = true;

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
                    AssetOrganizerExclusionData data = JsonUtility.FromJson<AssetOrganizerExclusionData>(json);
                    if (data?.entries != null)
                    {
                        for (int i = 0; i < data.entries.Count; i++)
                        {
                            AssetOrganizerExclusionEntry entry = data.entries[i];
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
            catch (Exception ex)
            {
                Debug.LogWarning($"[AssetOrganizer] Не удалось прочитать {StorageRelativePath}: {ex.Message}");
            }

            RefreshMovedPaths(saveIfChanged: false);
            RebuildLookupCache();
        }

        public void Save()
        {
            try
            {
                string fullPath = GetStorageFullPath();
                string dir = Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                var data = new AssetOrganizerExclusionData
                {
                    entries = new List<AssetOrganizerExclusionEntry>(_entries)
                };

                string json = JsonUtility.ToJson(data, prettyPrint: true);
                File.WriteAllText(fullPath, json);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[AssetOrganizer] Не удалось сохранить {StorageRelativePath}: {ex.Message}");
            }
        }

        public bool AddPath(string rawPath)
        {
            EnsureLoaded();

            string normalized = NormalizeAssetPath(rawPath);
            if (!IsValidProjectPath(normalized))
            {
                return false;
            }

            bool isFolder = AssetDatabase.IsValidFolder(normalized);
            string guid = AssetDatabase.AssetPathToGUID(normalized) ?? string.Empty;

            for (int i = 0; i < _entries.Count; i++)
            {
                AssetOrganizerExclusionEntry existing = _entries[i];
                if (existing.isFolder != isFolder)
                {
                    continue;
                }

                if ((!string.IsNullOrEmpty(guid) && string.Equals(existing.guid, guid, StringComparison.OrdinalIgnoreCase)) ||
                    string.Equals(existing.path, normalized, StringComparison.OrdinalIgnoreCase))
                {
                    if (!string.Equals(existing.path, normalized, StringComparison.Ordinal) ||
                        (!string.IsNullOrEmpty(guid) && string.IsNullOrEmpty(existing.guid)))
                    {
                        existing.path = normalized;
                        existing.guid = guid;
                        _cacheDirty = true;
                        Save();
                    }

                    return false;
                }
            }

            _entries.Add(new AssetOrganizerExclusionEntry
            {
                path = normalized,
                guid = guid,
                isFolder = isFolder
            });

            SortEntries();
            _cacheDirty = true;
            Save();
            return true;
        }

        public bool RemoveAt(int index)
        {
            EnsureLoaded();

            if (index < 0 || index >= _entries.Count)
            {
                return false;
            }

            _entries.RemoveAt(index);
            _cacheDirty = true;
            Save();
            return true;
        }

        public void Clear()
        {
            EnsureLoaded();

            if (_entries.Count == 0)
            {
                return;
            }

            _entries.Clear();
            _cacheDirty = true;
            Save();
        }

        public void RefreshMovedPaths(bool saveIfChanged = true)
        {
            bool changed = false;

            for (int i = 0; i < _entries.Count; i++)
            {
                AssetOrganizerExclusionEntry entry = _entries[i];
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
            }
        }

        public bool IsExcluded(string assetPath, string assetGuid = null)
        {
            EnsureLoaded();

            if (_entries.Count == 0 || string.IsNullOrEmpty(assetPath))
            {
                return false;
            }

            if (_cacheDirty)
            {
                RebuildLookupCache();
            }

            if (!string.IsNullOrEmpty(assetGuid) && _excludedAssetGuids.Contains(assetGuid))
            {
                return true;
            }

            string normalized = NormalizeAssetPath(assetPath);
            if (_excludedAssetPaths.Contains(normalized))
            {
                return true;
            }

            for (int i = 0; i < _excludedFolderPrefixes.Count; i++)
            {
                if (normalized.StartsWith(_excludedFolderPrefixes[i], StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(normalized, _excludedFolderPaths[i], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        public bool ExistsInProject(AssetOrganizerExclusionEntry entry)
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
                    return entry.isFolder
                        ? AssetDatabase.IsValidFolder(livePath)
                        : File.Exists(ToFullDiskPath(livePath)) || AssetDatabase.LoadMainAssetAtPath(livePath) != null;
                }
            }

            if (string.IsNullOrEmpty(entry.path))
            {
                return false;
            }

            return entry.isFolder
                ? AssetDatabase.IsValidFolder(entry.path)
                : !string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(entry.path));
        }

        public static string NormalizeAssetPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return string.Empty;
            }

            return path.Trim().Replace('\\', '/').TrimEnd('/');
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

        private void RebuildLookupCache()
        {
            _excludedAssetGuids.Clear();
            _excludedAssetPaths.Clear();
            _excludedFolderPaths.Clear();
            _excludedFolderPrefixes.Clear();

            for (int i = 0; i < _entries.Count; i++)
            {
                AssetOrganizerExclusionEntry entry = _entries[i];
                if (entry.isFolder)
                {
                    if (!string.IsNullOrEmpty(entry.path))
                    {
                        _excludedFolderPaths.Add(entry.path);
                        _excludedFolderPrefixes.Add(entry.path + "/");
                    }
                }
                else
                {
                    if (!string.IsNullOrEmpty(entry.guid))
                    {
                        _excludedAssetGuids.Add(entry.guid);
                    }

                    if (!string.IsNullOrEmpty(entry.path))
                    {
                        _excludedAssetPaths.Add(entry.path);
                    }
                }
            }

            _cacheDirty = false;
        }

        private void SortEntries()
        {
            _entries.Sort((a, b) =>
            {
                if (a.isFolder != b.isFolder)
                {
                    return a.isFolder ? -1 : 1;
                }

                return string.Compare(a.path, b.path, StringComparison.OrdinalIgnoreCase);
            });
        }

        private static string GetStorageFullPath()
        {
            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? string.Empty;
            return Path.Combine(projectRoot, StorageRelativePath);
        }

        private static string ToFullDiskPath(string relativeAssetPath)
        {
            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? string.Empty;
            return Path.Combine(projectRoot, relativeAssetPath);
        }
    }
}
