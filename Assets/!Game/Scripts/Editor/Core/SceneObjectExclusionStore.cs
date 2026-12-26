using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CoopGame.Editor.Core
{
    [Serializable]
    public sealed class SceneObjectExclusionEntry
    {
        public string globalObjectId;
        public string containerGuid;
        public string cachedContainerPath;
        public string cachedHierarchyPath;
        public string cachedName;
        public bool includeChildren;
    }

    [Serializable]
    public sealed class NamePatternExclusionEntry
    {
        public string pattern;
        public bool isPrefix;
        public bool enabled = true;
    }

    [Serializable]
    internal sealed class CombinedSceneExclusionData
    {
        public List<AssetPathExclusionEntry> assetEntries = new List<AssetPathExclusionEntry>();
        public List<SceneObjectExclusionEntry> objectEntries = new List<SceneObjectExclusionEntry>();
        public List<NamePatternExclusionEntry> patternEntries = new List<NamePatternExclusionEntry>();
    }

    public sealed class SceneExclusionLookup
    {
        private readonly HashSet<GameObject> _singleObjects = new HashSet<GameObject>();
        private readonly HashSet<GameObject> _subtreeRoots = new HashSet<GameObject>();
        private readonly HashSet<string> _globalObjectIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<NamePatternExclusionEntry> _activePatterns;
        private readonly SceneObjectExclusionStore _ownerStore;

        public SceneExclusionLookup(
            SceneObjectExclusionStore ownerStore,
            List<NamePatternExclusionEntry> activePatterns)
        {
            _ownerStore = ownerStore;
            _activePatterns = activePatterns;
        }

        public void RegisterResolvedObject(GameObject targetObject, bool includeChildren)
        {
            if (targetObject == null)
            {
                return;
            }

            if (includeChildren)
            {
                _subtreeRoots.Add(targetObject);
            }
            else
            {
                _singleObjects.Add(targetObject);
            }
        }

        public void RegisterRawGlobalId(string globalObjectId)
        {
            if (!string.IsNullOrEmpty(globalObjectId))
            {
                _globalObjectIds.Add(globalObjectId);
            }
        }

        public bool IsGameObjectExcluded(
            GameObject candidate,
            out bool excludeEntireSubtree,
            bool checkSourcePrefabAsset = true)
        {
            excludeEntireSubtree = false;
            if (candidate == null)
            {
                return false;
            }

            if (_subtreeRoots.Contains(candidate))
            {
                excludeEntireSubtree = true;
                return true;
            }

            if (_singleObjects.Contains(candidate))
            {
                return true;
            }

            if (MatchesNamePattern(candidate.name))
            {
                excludeEntireSubtree = true;
                return true;
            }

            if (checkSourcePrefabAsset && _ownerStore != null)
            {
                string sourcePath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(candidate);
                if (!string.IsNullOrEmpty(sourcePath) && _ownerStore.IsAssetExcluded(sourcePath))
                {
                    excludeEntireSubtree = true;
                    return true;
                }
            }

            return false;
        }

        public bool ContainsGlobalObjectId(string globalObjectId)
        {
            return !string.IsNullOrEmpty(globalObjectId) && _globalObjectIds.Contains(globalObjectId);
        }

        public bool MatchesNamePattern(string objectName)
        {
            if (string.IsNullOrEmpty(objectName) || _activePatterns == null || _activePatterns.Count == 0)
            {
                return false;
            }

            for (int index = 0; index < _activePatterns.Count; index++)
            {
                NamePatternExclusionEntry entry = _activePatterns[index];
                if (!entry.enabled || string.IsNullOrEmpty(entry.pattern))
                {
                    continue;
                }

                if (entry.isPrefix)
                {
                    if (objectName.StartsWith(entry.pattern, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
                else if (string.Equals(objectName, entry.pattern, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }
    }

    public sealed class SceneObjectExclusionStore
    {
        private readonly string _storageRelativePath;
        private readonly string _logTag;
        private readonly List<AssetPathExclusionEntry> _assetEntries = new List<AssetPathExclusionEntry>();
        private readonly List<SceneObjectExclusionEntry> _objectEntries = new List<SceneObjectExclusionEntry>();
        private readonly List<NamePatternExclusionEntry> _patternEntries = new List<NamePatternExclusionEntry>();

        private readonly HashSet<string> _excludedAssetGuids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _excludedAssetPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> _excludedFolderPaths = new List<string>();
        private readonly List<string> _excludedFolderPrefixes = new List<string>();
        private bool _cacheDirty = true;

        public event Action Changed;

        public string StorageRelativePath => _storageRelativePath;
        public IReadOnlyList<AssetPathExclusionEntry> AssetEntries => _assetEntries;
        public IReadOnlyList<SceneObjectExclusionEntry> ObjectEntries => _objectEntries;
        public IReadOnlyList<NamePatternExclusionEntry> PatternEntries => _patternEntries;

        public int TotalCount => _assetEntries.Count + _objectEntries.Count + _patternEntries.Count;

        public SceneObjectExclusionStore(string storageRelativePath, string logTag)
        {
            _storageRelativePath = storageRelativePath;
            _logTag = string.IsNullOrWhiteSpace(logTag) ? "SceneExclusions" : logTag;
        }

        public void Load()
        {
            _assetEntries.Clear();
            _objectEntries.Clear();
            _patternEntries.Clear();
            _cacheDirty = true;

            string fullPath = GetStorageFullPath();
            if (!File.Exists(fullPath))
            {
                RebuildAssetLookupCache();
                return;
            }

            try
            {
                string json = File.ReadAllText(fullPath);
                if (!string.IsNullOrWhiteSpace(json))
                {
                    CombinedSceneExclusionData data = JsonUtility.FromJson<CombinedSceneExclusionData>(json);
                    if (data != null)
                    {
                        if (data.assetEntries != null)
                        {
                            for (int index = 0; index < data.assetEntries.Count; index++)
                            {
                                AssetPathExclusionEntry entry = data.assetEntries[index];
                                if (entry == null)
                                {
                                    continue;
                                }

                                entry.path = AssetPathExclusionStore.NormalizeAssetPath(entry.path);
                                entry.guid = entry.guid?.Trim() ?? string.Empty;
                                if (!string.IsNullOrEmpty(entry.path) || !string.IsNullOrEmpty(entry.guid))
                                {
                                    _assetEntries.Add(entry);
                                }
                            }
                        }

                        if (data.objectEntries != null)
                        {
                            for (int index = 0; index < data.objectEntries.Count; index++)
                            {
                                SceneObjectExclusionEntry entry = data.objectEntries[index];
                                if (entry != null && !string.IsNullOrWhiteSpace(entry.globalObjectId))
                                {
                                    _objectEntries.Add(entry);
                                }
                            }
                        }

                        if (data.patternEntries != null)
                        {
                            for (int index = 0; index < data.patternEntries.Count; index++)
                            {
                                NamePatternExclusionEntry entry = data.patternEntries[index];
                                if (entry != null && !string.IsNullOrWhiteSpace(entry.pattern))
                                {
                                    entry.pattern = entry.pattern.Trim();
                                    _patternEntries.Add(entry);
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[{_logTag}] Не удалось прочитать {_storageRelativePath}: {exception.Message}");
            }

            RefreshMovedAssetPaths(saveIfChanged: false);
            RebuildAssetLookupCache();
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

                CombinedSceneExclusionData data = new CombinedSceneExclusionData
                {
                    assetEntries = new List<AssetPathExclusionEntry>(_assetEntries),
                    objectEntries = new List<SceneObjectExclusionEntry>(_objectEntries),
                    patternEntries = new List<NamePatternExclusionEntry>(_patternEntries)
                };

                string json = JsonUtility.ToJson(data, prettyPrint: true);
                File.WriteAllText(fullPath, json);
            }
            catch (Exception exception)
            {
                Debug.LogError($"[{_logTag}] Не удалось сохранить {_storageRelativePath}: {exception.Message}");
            }
        }

        public bool AddAssetPath(string rawAssetPath)
        {
            string normalized = AssetPathExclusionStore.NormalizeAssetPath(rawAssetPath);
            if (!AssetPathExclusionStore.IsValidProjectPath(normalized))
            {
                return false;
            }

            bool isFolder = AssetDatabase.IsValidFolder(normalized);
            string guid = AssetDatabase.AssetPathToGUID(normalized) ?? string.Empty;

            for (int index = 0; index < _assetEntries.Count; index++)
            {
                AssetPathExclusionEntry existing = _assetEntries[index];
                if (existing.isFolder != isFolder)
                {
                    continue;
                }

                if ((!string.IsNullOrEmpty(guid) && string.Equals(existing.guid, guid, StringComparison.OrdinalIgnoreCase)) ||
                    string.Equals(existing.path, normalized, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            _assetEntries.Add(new AssetPathExclusionEntry
            {
                path = normalized,
                guid = guid,
                isFolder = isFolder
            });

            _cacheDirty = true;
            Save();
            Changed?.Invoke();
            return true;
        }

        public bool AddSceneGameObject(GameObject targetObject, bool includeChildren)
        {
            if (targetObject == null)
            {
                return false;
            }

            GlobalObjectId identifier = GlobalObjectId.GetGlobalObjectIdSlow(targetObject);
            string identifierText = identifier.ToString();
            if (string.IsNullOrEmpty(identifierText) || identifier.identifierType == 0)
            {
                return false;
            }

            string containerGuid = identifier.assetGUID.ToString();
            string containerPath = AssetDatabase.GUIDToAssetPath(containerGuid) ?? targetObject.scene.path ?? string.Empty;
            string hierarchyPath = BuildHierarchyPath(targetObject.transform);

            for (int index = 0; index < _objectEntries.Count; index++)
            {
                SceneObjectExclusionEntry existing = _objectEntries[index];
                if (string.Equals(existing.globalObjectId, identifierText, StringComparison.Ordinal))
                {
                    if (includeChildren && !existing.includeChildren)
                    {
                        existing.includeChildren = true;
                        existing.cachedHierarchyPath = hierarchyPath;
                        existing.cachedName = targetObject.name;
                        existing.cachedContainerPath = containerPath;
                        Save();
                        Changed?.Invoke();
                        return true;
                    }

                    return false;
                }
            }

            _objectEntries.Add(new SceneObjectExclusionEntry
            {
                globalObjectId = identifierText,
                containerGuid = containerGuid,
                cachedContainerPath = containerPath,
                cachedHierarchyPath = hierarchyPath,
                cachedName = targetObject.name,
                includeChildren = includeChildren
            });

            Save();
            Changed?.Invoke();
            return true;
        }

        public bool AddGlobalObjectIdEntry(
            string globalObjectIdText,
            string containerPath,
            string hierarchyPath,
            string objectName,
            bool includeChildren = false)
        {
            if (string.IsNullOrWhiteSpace(globalObjectIdText))
            {
                return false;
            }

            for (int index = 0; index < _objectEntries.Count; index++)
            {
                if (string.Equals(_objectEntries[index].globalObjectId, globalObjectIdText, StringComparison.Ordinal))
                {
                    return false;
                }
            }

            string normalizedContainer = AssetPathExclusionStore.NormalizeAssetPath(containerPath);
            string containerGuid = string.IsNullOrEmpty(normalizedContainer)
                ? string.Empty
                : (AssetDatabase.AssetPathToGUID(normalizedContainer) ?? string.Empty);

            _objectEntries.Add(new SceneObjectExclusionEntry
            {
                globalObjectId = globalObjectIdText,
                containerGuid = containerGuid,
                cachedContainerPath = normalizedContainer,
                cachedHierarchyPath = hierarchyPath ?? objectName ?? string.Empty,
                cachedName = objectName ?? string.Empty,
                includeChildren = includeChildren
            });

            Save();
            Changed?.Invoke();
            return true;
        }

        public bool AddNamePattern(string rawPattern, bool isPrefix)
        {
            if (string.IsNullOrWhiteSpace(rawPattern))
            {
                return false;
            }

            string cleaned = rawPattern.Trim();
            if (cleaned.EndsWith("*", StringComparison.Ordinal))
            {
                cleaned = cleaned.TrimEnd('*');
                isPrefix = true;
            }

            if (string.IsNullOrEmpty(cleaned))
            {
                return false;
            }

            for (int index = 0; index < _patternEntries.Count; index++)
            {
                NamePatternExclusionEntry existing = _patternEntries[index];
                if (existing.isPrefix == isPrefix &&
                    string.Equals(existing.pattern, cleaned, StringComparison.OrdinalIgnoreCase))
                {
                    if (!existing.enabled)
                    {
                        existing.enabled = true;
                        Save();
                        Changed?.Invoke();
                        return true;
                    }

                    return false;
                }
            }

            _patternEntries.Add(new NamePatternExclusionEntry
            {
                pattern = cleaned,
                isPrefix = isPrefix,
                enabled = true
            });

            Save();
            Changed?.Invoke();
            return true;
        }

        public bool RemoveAssetAt(int index)
        {
            if (index < 0 || index >= _assetEntries.Count)
            {
                return false;
            }

            _assetEntries.RemoveAt(index);
            _cacheDirty = true;
            Save();
            Changed?.Invoke();
            return true;
        }

        public bool RemoveObjectAt(int index)
        {
            if (index < 0 || index >= _objectEntries.Count)
            {
                return false;
            }

            _objectEntries.RemoveAt(index);
            Save();
            Changed?.Invoke();
            return true;
        }

        public bool RemovePatternAt(int index)
        {
            if (index < 0 || index >= _patternEntries.Count)
            {
                return false;
            }

            _patternEntries.RemoveAt(index);
            Save();
            Changed?.Invoke();
            return true;
        }

        public void ClearAll()
        {
            if (TotalCount == 0)
            {
                return;
            }

            _assetEntries.Clear();
            _objectEntries.Clear();
            _patternEntries.Clear();
            _cacheDirty = true;
            Save();
            Changed?.Invoke();
        }

        public bool IsAssetExcluded(string assetPath, string assetGuid = null)
        {
            if (_assetEntries.Count == 0 || string.IsNullOrEmpty(assetPath))
            {
                return false;
            }

            if (_cacheDirty)
            {
                RebuildAssetLookupCache();
            }

            if (!string.IsNullOrEmpty(assetGuid) && _excludedAssetGuids.Contains(assetGuid))
            {
                return true;
            }

            string normalized = AssetPathExclusionStore.NormalizeAssetPath(assetPath);
            if (_excludedAssetPaths.Contains(normalized))
            {
                return true;
            }

            for (int index = 0; index < _excludedFolderPrefixes.Count; index++)
            {
                if (normalized.StartsWith(_excludedFolderPrefixes[index], StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(normalized, _excludedFolderPaths[index], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        public void RefreshMovedAssetPaths(bool saveIfChanged = true)
        {
            bool changed = false;

            for (int index = 0; index < _assetEntries.Count; index++)
            {
                AssetPathExclusionEntry entry = _assetEntries[index];
                if (!string.IsNullOrEmpty(entry.guid))
                {
                    string livePath = AssetPathExclusionStore.NormalizeAssetPath(AssetDatabase.GUIDToAssetPath(entry.guid));
                    if (!string.IsNullOrEmpty(livePath) &&
                        !string.Equals(livePath, entry.path, StringComparison.Ordinal))
                    {
                        entry.path = livePath;
                        entry.isFolder = AssetDatabase.IsValidFolder(livePath);
                        changed = true;
                    }
                }
            }

            for (int index = 0; index < _objectEntries.Count; index++)
            {
                SceneObjectExclusionEntry objectEntry = _objectEntries[index];
                if (!string.IsNullOrEmpty(objectEntry.containerGuid))
                {
                    string liveScenePath = AssetPathExclusionStore.NormalizeAssetPath(
                        AssetDatabase.GUIDToAssetPath(objectEntry.containerGuid));
                    if (!string.IsNullOrEmpty(liveScenePath) &&
                        !string.Equals(liveScenePath, objectEntry.cachedContainerPath, StringComparison.Ordinal))
                    {
                        objectEntry.cachedContainerPath = liveScenePath;
                        changed = true;
                    }
                }
            }

            if (changed)
            {
                _cacheDirty = true;
                if (saveIfChanged)
                {
                    Save();
                }
            }
        }

        public SceneExclusionLookup BuildLookupForScene(Scene targetScene)
        {
            string scenePath = targetScene.IsValid() ? targetScene.path : string.Empty;
            return BuildLookupForContainerPath(scenePath);
        }

        public SceneExclusionLookup BuildLookupForContainerPath(string containerAssetPath)
        {
            RefreshMovedAssetPaths(saveIfChanged: false);
            SceneExclusionLookup lookup = new SceneExclusionLookup(this, _patternEntries);

            if (_objectEntries.Count == 0)
            {
                return lookup;
            }

            string targetGuid = string.IsNullOrEmpty(containerAssetPath)
                ? string.Empty
                : (AssetDatabase.AssetPathToGUID(containerAssetPath) ?? string.Empty);

            List<GlobalObjectId> parsedIdentifiers = new List<GlobalObjectId>();
            List<SceneObjectExclusionEntry> matchedEntries = new List<SceneObjectExclusionEntry>();

            for (int index = 0; index < _objectEntries.Count; index++)
            {
                SceneObjectExclusionEntry entry = _objectEntries[index];
                lookup.RegisterRawGlobalId(entry.globalObjectId);

                if (!string.IsNullOrEmpty(targetGuid) &&
                    !string.IsNullOrEmpty(entry.containerGuid) &&
                    !string.Equals(targetGuid, entry.containerGuid, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (GlobalObjectId.TryParse(entry.globalObjectId, out GlobalObjectId parsed))
                {
                    parsedIdentifiers.Add(parsed);
                    matchedEntries.Add(entry);
                }
            }

            if (parsedIdentifiers.Count > 0)
            {
                UnityEngine.Object[] resolvedObjects = new UnityEngine.Object[parsedIdentifiers.Count];
                GlobalObjectId.GlobalObjectIdentifiersToObjectsSlow(parsedIdentifiers.ToArray(), resolvedObjects);

                for (int index = 0; index < resolvedObjects.Length; index++)
                {
                    GameObject resolvedGameObject = resolvedObjects[index] as GameObject;
                    if (resolvedGameObject == null && resolvedObjects[index] is Component resolvedComponent)
                    {
                        resolvedGameObject = resolvedComponent.gameObject;
                    }

                    if (resolvedGameObject != null)
                    {
                        SceneObjectExclusionEntry sourceEntry = matchedEntries[index];
                        sourceEntry.cachedName = resolvedGameObject.name;
                        sourceEntry.cachedHierarchyPath = BuildHierarchyPath(resolvedGameObject.transform);
                        lookup.RegisterResolvedObject(resolvedGameObject, sourceEntry.includeChildren);
                    }
                }
            }

            return lookup;
        }

        public GameObject TryResolveLiveObject(SceneObjectExclusionEntry entry, out bool isContainerLoaded)
        {
            isContainerLoaded = false;
            if (entry == null || string.IsNullOrEmpty(entry.globalObjectId))
            {
                return null;
            }

            if (!string.IsNullOrEmpty(entry.cachedContainerPath))
            {
                for (int sceneIndex = 0; sceneIndex < SceneManager.sceneCount; sceneIndex++)
                {
                    Scene loadedScene = SceneManager.GetSceneAt(sceneIndex);
                    if (loadedScene.isLoaded &&
                        string.Equals(loadedScene.path, entry.cachedContainerPath, StringComparison.OrdinalIgnoreCase))
                    {
                        isContainerLoaded = true;
                        break;
                    }
                }
            }

            if (!isContainerLoaded && !string.IsNullOrEmpty(entry.cachedContainerPath) &&
                entry.cachedContainerPath.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            if (!GlobalObjectId.TryParse(entry.globalObjectId, out GlobalObjectId parsed))
            {
                return null;
            }

            UnityEngine.Object resolved = GlobalObjectId.GlobalObjectIdentifierToObjectSlow(parsed);
            if (resolved is GameObject resolvedGameObject)
            {
                return resolvedGameObject;
            }

            if (resolved is Component resolvedComponent)
            {
                return resolvedComponent.gameObject;
            }

            return null;
        }

        public static string BuildHierarchyPath(Transform targetTransform)
        {
            if (targetTransform == null)
            {
                return string.Empty;
            }

            List<string> names = new List<string>();
            Transform current = targetTransform;
            while (current != null)
            {
                names.Add(current.name);
                current = current.parent;
            }

            names.Reverse();
            StringBuilder builder = new StringBuilder();
            for (int index = 0; index < names.Count; index++)
            {
                if (index > 0)
                {
                    builder.Append('/');
                }

                builder.Append(names[index]);
            }

            return builder.ToString();
        }

        private void RebuildAssetLookupCache()
        {
            _excludedAssetGuids.Clear();
            _excludedAssetPaths.Clear();
            _excludedFolderPaths.Clear();
            _excludedFolderPrefixes.Clear();

            for (int index = 0; index < _assetEntries.Count; index++)
            {
                AssetPathExclusionEntry entry = _assetEntries[index];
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

        private string GetStorageFullPath()
        {
            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? string.Empty;
            return Path.Combine(projectRoot, _storageRelativePath);
        }
    }
}
