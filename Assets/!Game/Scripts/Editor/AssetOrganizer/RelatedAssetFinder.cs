using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using CoopGame.Editor.AssetNaming;
using CoopGame.Editor.Core;
using UnityEditor;

namespace CoopGame.Editor.AssetOrganizer
{
    public sealed class FolderMoveProposal
    {
        public string AssetPath { get; }
        public string FileName { get; }
        public AssetCategory Category { get; }
        public string CurrentFolder { get; }
        public string TargetFolder { get; }
        public string Reason { get; }
        public bool IsSharedAsset { get; }
        public bool ShouldMove { get; set; }

        public string TargetPath => $"{TargetFolder}/{FileName}";

        public FolderMoveProposal(
            string assetPath,
            AssetCategory category,
            string targetFolder,
            string reason,
            bool isSharedAsset)
        {
            AssetPath = assetPath.Replace('\\', '/');
            FileName = Path.GetFileName(AssetPath);
            Category = category;
            CurrentFolder = Path.GetDirectoryName(AssetPath)?.Replace('\\', '/') ?? string.Empty;
            TargetFolder = targetFolder.Replace('\\', '/').TrimEnd('/');
            Reason = reason;
            IsSharedAsset = isSharedAsset;
            ShouldMove = !isSharedAsset && !string.Equals(CurrentFolder, TargetFolder, StringComparison.OrdinalIgnoreCase);
        }
    }

    public static class RelatedAssetFinder
    {
        private static readonly Regex TrailingDigitsRegex = new Regex(
            @"_\d+$",
            RegexOptions.Compiled);

        private static readonly HashSet<string> GenericStems = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "unnamed", "default", "new", "temp", "test", "copy", "asset",
            "model", "models", "mesh", "meshes", "prefab", "prefabs",
            "material", "materials", "texture", "textures", "sprite", "sprites",
            "sound", "sounds", "audio", "music", "data", "art", "prop", "props",
            "object", "objects", "cube", "plane", "sphere", "cylinder", "capsule", "quad"
        };

        private sealed class ProjectAssetRecord
        {
            public string Path;
            public AssetCategory Category;
            public string Stem;
            public string BaseStem;
        }

        private sealed class ProjectIndex
        {
            public readonly Dictionary<string, ProjectAssetRecord> RecordsByPath =
                new Dictionary<string, ProjectAssetRecord>(StringComparer.OrdinalIgnoreCase);

            public readonly Dictionary<string, List<ProjectAssetRecord>> ByStem =
                new Dictionary<string, List<ProjectAssetRecord>>(StringComparer.Ordinal);

            public readonly Dictionary<string, List<ProjectAssetRecord>> ByBaseStem =
                new Dictionary<string, List<ProjectAssetRecord>>(StringComparer.Ordinal);

            public readonly Dictionary<string, List<string>> ReverseDeps =
                new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

            public readonly Dictionary<string, string[]> DirectDeps =
                new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        }

