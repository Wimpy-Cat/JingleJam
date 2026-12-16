using System;
using System.Collections.Generic;
using System.IO;
using CoopGame.Editor.AssetNaming;
using CoopGame.Editor.AssetOrganizer;
using CoopGame.Editor.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CoopGame.Editor.ScenePrefabBuilder
{
    public sealed class SceneInstanceEntry
    {
        public GameObject GameObject { get; }
        public int DuplicateIndex { get; }
        public string HierarchyKey { get; }
        public string HierarchyPath { get; }
        public string DisplayLabel { get; }

        public SceneInstanceEntry(GameObject go, int duplicateIndex, string hierarchyKey, string hierarchyPath)
        {
            GameObject = go;
            DuplicateIndex = duplicateIndex;
            HierarchyKey = hierarchyKey;
            HierarchyPath = hierarchyPath;
            DisplayLabel = $"{go.name}  [pos: {go.transform.position:F1}]";
        }
    }

    public sealed class ScenePrefabGroup
    {
        public string GroupKey { get; }
        public string SourceAssetPath { get; }
        public bool IsModelAsset { get; }
        public string KindLabel { get; }
        public AssetCategory TargetCategory { get; }
        public List<SceneInstanceEntry> Instances { get; } = new List<SceneInstanceEntry>();
        public int SelectedTemplateIndex { get; set; }
        public string PrefabName { get; set; }
        public string TargetFolder { get; set; }
        public bool IsSelected { get; set; }

        public SceneInstanceEntry TemplateEntry =>
            Instances.Count > 0 && SelectedTemplateIndex >= 0 && SelectedTemplateIndex < Instances.Count
                ? Instances[SelectedTemplateIndex]
                : null;

        public string TargetPrefabPath =>
            $"{TargetFolder.TrimEnd('/')}/{PrefabName}.prefab";

        public ScenePrefabGroup(
            string groupKey,
            string sourceAssetPath,
            bool isModelAsset,
            string kindLabel,
            AssetCategory targetCategory,
            string prefabName,
            string targetFolder,
            bool defaultSelected)
        {
            GroupKey = groupKey;
            SourceAssetPath = sourceAssetPath;
            IsModelAsset = isModelAsset;
            KindLabel = kindLabel;
            TargetCategory = targetCategory;
            PrefabName = prefabName;
            TargetFolder = targetFolder;
            IsSelected = defaultSelected;
        }
    }

    public static class ScenePrefabScanner
    {
        public static List<ScenePrefabGroup> ScanActiveScene(
            string searchQuery,
            bool onlyModelInstances,
            bool groupDuplicates,
            bool hideEmptyContainers = false)
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid() || !activeScene.isLoaded)
            {
                return new List<ScenePrefabGroup>();
            }

            var groupsByKey = new Dictionary<string, ScenePrefabGroup>(StringComparer.OrdinalIgnoreCase);
            var orderedGroups = new List<ScenePrefabGroup>();

            GameObject[] roots = activeScene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                CollectRecursive(
                    roots[i],
                    i.ToString("D4"),
                    roots[i].name,
                    searchQuery,
                    onlyModelInstances,
                    groupDuplicates,
                    hideEmptyContainers,
                    groupsByKey,
                    orderedGroups);
            }

            for (int i = 0; i < orderedGroups.Count; i++)
            {
                ScenePrefabGroup g = orderedGroups[i];
                g.Instances.Sort((a, b) =>
                {
                    int idxCmp = a.DuplicateIndex.CompareTo(b.DuplicateIndex);
                    return idxCmp != 0
                        ? idxCmp
                        : string.Compare(a.HierarchyKey, b.HierarchyKey, StringComparison.Ordinal);
                });
                g.SelectedTemplateIndex = 0;
            }

            return orderedGroups;
        }

        public static bool BuildPrefabAndReplace(
            ScenePrefabGroup group,
            bool overwriteExisting,
            out string errorMessage)
        {
            errorMessage = string.Empty;
            SceneInstanceEntry templateEntry = group.TemplateEntry;
            if (templateEntry == null || templateEntry.GameObject == null)
            {
                errorMessage = "Эталонный объект на сцене не найден (возможно уже заменён в составе родителя).";
                return false;
            }

            if (string.IsNullOrWhiteSpace(group.PrefabName))
            {
                errorMessage = "Пустое имя префаба.";
                return false;
            }

            if (!SnakeCaseUtility.EnsureFolderExists(group.TargetFolder))
            {
                errorMessage = $"Не удалось создать папку: {group.TargetFolder}";
                return false;
            }

            string targetPath = group.TargetPrefabPath;
            GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(targetPath);

            if (prefabAsset == null || overwriteExisting)
            {
                GameObject clone = UnityEngine.Object.Instantiate(templateEntry.GameObject);
                try
                {
                    clone.name = group.PrefabName;
                    clone.transform.SetParent(null, false);
                    clone.transform.localPosition = Vector3.zero;
                    clone.transform.localRotation = Quaternion.identity;
                    clone.transform.localScale = Vector3.one;

                    prefabAsset = PrefabUtility.SaveAsPrefabAsset(clone, targetPath, out bool saved);
                    if (!saved || prefabAsset == null)
                    {
                        errorMessage = $"Unity не смог сохранить префаб по пути {targetPath}.";
                        return false;
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(clone);
                }
            }

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName($"Create & Replace {group.PrefabName}");
            int undoGroup = Undo.GetCurrentGroup();

            int totalCount = group.Instances.Count;
            int replacedIdx = 0;
            for (int i = 0; i < totalCount; i++)
            {
                GameObject oldGo = group.Instances[i].GameObject;
                if (oldGo == null)
                {
                    continue;
                }

                Transform oldTransform = oldGo.transform;
                Transform parent = oldTransform.parent;
                Vector3 localPos = oldTransform.localPosition;
                Quaternion localRot = oldTransform.localRotation;
                Vector3 localScale = oldTransform.localScale;
                int siblingIndex = oldTransform.GetSiblingIndex();
                bool wasActive = oldGo.activeSelf;
                int layer = oldGo.layer;
                string tag = oldGo.tag;
                StaticEditorFlags staticFlags = GameObjectUtility.GetStaticEditorFlags(oldGo);

                GameObject newGo = (GameObject)PrefabUtility.InstantiatePrefab(prefabAsset, parent);
                if (newGo == null)
                {
                    continue;
                }

                Undo.RegisterCreatedObjectUndo(newGo, "Instantiate Created Prefab");
                newGo.transform.localPosition = localPos;
                newGo.transform.localRotation = localRot;
                newGo.transform.localScale = localScale;
                newGo.transform.SetSiblingIndex(siblingIndex);
                newGo.SetActive(wasActive);
                newGo.layer = layer;
                newGo.tag = tag;
                GameObjectUtility.SetStaticEditorFlags(newGo, staticFlags);

                // Project copy style: Name, Name.1, Name.2 ...
                newGo.name = SnakeCaseUtility.FormatDotCopyName(group.PrefabName, replacedIdx);
                replacedIdx++;

                Undo.DestroyObjectImmediate(oldGo);
            }

            Undo.CollapseUndoOperations(undoGroup);
            AssetDatabase.SaveAssets();
            return true;
        }

        private static void CollectRecursive(
            GameObject go,
            string hierarchyKey,
            string hierarchyPath,
            string searchQuery,
            bool onlyModelInstances,
            bool groupDuplicates,
            bool hideEmptyContainers,
            Dictionary<string, ScenePrefabGroup> groupsByKey,
            List<ScenePrefabGroup> orderedGroups)
        {
            PrefabAssetType prefabType = PrefabUtility.GetPrefabAssetType(go);

            // Already a Regular or Variant prefab instance -> skip it and its internal children
            if (prefabType == PrefabAssetType.Regular || prefabType == PrefabAssetType.Variant)
            {
                return;
            }

            if (prefabType == PrefabAssetType.Model && PrefabUtility.IsOutermostPrefabInstanceRoot(go))
            {
                string sourcePath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go)?.Replace('\\', '/') ?? string.Empty;
                if (MatchesSearch(go.name, sourcePath, hierarchyPath, searchQuery))
                {
                    string baseName = SnakeCaseUtility.StripDuplicateNumberSuffix(go.name, out int dupIndex);
                    string key = groupDuplicates && !string.IsNullOrEmpty(sourcePath)
                        ? $"MDL:{sourcePath}"
                        : $"MDL:{sourcePath}:{hierarchyKey}";

                    if (!groupsByKey.TryGetValue(key, out ScenePrefabGroup group))
                    {
                        string rawForNaming = !string.IsNullOrEmpty(sourcePath)
                            ? Path.GetFileNameWithoutExtension(sourcePath)
                            : baseName;

                        string suggestedPrefabName = AssetNamingRules.SuggestName(
                            rawForNaming,
                            sourcePath,
                            AssetCategory.Prefab,
                            isNormalMap: false,
                            isSdfFontAsset: false);

                        string targetFolder = ResolveTargetPrefabFolder(sourcePath, AssetCategory.Prefab);
                        group = new ScenePrefabGroup(
                            key,
                            sourcePath,
                            isModelAsset: true,
                            kindLabel: "FBX / Модель",
                            targetCategory: AssetCategory.Prefab,
                            prefabName: suggestedPrefabName,
                            targetFolder: targetFolder,
                            defaultSelected: true);

                        groupsByKey[key] = group;
                        orderedGroups.Add(group);
                    }

                    group.Instances.Add(new SceneInstanceEntry(go, dupIndex, hierarchyKey, hierarchyPath));
                }

                // Do not recurse into internal FBX bone/submesh nodes
                return;
            }

            if (!onlyModelInstances && prefabType == PrefabAssetType.NotAPrefab)
            {
                ClassifyNonModelObject(
                    go,
                    out string kindLabel,
                    out AssetCategory targetCategory,
                    out bool isEmptyContainer,
                    out bool defaultSelected);

                if ((!hideEmptyContainers || !isEmptyContainer) &&
                    MatchesSearch(go.name, string.Empty, hierarchyPath, searchQuery))
                {
                    string baseName = SnakeCaseUtility.StripDuplicateNumberSuffix(go.name, out int dupIndex);
                    string key = groupDuplicates
                        ? $"OBJ:{targetCategory}:{baseName}"
                        : $"OBJ:{hierarchyKey}";

                    if (!groupsByKey.TryGetValue(key, out ScenePrefabGroup group))
                    {
                        string suggestedPrefabName = AssetNamingRules.SuggestName(
                            baseName,
                            string.Empty,
                            targetCategory,
                            isNormalMap: false,
                            isSdfFontAsset: false);

                        string targetFolder = ResolveTargetPrefabFolder(string.Empty, targetCategory);
                        group = new ScenePrefabGroup(
                            key,
                            string.Empty,
                            isModelAsset: false,
                            kindLabel: kindLabel,
                            targetCategory: targetCategory,
                            prefabName: suggestedPrefabName,
                            targetFolder: targetFolder,
                            defaultSelected: defaultSelected);

                        groupsByKey[key] = group;
                        orderedGroups.Add(group);
                    }

                    group.Instances.Add(new SceneInstanceEntry(go, dupIndex, hierarchyKey, hierarchyPath));
                }
            }

            // Always recurse into non-prefab children so objects inside folders/containers are never missed
            Transform t = go.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                GameObject child = t.GetChild(i).gameObject;
                CollectRecursive(
                    child,
                    $"{hierarchyKey}/{i:D4}",
                    $"{hierarchyPath}/{child.name}",
                    searchQuery,
                    onlyModelInstances,
                    groupDuplicates,
                    hideEmptyContainers,
                    groupsByKey,
                    orderedGroups);
            }
        }

        private static void ClassifyNonModelObject(
            GameObject go,
            out string kindLabel,
            out AssetCategory targetCategory,
            out bool isEmptyContainer,
            out bool defaultSelected)
        {
            targetCategory = AssetCategory.Prefab;
            isEmptyContainer = false;
            defaultSelected = true;

            Component[] comps = go.GetComponents<Component>();
            bool hasCamera = false;
            bool hasLight = false;
            bool hasCanvas = false;
            bool hasVolume = false;
            bool hasAudio = false;
            bool hasVfx = false;
            bool hasMeshOrCollider = false;
            bool hasOtherComponents = false;
            bool isEventSystem = false;

            for (int i = 0; i < comps.Length; i++)
            {
                Component c = comps[i];
                if (c == null || c is Transform)
                {
                    continue;
                }

                string typeName = c.GetType().Name;
                if (c is Camera || typeName.Contains("Cinemachine"))
                {
                    hasCamera = true;
                }
                else if (c is Light)
                {
                    hasLight = true;
                }
                else if (c is Canvas)
                {
                    hasCanvas = true;
                }
                else if (typeName == "Volume")
                {
                    hasVolume = true;
                }
                else if (c is AudioSource)
                {
                    hasAudio = true;
                }
                else if (c is ParticleSystem)
                {
                    hasVfx = true;
                }
                else if (c is Renderer || c is MeshFilter || c is Collider)
                {
                    hasMeshOrCollider = true;
                }
                else if (typeName == "EventSystem")
                {
                    isEventSystem = true;
                }
                else
                {
                    hasOtherComponents = true;
                }
            }

            if (hasVolume)
            {
                kindLabel = "Volume";
                targetCategory = AssetCategory.BoxVolumePrefab;
                defaultSelected = true;
                return;
            }

            if (hasCamera)
            {
                kindLabel = "Камера";
                defaultSelected = false;
                return;
            }

            if (isEventSystem)
            {
                kindLabel = "Служебный (UI)";
                defaultSelected = false;
                return;
            }

            if (hasCanvas)
            {
                kindLabel = "UI Canvas";
                defaultSelected = false;
                return;
            }

            if (hasLight)
            {
                kindLabel = "Свет";
                defaultSelected = false;
                return;
            }

            if (hasVfx)
            {
                kindLabel = "VFX / Частицы";
                defaultSelected = true;
                return;
            }

            if (hasAudio)
            {
                kindLabel = "Аудио";
                defaultSelected = true;
                return;
            }

            if (hasMeshOrCollider)
            {
                kindLabel = "Объект / Меш";
                defaultSelected = true;
                return;
            }

            if (hasOtherComponents)
            {
                kindLabel = "Скрипт / Логика";
                defaultSelected = true;
                return;
            }

            isEmptyContainer = true;
            kindLabel = go.transform.childCount > 0 ? "Контейнер / Группа" : "Пустой объект";
            defaultSelected = false;
        }

        private static string ResolveTargetPrefabFolder(string sourceModelPath, AssetCategory targetCategory)
        {
            if (targetCategory == AssetCategory.BoxVolumePrefab)
            {
                return FolderStandardConfig.GetCategoryRoot(AssetCategory.BoxVolumePrefab);
            }

            if (!string.IsNullOrEmpty(sourceModelPath) &&
                FolderStandardConfig.TryGetSubPath(sourceModelPath, AssetCategory.Model, out string subPath))
            {
                return FolderStandardConfig.BuildTargetFolder(AssetCategory.Prefab, subPath);
            }

            return FolderStandardConfig.GetCategoryRoot(AssetCategory.Prefab);
        }

        private static bool MatchesSearch(
            string objectName,
            string assetPath,
            string hierarchyPath,
            string searchQuery)
        {
            if (string.IsNullOrWhiteSpace(searchQuery))
            {
                return true;
            }

            string q = searchQuery.Trim();
            return objectName.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   (!string.IsNullOrEmpty(hierarchyPath) &&
                    hierarchyPath.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ||
                   (!string.IsNullOrEmpty(assetPath) &&
                    assetPath.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);
        }
    }
}
