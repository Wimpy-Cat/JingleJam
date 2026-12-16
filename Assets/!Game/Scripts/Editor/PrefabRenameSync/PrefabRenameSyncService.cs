using System;
using System.Collections.Generic;
using System.IO;
using CoopGame.Editor.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CoopGame.Editor.PrefabRenameSync
{
    public enum UsageContainerType
    {
        LoadedScene,
        UnloadedScene,
        PrefabAsset
    }

    public sealed class PrefabRenameProposal
    {
        public string TargetPrefabPath { get; }
        public string NewPrefabName { get; }
        public UsageContainerType ContainerType { get; }
        public string ContainerAssetPath { get; }
        public string HierarchyPath { get; }
        public int[] PathIndices { get; }
        public string CurrentName { get; }
        public string TargetName { get; set; }
        public bool IsCustomName { get; }
        public bool ShouldApply { get; set; }

        public PrefabRenameProposal(
            string targetPrefabPath,
            string newPrefabName,
            UsageContainerType containerType,
            string containerAssetPath,
            string hierarchyPath,
            int[] pathIndices,
            string currentName,
            string targetName,
            bool isCustomName)
        {
            TargetPrefabPath = targetPrefabPath;
            NewPrefabName = newPrefabName;
            ContainerType = containerType;
            ContainerAssetPath = containerAssetPath;
            HierarchyPath = hierarchyPath;
            PathIndices = pathIndices;
            CurrentName = currentName;
            TargetName = targetName;
            IsCustomName = isCustomName;
            ShouldApply = !isCustomName;
        }
    }

    public static class PrefabRenameSyncService
    {
        public static List<PrefabRenameProposal> FindUsages(
            string prefabPath,
            string oldPrefabName,
            bool scanAllScenes,
            bool scanNestedPrefabs,
            bool includeCustomNames,
            bool normalizeCopyStyleToDot)
        {
            var proposals = new List<PrefabRenameProposal>();
            if (string.IsNullOrWhiteSpace(prefabPath))
            {
                return proposals;
            }

            string normalizedPrefabPath = prefabPath.Replace('\\', '/');
            if (!normalizedPrefabPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
            {
                return proposals;
            }

            string newPrefabName = Path.GetFileNameWithoutExtension(normalizedPrefabPath);
            string trimmedOldName = oldPrefabName?.Trim() ?? string.Empty;

            if (scanNestedPrefabs)
            {
                ScanOtherPrefabs(
                    normalizedPrefabPath,
                    trimmedOldName,
                    newPrefabName,
                    includeCustomNames,
                    normalizeCopyStyleToDot,
                    proposals);
            }

            ScanScenes(
                normalizedPrefabPath,
                trimmedOldName,
                newPrefabName,
                scanAllScenes,
                includeCustomNames,
                normalizeCopyStyleToDot,
                proposals);

            proposals.Sort((a, b) =>
            {
                int typeCmp = a.ContainerType.CompareTo(b.ContainerType);
                if (typeCmp != 0)
                {
                    return typeCmp;
                }

                int containerCmp = string.Compare(a.ContainerAssetPath, b.ContainerAssetPath, StringComparison.OrdinalIgnoreCase);
                return containerCmp != 0
                    ? containerCmp
                    : string.Compare(a.HierarchyPath, b.HierarchyPath, StringComparison.OrdinalIgnoreCase);
            });

            return proposals;
        }

        public static void ApplyProposals(
            IReadOnlyList<PrefabRenameProposal> proposals,
            out int renamedInstances,
            out int modifiedPrefabs,
            out int modifiedScenes,
            out List<string> errors)
        {
            renamedInstances = 0;
            modifiedPrefabs = 0;
            modifiedScenes = 0;
            errors = new List<string>();

            if (proposals == null || proposals.Count == 0)
            {
                return;
            }

            var prefabBatches = new Dictionary<string, List<PrefabRenameProposal>>(StringComparer.OrdinalIgnoreCase);
            var loadedSceneBatches = new Dictionary<string, List<PrefabRenameProposal>>(StringComparer.OrdinalIgnoreCase);
            var unloadedSceneBatches = new Dictionary<string, List<PrefabRenameProposal>>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < proposals.Count; i++)
            {
                PrefabRenameProposal p = proposals[i];
                if (p == null || !p.ShouldApply || string.IsNullOrWhiteSpace(p.TargetName))
                {
                    continue;
                }

                Dictionary<string, List<PrefabRenameProposal>> targetDict = p.ContainerType switch
                {
                    UsageContainerType.PrefabAsset => prefabBatches,
                    UsageContainerType.LoadedScene => loadedSceneBatches,
                    _ => unloadedSceneBatches
                };

                if (!targetDict.TryGetValue(p.ContainerAssetPath, out List<PrefabRenameProposal> list))
                {
                    list = new List<PrefabRenameProposal>();
                    targetDict[p.ContainerAssetPath] = list;
                }

                list.Add(p);
            }

            // 1. Update nested prefabs first so scenes inherit clean updates where possible
            int prefabRenamedCount = 0;
            int prefabModifiedCount = 0;
            List<string> localErrors = errors;

            PrefabRenameWatcher.ExecuteSuppressed(() =>
            {
                foreach (KeyValuePair<string, List<PrefabRenameProposal>> kvp in prefabBatches)
                {
                    string containerPrefabPath = kvp.Key;
                    List<PrefabRenameProposal> batch = kvp.Value;

                    GameObject contentsRoot = null;
                    try
                    {
                        contentsRoot = PrefabUtility.LoadPrefabContents(containerPrefabPath);
                        if (contentsRoot == null)
                        {
                            localErrors.Add($"{containerPrefabPath}: не удалось загрузить префаб.");
                            continue;
                        }

                        int changedInThisPrefab = 0;
                        for (int i = 0; i < batch.Count; i++)
                        {
                            PrefabRenameProposal p = batch[i];
                            GameObject targetGo = ResolveObjectInPrefab(contentsRoot, p.PathIndices);
                            if (targetGo == null)
                            {
                                localErrors.Add($"{containerPrefabPath} ({p.HierarchyPath}): объект не найден.");
                                continue;
                            }

                            if (ApplyNameToInstance(targetGo, p.TargetName, p.NewPrefabName, recordUndo: false))
                            {
                                changedInThisPrefab++;
                                prefabRenamedCount++;
                            }
                        }

                        if (changedInThisPrefab > 0)
                        {
                            PrefabUtility.SaveAsPrefabAsset(contentsRoot, containerPrefabPath, out bool saved);
                            if (saved)
                            {
                                prefabModifiedCount++;
                            }
                            else
                            {
                                localErrors.Add($"{containerPrefabPath}: не удалось сохранить префаб.");
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        localErrors.Add($"{containerPrefabPath}: {ex.Message}");
                    }
                    finally
                    {
                        if (contentsRoot != null)
                        {
                            PrefabUtility.UnloadPrefabContents(contentsRoot);
                        }
                    }
                }
            });

            renamedInstances += prefabRenamedCount;
            modifiedPrefabs += prefabModifiedCount;

            // 2. Update currently loaded scenes with Undo support
            if (loadedSceneBatches.Count > 0)
            {
                Undo.IncrementCurrentGroup();
                Undo.SetCurrentGroupName("Sync Prefab Instance Names");
                int undoGroup = Undo.GetCurrentGroup();

                Dictionary<string, Scene> loadedScenesByPath = GetLoadedScenesByPath();
                foreach (KeyValuePair<string, List<PrefabRenameProposal>> kvp in loadedSceneBatches)
                {
                    if (!loadedScenesByPath.TryGetValue(kvp.Key, out Scene scene) || !scene.IsValid() || !scene.isLoaded)
                    {
                        errors.Add($"{kvp.Key}: сцена больше не открыта.");
                        continue;
                    }

                    int changedInScene = ApplyBatchToScene(scene, kvp.Value, recordUndo: true, errors);
                    if (changedInScene > 0)
                    {
                        EditorSceneManager.MarkSceneDirty(scene);
                        renamedInstances += changedInScene;
                        modifiedScenes++;
                    }
                }

                Undo.CollapseUndoOperations(undoGroup);
            }

            // 3. Update unloaded scenes non-destructively via Additive open -> save -> close
            if (unloadedSceneBatches.Count > 0)
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    errors.Add("Закрытые сцены пропущены: невозможно открывать сцены в Play Mode.");
                }
                else
                {
                    int idx = 0;
                    int total = unloadedSceneBatches.Count;
                    try
                    {
                        foreach (KeyValuePair<string, List<PrefabRenameProposal>> kvp in unloadedSceneBatches)
                        {
                            idx++;
                            string scenePath = kvp.Key;
                            EditorUtility.DisplayProgressBar(
                                "Prefab Rename Sync",
                                $"Обновление сцены ({idx}/{total}): {Path.GetFileName(scenePath)}",
                                (float)idx / total);

                            Scene openedScene = default;
                            bool openedByUs = false;
                            try
                            {
                                openedScene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                                openedByUs = openedScene.IsValid();
                                if (!openedByUs)
                                {
                                    errors.Add($"{scenePath}: не удалось открыть сцену.");
                                    continue;
                                }

                                int changedInScene = ApplyBatchToScene(openedScene, kvp.Value, recordUndo: false, errors);
                                if (changedInScene > 0)
                                {
                                    EditorSceneManager.MarkSceneDirty(openedScene);
                                    if (EditorSceneManager.SaveScene(openedScene))
                                    {
                                        renamedInstances += changedInScene;
                                        modifiedScenes++;
                                    }
                                    else
                                    {
                                        errors.Add($"{scenePath}: не удалось сохранить сцену.");
                                    }
                                }
                            }
                            catch (Exception ex)
                            {
                                errors.Add($"{scenePath}: {ex.Message}");
                            }
                            finally
                            {
                                if (openedByUs && openedScene.IsValid())
                                {
                                    EditorSceneManager.CloseScene(openedScene, removeScene: true);
                                }
                            }
                        }
                    }
                    finally
                    {
                        EditorUtility.ClearProgressBar();
                    }
                }
            }

            if (modifiedPrefabs > 0)
            {
                AssetDatabase.SaveAssets();
            }
        }

        private static void ScanOtherPrefabs(
            string targetPrefabPath,
            string oldPrefabName,
            string newPrefabName,
            bool includeCustomNames,
            bool normalizeCopyStyleToDot,
            List<PrefabRenameProposal> proposals)
        {
            string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" });
            for (int i = 0; i < prefabGuids.Length; i++)
            {
                string otherPath = AssetDatabase.GUIDToAssetPath(prefabGuids[i]).Replace('\\', '/');
                if (string.IsNullOrEmpty(otherPath) ||
                    string.Equals(otherPath, targetPrefabPath, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!DependsOnAsset(otherPath, targetPrefabPath))
                {
                    continue;
                }

                GameObject contentsRoot = null;
                try
                {
                    contentsRoot = PrefabUtility.LoadPrefabContents(otherPath);
                    if (contentsRoot == null)
                    {
                        continue;
                    }

                    // Skip root itself so Prefab Variants keep their own asset root name
                    Transform rootTransform = contentsRoot.transform;
                    var pathStack = new List<int>(8);
                    for (int c = 0; c < rootTransform.childCount; c++)
                    {
                        pathStack.Add(c);
                        GameObject child = rootTransform.GetChild(c).gameObject;
                        ScanHierarchyNode(
                            child,
                            $"{contentsRoot.name}/{child.name}",
                            pathStack,
                            targetPrefabPath,
                            oldPrefabName,
                            newPrefabName,
                            UsageContainerType.PrefabAsset,
                            otherPath,
                            includeCustomNames,
                            normalizeCopyStyleToDot,
                            proposals);
                        pathStack.RemoveAt(pathStack.Count - 1);
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[PrefabRenameSync] Не удалось просканировать префаб {otherPath}: {ex.Message}");
                }
                finally
                {
                    if (contentsRoot != null)
                    {
                        PrefabUtility.UnloadPrefabContents(contentsRoot);
                    }
                }
            }
        }

        private static void ScanScenes(
            string targetPrefabPath,
            string oldPrefabName,
            string newPrefabName,
            bool scanAllScenes,
            bool includeCustomNames,
            bool normalizeCopyStyleToDot,
            List<PrefabRenameProposal> proposals)
        {
            Dictionary<string, Scene> loadedScenes = GetLoadedScenesByPath();

            foreach (KeyValuePair<string, Scene> kvp in loadedScenes)
            {
                ScanSingleScene(
                    kvp.Value,
                    UsageContainerType.LoadedScene,
                    kvp.Key,
                    targetPrefabPath,
                    oldPrefabName,
                    newPrefabName,
                    includeCustomNames,
                    normalizeCopyStyleToDot,
                    proposals);
            }

            if (!scanAllScenes || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            string[] sceneGuids = AssetDatabase.FindAssets("t:Scene", new[] { "Assets" });
            var candidateScenes = new List<string>();
            for (int i = 0; i < sceneGuids.Length; i++)
            {
                string scenePath = AssetDatabase.GUIDToAssetPath(sceneGuids[i]).Replace('\\', '/');
                if (string.IsNullOrEmpty(scenePath) || loadedScenes.ContainsKey(scenePath))
                {
                    continue;
                }

                if (DependsOnAsset(scenePath, targetPrefabPath))
                {
                    candidateScenes.Add(scenePath);
                }
            }

            if (candidateScenes.Count == 0)
            {
                return;
            }

            try
            {
                for (int i = 0; i < candidateScenes.Count; i++)
                {
                    string scenePath = candidateScenes[i];
                    EditorUtility.DisplayProgressBar(
                        "Prefab Rename Sync",
                        $"Поиск в сцене ({i + 1}/{candidateScenes.Count}): {Path.GetFileName(scenePath)}",
                        (float)(i + 1) / candidateScenes.Count);

                    Scene openedScene = default;
                    bool openedByUs = false;
                    try
                    {
                        openedScene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                        openedByUs = openedScene.IsValid();
                        if (!openedByUs)
                        {
                            continue;
                        }

                        ScanSingleScene(
                            openedScene,
                            UsageContainerType.UnloadedScene,
                            scenePath,
                            targetPrefabPath,
                            oldPrefabName,
                            newPrefabName,
                            includeCustomNames,
                            normalizeCopyStyleToDot,
                            proposals);
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning($"[PrefabRenameSync] Не удалось просканировать сцену {scenePath}: {ex.Message}");
                    }
                    finally
                    {
                        if (openedByUs && openedScene.IsValid())
                        {
                            EditorSceneManager.CloseScene(openedScene, removeScene: true);
                        }
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        private static void ScanSingleScene(
            Scene scene,
            UsageContainerType containerType,
            string scenePath,
            string targetPrefabPath,
            string oldPrefabName,
            string newPrefabName,
            bool includeCustomNames,
            bool normalizeCopyStyleToDot,
            List<PrefabRenameProposal> proposals)
        {
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return;
            }

            GameObject[] roots = scene.GetRootGameObjects();
            var pathStack = new List<int>(8);
            for (int r = 0; r < roots.Length; r++)
            {
                pathStack.Add(r);
                ScanHierarchyNode(
                    roots[r],
                    roots[r].name,
                    pathStack,
                    targetPrefabPath,
                    oldPrefabName,
                    newPrefabName,
                    containerType,
                    scenePath,
                    includeCustomNames,
                    normalizeCopyStyleToDot,
                    proposals);
                pathStack.RemoveAt(pathStack.Count - 1);
            }
        }

        private static void ScanHierarchyNode(
            GameObject go,
            string hierarchyPath,
            List<int> pathStack,
            string targetPrefabPath,
            string oldPrefabName,
            string newPrefabName,
            UsageContainerType containerType,
            string containerAssetPath,
            bool includeCustomNames,
            bool normalizeCopyStyleToDot,
            List<PrefabRenameProposal> proposals)
        {
            if (PrefabUtility.IsAnyPrefabInstanceRoot(go))
            {
                string nearestPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go)?.Replace('\\', '/') ?? string.Empty;
                if (string.Equals(nearestPath, targetPrefabPath, StringComparison.OrdinalIgnoreCase))
                {
                    if (TryComputeTargetName(
                            go.name,
                            oldPrefabName,
                            newPrefabName,
                            normalizeCopyStyleToDot,
                            out string targetName,
                            out bool isCustomName))
                    {
                        if (includeCustomNames || !isCustomName)
                        {
                            proposals.Add(new PrefabRenameProposal(
                                targetPrefabPath,
                                newPrefabName,
                                containerType,
                                containerAssetPath,
                                hierarchyPath,
                                pathStack.ToArray(),
                                go.name,
                                targetName,
                                isCustomName));
                        }
                    }
                }
            }

            Transform t = go.transform;
            for (int c = 0; c < t.childCount; c++)
            {
                GameObject child = t.GetChild(c).gameObject;
                pathStack.Add(c);
                ScanHierarchyNode(
                    child,
                    $"{hierarchyPath}/{child.name}",
                    pathStack,
                    targetPrefabPath,
                    oldPrefabName,
                    newPrefabName,
                    containerType,
                    containerAssetPath,
                    includeCustomNames,
                    normalizeCopyStyleToDot,
                    proposals);
                pathStack.RemoveAt(pathStack.Count - 1);
            }
        }

        public static bool TryComputeTargetName(
            string currentName,
            string oldPrefabName,
            string newPrefabName,
            bool normalizeCopyStyleToDot,
            out string targetName,
            out bool isCustomName)
        {
            targetName = currentName;
            isCustomName = false;

            if (string.IsNullOrEmpty(currentName) || string.IsNullOrEmpty(newPrefabName))
            {
                return false;
            }

            string baseName = SnakeCaseUtility.StripDuplicateNumberSuffix(
                currentName,
                out int dupIndex,
                out string rawSuffix,
                includeUnderscoreSuffix: true);

            if (!string.IsNullOrEmpty(oldPrefabName))
            {
                bool matchesOld = string.Equals(baseName, oldPrefabName, StringComparison.OrdinalIgnoreCase);
                bool matchesNew = string.Equals(baseName, newPrefabName, StringComparison.OrdinalIgnoreCase);
                if (!matchesOld && !matchesNew)
                {
                    isCustomName = true;
                }
            }

            string candidate = dupIndex > 0
                ? (normalizeCopyStyleToDot
                    ? SnakeCaseUtility.FormatDotCopyName(newPrefabName, dupIndex)
                    : newPrefabName + rawSuffix)
                : newPrefabName;

            if (string.Equals(candidate, currentName, StringComparison.Ordinal))
            {
                return false;
            }

            targetName = candidate;
            return true;
        }

        private static int ApplyBatchToScene(
            Scene scene,
            List<PrefabRenameProposal> batch,
            bool recordUndo,
            List<string> errors)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            int changed = 0;

            for (int i = 0; i < batch.Count; i++)
            {
                PrefabRenameProposal p = batch[i];
                GameObject targetGo = ResolveObjectInScene(roots, p.PathIndices);
                if (targetGo == null)
                {
                    errors.Add($"{p.ContainerAssetPath} ({p.HierarchyPath}): объект не найден.");
                    continue;
                }

                if (ApplyNameToInstance(targetGo, p.TargetName, p.NewPrefabName, recordUndo))
                {
                    changed++;
                }
            }

            return changed;
        }

        private static bool ApplyNameToInstance(
            GameObject go,
            string targetName,
            string newPrefabName,
            bool recordUndo)
        {
            if (go == null || string.Equals(go.name, targetName, StringComparison.Ordinal))
            {
                return false;
            }

            if (recordUndo)
            {
                Undo.RecordObject(go, "Sync Prefab Instance Name");
            }

            // If target name equals the prefab's own root name, cleanly revert stale m_Name override if possible
            if (string.Equals(targetName, newPrefabName, StringComparison.Ordinal) &&
                PrefabUtility.IsPartOfPrefabInstance(go))
            {
                using (var so = new SerializedObject(go))
                {
                    SerializedProperty nameProp = so.FindProperty("m_Name");
                    if (nameProp != null && nameProp.prefabOverride)
                    {
                        PrefabUtility.RevertPropertyOverride(
                            nameProp,
                            recordUndo ? InteractionMode.UserAction : InteractionMode.AutomatedAction);
                    }
                }
            }

            if (!string.Equals(go.name, targetName, StringComparison.Ordinal))
            {
                go.name = targetName;
                EditorUtility.SetDirty(go);
            }

            return true;
        }

        private static GameObject ResolveObjectInPrefab(GameObject root, int[] pathIndices)
        {
            if (root == null || pathIndices == null || pathIndices.Length == 0)
            {
                return null;
            }

            Transform current = root.transform;
            for (int i = 0; i < pathIndices.Length; i++)
            {
                int idx = pathIndices[i];
                if (idx < 0 || idx >= current.childCount)
                {
                    return null;
                }

                current = current.GetChild(idx);
            }

            return current.gameObject;
        }

        private static GameObject ResolveObjectInScene(GameObject[] roots, int[] pathIndices)
        {
            if (roots == null || pathIndices == null || pathIndices.Length == 0)
            {
                return null;
            }

            int rootIdx = pathIndices[0];
            if (rootIdx < 0 || rootIdx >= roots.Length)
            {
                return null;
            }

            Transform current = roots[rootIdx].transform;
            for (int i = 1; i < pathIndices.Length; i++)
            {
                int idx = pathIndices[i];
                if (idx < 0 || idx >= current.childCount)
                {
                    return null;
                }

                current = current.GetChild(idx);
            }

            return current.gameObject;
        }

        private static bool DependsOnAsset(string containerPath, string targetAssetPath)
        {
            string[] deps = AssetDatabase.GetDependencies(containerPath, recursive: true);
            for (int i = 0; i < deps.Length; i++)
            {
                if (string.Equals(deps[i].Replace('\\', '/'), targetAssetPath, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static Dictionary<string, Scene> GetLoadedScenesByPath()
        {
            var dict = new Dictionary<string, Scene>(StringComparer.OrdinalIgnoreCase);
            int count = SceneManager.sceneCount;
            for (int i = 0; i < count; i++)
            {
                Scene s = SceneManager.GetSceneAt(i);
                if (s.IsValid() && s.isLoaded && !string.IsNullOrEmpty(s.path))
                {
                    dict[s.path.Replace('\\', '/')] = s;
                }
            }

            return dict;
        }
    }
}