        public static List<FolderMoveProposal> FindProposalsForAnchor(
            string anchorPath,
            bool includeTestFolder,
            AssetOrganizerExclusionStore exclusions = null)
        {
            exclusions ??= AssetOrganizerExclusionStore.Shared;

            var proposals = new List<FolderMoveProposal>();
            if (string.IsNullOrEmpty(anchorPath) || !File.Exists(anchorPath))
            {
                return proposals;
            }

            string normalizedAnchor = anchorPath.Replace('\\', '/');
            if (exclusions != null && exclusions.IsExcluded(normalizedAnchor))
            {
                return proposals;
            }

            if (!AssetNamingScanner.TryClassifyAsset(normalizedAnchor, out AssetCategory anchorCategory, out _, out _))
            {
                return proposals;
            }

            if (anchorCategory == AssetCategory.Scene)
            {
                return proposals;
            }

            ProjectIndex index = BuildProjectIndex(FolderStandardConfig.ProjectGameRoot, includeTestFolder, exclusions);

            string anchorSubPath = ResolveAnchorSubPath(normalizedAnchor, anchorCategory);
            string anchorTargetFolder = FolderStandardConfig.BuildTargetFolder(anchorCategory, anchorSubPath);
            string anchorCurrentFolder = Path.GetDirectoryName(normalizedAnchor)?.Replace('\\', '/') ?? string.Empty;

            if (!string.Equals(anchorCurrentFolder, anchorTargetFolder, StringComparison.OrdinalIgnoreCase))
            {
                proposals.Add(new FolderMoveProposal(
                    normalizedAnchor,
                    anchorCategory,
                    anchorTargetFolder,
                    "Приведение эталонного файла к стандартной корневой папке категории",
                    isSharedAsset: false));
            }

            List<string> relatedPaths = CollectRelatedPaths(normalizedAnchor, anchorCategory, index);
            for (int i = 0; i < relatedPaths.Count; i++)
            {
                string relPath = relatedPaths[i];
                if (string.Equals(relPath, normalizedAnchor, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!index.RecordsByPath.TryGetValue(relPath, out ProjectAssetRecord rec))
                {
                    continue;
                }

                if (rec.Category == AssetCategory.Scene)
                {
                    continue;
                }

                bool isShared = IsLikelySharedAsset(relPath, rec, normalizedAnchor, index);
                string targetFolder = FolderStandardConfig.BuildTargetFolder(rec.Category, anchorSubPath);
                string currentFolder = Path.GetDirectoryName(relPath)?.Replace('\\', '/') ?? string.Empty;

                if (string.Equals(currentFolder, targetFolder, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string reason = isShared
                    ? $"Общий ресурс (связан с «{Path.GetFileName(normalizedAnchor)}» и другими объектами) — пропущено по умолчанию"
                    : $"Связано с «{Path.GetFileName(normalizedAnchor)}» (подпапка: {(string.IsNullOrEmpty(anchorSubPath) ? "<корень>" : anchorSubPath)})";

                proposals.Add(new FolderMoveProposal(
                    relPath,
                    rec.Category,
                    targetFolder,
                    reason,
                    isShared));
            }

            proposals.Sort((a, b) => string.Compare(a.AssetPath, b.AssetPath, StringComparison.OrdinalIgnoreCase));
            return proposals;
        }

        public static List<FolderMoveProposal> ScanAllFolderDrift(
            string rootFolder,
            bool includeTestFolder,
            AssetOrganizerExclusionStore exclusions = null)
        {
            exclusions ??= AssetOrganizerExclusionStore.Shared;

            var proposals = new List<FolderMoveProposal>();
            var proposedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            ProjectIndex index = BuildProjectIndex(rootFolder, includeTestFolder, exclusions);

            // Pass 1: Assets placed in wrong Category Root (e.g., .mat inside Art/Models)
            foreach (KeyValuePair<string, ProjectAssetRecord> kvp in index.RecordsByPath)
            {
                ProjectAssetRecord rec = kvp.Value;
                if (!FolderStandardConfig.IsInsideCategoryRoot(rec.Path, rec.Category))
                {
                    // Check if linked to a Model/Prefab inside a proper category root
                    string inheritedSubPath = FindInheritedSubPathFromAnchors(rec, index);
                    string targetFolder = FolderStandardConfig.BuildTargetFolder(rec.Category, inheritedSubPath);
                    string reason = string.IsNullOrEmpty(inheritedSubPath)
                        ? $"Файл типа «{AssetNamingRules.GetRule(rec.Category).DisplayName}» находится вне стандартной папки"
                        : $"Вне корневой папки; подпапка взята у связанного объекта ({inheritedSubPath})";

                    if (proposedPaths.Add(rec.Path))
                    {
                        proposals.Add(new FolderMoveProposal(
                            rec.Path,
                            rec.Category,
                            targetFolder,
                            reason,
                            isSharedAsset: false));
                    }
                }
            }

            // Pass 2: Use Models (and Prefabs without Models) inside canonical roots as anchors
            var anchors = new List<ProjectAssetRecord>();
            foreach (KeyValuePair<string, ProjectAssetRecord> kvp in index.RecordsByPath)
            {
                ProjectAssetRecord rec = kvp.Value;
                if ((rec.Category == AssetCategory.Model || rec.Category == AssetCategory.Prefab) &&
                    FolderStandardConfig.TryGetSubPath(rec.Path, rec.Category, out _))
                {
                    anchors.Add(rec);
                }
            }

            // Process Models before Prefabs so Model subfolder wins as source of truth
            anchors.Sort((a, b) =>
            {
                int catCmp = a.Category.CompareTo(b.Category);
                return catCmp != 0
                    ? catCmp
                    : string.Compare(a.Path, b.Path, StringComparison.OrdinalIgnoreCase);
            });

            for (int i = 0; i < anchors.Count; i++)
            {
                ProjectAssetRecord anchor = anchors[i];
                if (!FolderStandardConfig.TryGetSubPath(anchor.Path, anchor.Category, out string subPath))
                {
                    continue;
                }

                List<string> related = CollectRelatedPaths(anchor.Path, anchor.Category, index);
                for (int r = 0; r < related.Count; r++)
                {
                    string relPath = related[r];
                    if (string.Equals(relPath, anchor.Path, StringComparison.OrdinalIgnoreCase) ||
                        proposedPaths.Contains(relPath))
                    {
                        continue;
                    }

                    if (!index.RecordsByPath.TryGetValue(relPath, out ProjectAssetRecord relRec))
                    {
                        continue;
                    }

                    // Do not force a Model to follow a Prefab if Model already sits in its own canonical root
                    if (anchor.Category == AssetCategory.Prefab &&
                        relRec.Category == AssetCategory.Model &&
                        FolderStandardConfig.IsInsideCategoryRoot(relRec.Path, relRec.Category))
                    {
                        continue;
                    }

                    bool isShared = IsLikelySharedAsset(relPath, relRec, anchor.Path, index);
                    if (isShared)
                    {
                        continue;
                    }

                    string targetFolder = FolderStandardConfig.BuildTargetFolder(relRec.Category, subPath);
                    string currentFolder = Path.GetDirectoryName(relPath)?.Replace('\\', '/') ?? string.Empty;

                    if (string.Equals(currentFolder, targetFolder, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    proposedPaths.Add(relPath);
                    proposals.Add(new FolderMoveProposal(
                        relPath,
                        relRec.Category,
                        targetFolder,
                        $"Папка не совпадает со связанным файлом «{Path.GetFileName(anchor.Path)}» ({(string.IsNullOrEmpty(subPath) ? "<корень>" : subPath)})",
                        isSharedAsset: false));
                }
            }

            proposals.Sort((a, b) => string.Compare(a.AssetPath, b.AssetPath, StringComparison.OrdinalIgnoreCase));
            return proposals;
        }

        public static List<FolderMoveProposal> FindProposalsForMovedBatch(
            string[] movedAssets,
            string[] movedFromAssetPaths,
            bool includeTestFolder,
            AssetOrganizerExclusionStore exclusions = null)
        {
            exclusions ??= AssetOrganizerExclusionStore.Shared;

            var proposals = new List<FolderMoveProposal>();
            var proposedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            ProjectIndex index = BuildProjectIndex(FolderStandardConfig.ProjectGameRoot, includeTestFolder, exclusions);

            for (int i = 0; i < movedAssets.Length; i++)
            {
                string movedPath = movedAssets[i].Replace('\\', '/');
                if (!includeTestFolder && FolderStandardConfig.IsInTestFolder(movedPath))
                {
                    continue;
                }

                if (exclusions != null && exclusions.IsExcluded(movedPath))
                {
                    continue;
                }

                if (!index.RecordsByPath.TryGetValue(movedPath, out ProjectAssetRecord movedRec))
                {
                    continue;
                }

                // 1) Check if the moved file itself landed outside its canonical CategoryRoot
                if (!FolderStandardConfig.IsInsideCategoryRoot(movedPath, movedRec.Category))
                {
                    string inherited = FindInheritedSubPathFromAnchors(movedRec, index);
                    string target = FolderStandardConfig.BuildTargetFolder(movedRec.Category, inherited);
                    if (proposedPaths.Add(movedPath))
                    {
                        proposals.Add(new FolderMoveProposal(
                            movedPath,
                            movedRec.Category,
                            target,
                            $"Файл перемещён вне корневой папки «{FolderStandardConfig.GetCategoryRoot(movedRec.Category)}»",
                            isSharedAsset: false));
                    }

                    continue;
                }

                // 2) If an anchor (Model / Prefab) moved into a refined or new subfolder, sync its non-shared dependents
                if (movedRec.Category != AssetCategory.Model && movedRec.Category != AssetCategory.Prefab)
                {
                    continue;
                }

                if (!FolderStandardConfig.TryGetSubPath(movedPath, movedRec.Category, out string newSubPath))
                {
                    continue;
                }

                List<string> related = CollectRelatedPaths(movedPath, movedRec.Category, index);
                for (int r = 0; r < related.Count; r++)
                {
                    string relPath = related[r];
                    if (string.Equals(relPath, movedPath, StringComparison.OrdinalIgnoreCase) ||
                        proposedPaths.Contains(relPath))
                    {
                        continue;
                    }

                    if (!index.RecordsByPath.TryGetValue(relPath, out ProjectAssetRecord relRec))
                    {
                        continue;
                    }

                    bool isShared = IsLikelySharedAsset(relPath, relRec, movedPath, index);
                    if (isShared)
                    {
                        continue;
                    }

                    string targetFolder = FolderStandardConfig.BuildTargetFolder(relRec.Category, newSubPath);
                    string currentFolder = Path.GetDirectoryName(relPath)?.Replace('\\', '/') ?? string.Empty;
                    if (!string.Equals(currentFolder, targetFolder, StringComparison.OrdinalIgnoreCase))
                    {
                        proposedPaths.Add(relPath);
                        proposals.Add(new FolderMoveProposal(
                            relPath,
                            relRec.Category,
                            targetFolder,
                            $"Перемещён «{Path.GetFileName(movedPath)}» -> синхронизация папки",
                            isSharedAsset: false));
                    }
                }
            }

            return proposals;
        }

        public static void ApplyMoves(
            IReadOnlyList<FolderMoveProposal> proposals,
            out int movedCount,
            out int failedCount,
            out List<string> errors)
        {
            movedCount = 0;
            failedCount = 0;
            errors = new List<string>();

            var ensuredFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // Pre-create target folders inside StartAssetEditing batch for speed
            AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < proposals.Count; i++)
                {
                    FolderMoveProposal p = proposals[i];
                    if (!p.ShouldMove)
                    {
                        continue;
                    }

                    if (ensuredFolders.Add(p.TargetFolder))
                    {
                        SnakeCaseUtility.EnsureFolderExists(p.TargetFolder);
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            for (int i = 0; i < proposals.Count; i++)
            {
                FolderMoveProposal p = proposals[i];
                if (!p.ShouldMove)
                {
                    continue;
                }

                if (string.Equals(p.AssetPath, p.TargetPath, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (File.Exists(p.TargetPath))
                {
                    failedCount++;
                    errors.Add($"{p.AssetPath}: целевой файл «{p.TargetPath}» уже существует.");
                    continue;
                }

                string moveError = AssetDatabase.MoveAsset(p.AssetPath, p.TargetPath);
                if (!string.IsNullOrEmpty(moveError))
                {
                    failedCount++;
                    errors.Add($"{p.AssetPath} -> {p.TargetPath}: {moveError}");
                    continue;
                }

                movedCount++;
            }

            if (movedCount > 0)
            {
                AssetDatabase.SaveAssets();
            }
        }

        private static ProjectIndex BuildProjectIndex(
            string rootFolder,
            bool includeTestFolder,
            AssetOrganizerExclusionStore exclusions = null)
        {
            var index = new ProjectIndex();
            string scanRoot = AssetDatabase.IsValidFolder(rootFolder)
                ? rootFolder.TrimEnd('/').Replace('\\', '/')
                : FolderStandardConfig.ProjectGameRoot;

            string[] guids = AssetDatabase.FindAssets(string.Empty, new[] { scanRoot });
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]).Replace('\\', '/');
                if (string.IsNullOrEmpty(path) || !seen.Add(path) || AssetDatabase.IsValidFolder(path))
                {
                    continue;
                }

                if (!includeTestFolder && FolderStandardConfig.IsInTestFolder(path))
                {
                    continue;
                }

                if (exclusions != null && exclusions.IsExcluded(path, guids[i]))
                {
                    continue;
                }

                if (!AssetNamingScanner.TryClassifyAsset(path, out AssetCategory category, out _, out _))
                {
                    continue;
                }

                if (category == AssetCategory.Scene)
                {
                    continue;
                }

                ExtractStems(path, category, out string stem, out string baseStem);
                var record = new ProjectAssetRecord
                {
                    Path = path,
                    Category = category,
                    Stem = stem,
                    BaseStem = baseStem
                };

                index.RecordsByPath[path] = record;

                if (!string.IsNullOrEmpty(stem))
                {
                    if (!index.ByStem.TryGetValue(stem, out List<ProjectAssetRecord> list))
                    {
                        list = new List<ProjectAssetRecord>();
                        index.ByStem[stem] = list;
                    }

                    list.Add(record);
                }

                if (!string.IsNullOrEmpty(baseStem) && baseStem.Length >= 4)
                {
                    if (!index.ByBaseStem.TryGetValue(baseStem, out List<ProjectAssetRecord> baseList))
                    {
                        baseList = new List<ProjectAssetRecord>();
                        index.ByBaseStem[baseStem] = baseList;
                    }

                    baseList.Add(record);
                }

                string ext = Path.GetExtension(path);
                if (string.Equals(ext, ".prefab", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(ext, ".mat", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(ext, ".playable", StringComparison.OrdinalIgnoreCase) ||
                    category == AssetCategory.Model)
                {
                    string[] deps = AssetDatabase.GetDependencies(path, recursive: false);
                    index.DirectDeps[path] = deps;

                    for (int d = 0; d < deps.Length; d++)
                    {
                        string dep = deps[d].Replace('\\', '/');
                        if (string.Equals(dep, path, StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        if (!index.ReverseDeps.TryGetValue(dep, out List<string> revList))
                        {
                            revList = new List<string>();
                            index.ReverseDeps[dep] = revList;
                        }

                        revList.Add(path);
                    }
                }
            }

            return index;
        }

        private static List<string> CollectRelatedPaths(
            string anchorPath,
            AssetCategory anchorCategory,
            ProjectIndex index)
        {
            var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { anchorPath };
            if (!index.RecordsByPath.TryGetValue(anchorPath, out ProjectAssetRecord anchorRec))
            {
                return new List<string>(found);
            }

            // 1. Controlled, directional dependency traversal (never bounce across shared materials or composite prefabs)
            if (anchorCategory == AssetCategory.Prefab || anchorCategory == AssetCategory.BoxVolumePrefab)
            {
                CollectOwnedDependenciesOfPrefab(anchorPath, anchorRec, index, found);
            }
            else if (anchorCategory == AssetCategory.Model || anchorCategory == AssetCategory.Collision)
            {
                CollectDirectMaterialAndTextureDeps(anchorPath, anchorRec, index, found);

                // Include only Prefabs whose primary/exclusive model is this model (or matching stem)
                if (index.ReverseDeps.TryGetValue(anchorPath, out List<string> revList))
                {
                    for (int i = 0; i < revList.Count; i++)
                    {
                        string revPath = revList[i];
                        if (!index.RecordsByPath.TryGetValue(revPath, out ProjectAssetRecord revRec))
                        {
                            continue;
                        }

                        if ((revRec.Category == AssetCategory.Prefab || revRec.Category == AssetCategory.BoxVolumePrefab) &&
                            IsPrefabPrimarilyOwnedByModel(revPath, revRec, anchorPath, anchorRec, index))
                        {
                            found.Add(revPath);
                            CollectOwnedDependenciesOfPrefab(revPath, anchorRec, index, found);
                        }
                    }
                }
            }
            else if (anchorCategory == AssetCategory.Material)
            {
                CollectDirectMaterialAndTextureDeps(anchorPath, anchorRec, index, found);

                if (!IsSharedHubAsset(anchorPath, anchorRec, anchorRec, index) &&
                    index.ReverseDeps.TryGetValue(anchorPath, out List<string> revList))
                {
                    for (int i = 0; i < revList.Count; i++)
                    {
                        string revPath = revList[i];
                        if (index.RecordsByPath.TryGetValue(revPath, out ProjectAssetRecord revRec) &&
                            (revRec.Category == AssetCategory.Prefab || revRec.Category == AssetCategory.Model))
                        {
                            found.Add(revPath);
                        }
                    }
                }
            }
            else if (anchorCategory == AssetCategory.Texture)
            {
                if (!IsSharedHubAsset(anchorPath, anchorRec, anchorRec, index) &&
                    index.ReverseDeps.TryGetValue(anchorPath, out List<string> revList))
                {
                    for (int i = 0; i < revList.Count; i++)
                    {
                        string revPath = revList[i];
                        if (index.RecordsByPath.TryGetValue(revPath, out ProjectAssetRecord revRec) &&
                            revRec.Category == AssetCategory.Material &&
                            !IsSharedHubAsset(revPath, revRec, anchorRec, index))
                        {
                            found.Add(revPath);
                        }
                    }
                }
            }
            else if (anchorCategory == AssetCategory.Timeline)
            {
                if (index.DirectDeps.TryGetValue(anchorPath, out string[] deps))
                {
                    for (int d = 0; d < deps.Length; d++)
                    {
                        string dep = deps[d].Replace('\\', '/');
                        if (index.RecordsByPath.TryGetValue(dep, out ProjectAssetRecord depRec) &&
                            (depRec.Category == AssetCategory.Sound ||
                             depRec.Category == AssetCategory.Data ||
                             depRec.Category == AssetCategory.VolumeProfile))
                        {
                            found.Add(dep);
                        }
                    }
                }
            }

            // 2. Exact stem matches (e.g., mdl_crate_wood <-> col_crate_wood, pf_crate_wood, mat_crate_wood, t_crate_wood_bc)
            if (!string.IsNullOrEmpty(anchorRec.Stem) &&
                index.ByStem.TryGetValue(anchorRec.Stem, out List<ProjectAssetRecord> exactStemMatches))
            {
                for (int i = 0; i < exactStemMatches.Count; i++)
                {
                    found.Add(exactStemMatches[i].Path);
                }
            }

            // 3. BaseStem fallback ONLY for support assets (sfx_crate_01, col_crate_01, data_crate_01), never cross-linking different models/prefabs
            if (!string.IsNullOrEmpty(anchorRec.BaseStem) &&
                anchorRec.BaseStem.Length >= 5 &&
                index.ByBaseStem.TryGetValue(anchorRec.BaseStem, out List<ProjectAssetRecord> baseStemMatches))
            {
                for (int i = 0; i < baseStemMatches.Count; i++)
                {
                    ProjectAssetRecord candidate = baseStemMatches[i];
                    if (candidate.Category == anchorCategory ||
                        candidate.Category == AssetCategory.Model ||
                        candidate.Category == AssetCategory.Prefab ||
                        candidate.Category == AssetCategory.BoxVolumePrefab)
                    {
                        continue;
                    }

                    if (candidate.Category == AssetCategory.Collision ||
                        candidate.Category == AssetCategory.Sound ||
                        candidate.Category == AssetCategory.Data)
                    {
                        found.Add(candidate.Path);
                    }
                }
            }

            return new List<string>(found);
        }

        private static void CollectOwnedDependenciesOfPrefab(
            string prefabPath,
            ProjectAssetRecord anchorRec,
            ProjectIndex index,
            HashSet<string> found)
        {
            if (!index.DirectDeps.TryGetValue(prefabPath, out string[] deps))
            {
                return;
            }

            int referencedModelCount = 0;
            for (int d = 0; d < deps.Length; d++)
            {
                string dep = deps[d].Replace('\\', '/');
                if (index.RecordsByPath.TryGetValue(dep, out ProjectAssetRecord depRec) &&
                    depRec.Category == AssetCategory.Model)
                {
                    referencedModelCount++;
                }
            }

            for (int d = 0; d < deps.Length; d++)
            {
                string dep = deps[d].Replace('\\', '/');
                if (!index.RecordsByPath.TryGetValue(dep, out ProjectAssetRecord depRec))
                {
                    continue;
                }

                // Never pull nested prefabs from a composite room/layout prefab unless they share exact stem
                if (depRec.Category == AssetCategory.Prefab || depRec.Category == AssetCategory.BoxVolumePrefab)
                {
                    if (!string.IsNullOrEmpty(anchorRec.Stem) &&
                        string.Equals(depRec.Stem, anchorRec.Stem, StringComparison.Ordinal))
                    {
                        found.Add(dep);
                    }

                    continue;
                }

                // If this prefab is a composite assembly with multiple distinct models, only pull models matching its stem
                if (depRec.Category == AssetCategory.Model && referencedModelCount > 1)
                {
                    if (!string.IsNullOrEmpty(anchorRec.Stem) &&
                        string.Equals(depRec.Stem, anchorRec.Stem, StringComparison.Ordinal))
                    {
                        found.Add(dep);
                    }

                    continue;
                }

                if (depRec.Category == AssetCategory.Material)
                {
                    found.Add(dep);
                    // Only drill into textures of this material if the material is NOT a shared hub
                    if (!IsSharedHubAsset(dep, depRec, anchorRec, index))
                    {
                        CollectDirectMaterialAndTextureDeps(dep, anchorRec, index, found);
                    }

                    continue;
                }

                if (depRec.Category == AssetCategory.Model ||
                    depRec.Category == AssetCategory.Collision ||
                    depRec.Category == AssetCategory.Texture ||
                    depRec.Category == AssetCategory.Sprite ||
                    depRec.Category == AssetCategory.Sound ||
                    depRec.Category == AssetCategory.Data ||
                    depRec.Category == AssetCategory.VolumeProfile)
                {
                    found.Add(dep);
                }
            }
        }

        private static void CollectDirectMaterialAndTextureDeps(
            string assetPath,
            ProjectAssetRecord anchorRec,
            ProjectIndex index,
            HashSet<string> found)
        {
            if (!index.DirectDeps.TryGetValue(assetPath, out string[] deps))
            {
                return;
            }

            for (int d = 0; d < deps.Length; d++)
            {
                string dep = deps[d].Replace('\\', '/');
                if (!index.RecordsByPath.TryGetValue(dep, out ProjectAssetRecord depRec))
                {
                    continue;
                }

                if (depRec.Category == AssetCategory.Texture || depRec.Category == AssetCategory.Sprite)
                {
                    found.Add(dep);
                }
                else if (depRec.Category == AssetCategory.Material)
                {
                    found.Add(dep);
                    if (!IsSharedHubAsset(dep, depRec, anchorRec, index))
                    {
                        CollectDirectMaterialAndTextureDeps(dep, anchorRec, index, found);
                    }
                }
            }
        }

        private static bool IsPrefabPrimarilyOwnedByModel(
            string prefabPath,
            ProjectAssetRecord prefabRec,
            string modelPath,
            ProjectAssetRecord modelRec,
            ProjectIndex index)
        {
            if (!string.IsNullOrEmpty(modelRec.Stem) &&
                string.Equals(prefabRec.Stem, modelRec.Stem, StringComparison.Ordinal))
            {
                return true;
            }

            if (!index.DirectDeps.TryGetValue(prefabPath, out string[] deps))
            {
                return false;
            }

            int distinctModels = 0;
            for (int i = 0; i < deps.Length; i++)
            {
                string dep = deps[i].Replace('\\', '/');
                if (index.RecordsByPath.TryGetValue(dep, out ProjectAssetRecord depRec) &&
                    depRec.Category == AssetCategory.Model)
                {
                    distinctModels++;
                }
            }

            return distinctModels == 1;
        }

        private static bool IsSharedHubAsset(
            string candidatePath,
            ProjectAssetRecord candidateRec,
            ProjectAssetRecord anchorRec,
            ProjectIndex index)
        {
            if (HasSharedNamingOrCategory(candidatePath, candidateRec))
            {
                return true;
            }

            int distinctReferrerGroups = CountDistinctReferrerGroups(candidatePath, index);
            if (distinctReferrerGroups > 1)
            {
                return true;
            }

            // Transitive check: a texture used by a shared material is also shared
            if ((candidateRec.Category == AssetCategory.Texture || candidateRec.Category == AssetCategory.Sprite) &&
                index.ReverseDeps.TryGetValue(candidatePath, out List<string> matReferrers))
            {
                for (int i = 0; i < matReferrers.Count; i++)
                {
                    string matPath = matReferrers[i];
                    if (index.RecordsByPath.TryGetValue(matPath, out ProjectAssetRecord matRec) &&
                        matRec.Category == AssetCategory.Material &&
                        (HasSharedNamingOrCategory(matPath, matRec) || CountDistinctReferrerGroups(matPath, index) > 1))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool HasSharedNamingOrCategory(string assetPath, ProjectAssetRecord rec)
        {
            string lowerPath = assetPath.ToLowerInvariant();
            if (lowerPath.Contains("/atlas/") ||
                lowerPath.Contains("/shared/") ||
                lowerPath.Contains("/common/") ||
                lowerPath.Contains("_atlas") ||
                lowerPath.Contains("_palette") ||
                lowerPath.Contains("_shared") ||
                lowerPath.Contains("shared_"))
            {
                return true;
            }

            return rec.Category == AssetCategory.Font ||
                   rec.Category == AssetCategory.Atlas ||
                   rec.Category == AssetCategory.Music;
        }

        private static int CountDistinctReferrerGroups(string candidatePath, ProjectIndex index)
        {
            if (!index.ReverseDeps.TryGetValue(candidatePath, out List<string> referrers) || referrers.Count <= 1)
            {
                return referrers != null ? referrers.Count : 0;
            }

            var seenGroups = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < referrers.Count; i++)
            {
                if (!index.RecordsByPath.TryGetValue(referrers[i], out ProjectAssetRecord refRec))
                {
                    continue;
                }

                string groupKey = !string.IsNullOrEmpty(refRec.Stem) ? refRec.Stem : refRec.Path;
                seenGroups.Add(groupKey);
            }

            return seenGroups.Count;
        }

        private static bool IsLikelySharedAsset(
            string candidatePath,
            ProjectAssetRecord candidateRec,
            string anchorPath,
            ProjectIndex index)
        {
            index.RecordsByPath.TryGetValue(anchorPath, out ProjectAssetRecord anchorRec);
            return IsSharedHubAsset(candidatePath, candidateRec, anchorRec, index);
        }

        private static string ResolveAnchorSubPath(string anchorPath, AssetCategory anchorCategory)
        {
            if (FolderStandardConfig.TryGetSubPath(anchorPath, anchorCategory, out string subPath))
            {
                return subPath;
            }

            return string.Empty;
        }

        private static string FindInheritedSubPathFromAnchors(ProjectAssetRecord rec, ProjectIndex index)
        {
            if (index.ReverseDeps.TryGetValue(rec.Path, out List<string> rev))
            {
                for (int i = 0; i < rev.Count; i++)
                {
                    if (index.RecordsByPath.TryGetValue(rev[i], out ProjectAssetRecord parentRec) &&
                        FolderStandardConfig.TryGetSubPath(parentRec.Path, parentRec.Category, out string sub))
                    {
                        return sub;
                    }
                }
            }

            if (!string.IsNullOrEmpty(rec.Stem) &&
                index.ByStem.TryGetValue(rec.Stem, out List<ProjectAssetRecord> matches))
            {
                for (int i = 0; i < matches.Count; i++)
                {
                    ProjectAssetRecord other = matches[i];
                    if ((other.Category == AssetCategory.Model || other.Category == AssetCategory.Prefab) &&
                        FolderStandardConfig.TryGetSubPath(other.Path, other.Category, out string sub))
                    {
                        return sub;
                    }
                }
            }

            return string.Empty;
        }

        public static void ExtractStems(
            string assetPath,
            AssetCategory category,
            out string stem,
            out string baseStem)
        {
            string fileName = Path.GetFileNameWithoutExtension(assetPath);
            // Pass empty assetPath so SuggestName never synthesizes a false stem from the parent folder name
            string normalized = AssetNamingRules.SuggestName(
                fileName,
                string.Empty,
                category,
                isNormalMap: false,
                isSdfFontAsset: false);

            // Remove known prefix
            string withoutPrefix = AssetNamingRules.StripKnownPrefix(normalized);

            // Remove texture channel suffix or _sdf suffix
            if (category == AssetCategory.Texture)
            {
                for (int i = 0; i < AssetNamingRules.TextureChannelSuffixes.Length; i++)
                {
                    string s = AssetNamingRules.TextureChannelSuffixes[i].Suffix;
                    if (withoutPrefix.EndsWith(s, StringComparison.Ordinal))
                    {
                        withoutPrefix = withoutPrefix.Substring(0, withoutPrefix.Length - s.Length);
                        break;
                    }
                }
            }
            else if (category == AssetCategory.Font && withoutPrefix.EndsWith("_sdf", StringComparison.Ordinal))
            {
                withoutPrefix = withoutPrefix.Substring(0, withoutPrefix.Length - 4);
            }

            if (string.IsNullOrEmpty(withoutPrefix) ||
                withoutPrefix.Length < 2 ||
                GenericStems.Contains(withoutPrefix))
            {
                stem = string.Empty;
                baseStem = string.Empty;
                return;
            }

            stem = withoutPrefix;
            string strippedDigits = TrailingDigitsRegex.Replace(withoutPrefix, string.Empty);
            baseStem = !string.IsNullOrEmpty(strippedDigits) &&
                       strippedDigits.Length >= 2 &&
                       !GenericStems.Contains(strippedDigits)
                ? strippedDigits
                : string.Empty;
        }
    }
}
