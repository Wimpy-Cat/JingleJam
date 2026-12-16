using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CoopGame.Editor.AssetNaming
{
    public enum ResolutionAction
    {
        Ignore,
        AutoRename,
        ManualRename
    }

    public sealed class AssetAuditItem
    {
        public string AssetPath { get; }
        public string FolderPath { get; }
        public string FileNameWithoutExt { get; }
        public string Extension { get; }
        public AssetCategory Category { get; private set; }
        public bool IsNormalMap { get; }
        public bool IsSdfFont { get; }
        public bool RequireTextureChannelSuffix { get; private set; }
        public bool IsValid { get; private set; }
        public string ErrorReason { get; private set; }
        public string SuggestedName { get; private set; }
        public ResolutionAction Action { get; set; }
        public string ManualName { get; set; }

        public AssetAuditItem(
            string assetPath,
            AssetCategory category,
            bool isNormalMap,
            bool isSdfFont,
            bool requireTextureChannelSuffix = true)
        {
            AssetPath = assetPath;
            FolderPath = Path.GetDirectoryName(assetPath)?.Replace('\\', '/') ?? string.Empty;
            FileNameWithoutExt = Path.GetFileNameWithoutExtension(assetPath);
            Extension = Path.GetExtension(assetPath);
            Category = category;
            IsNormalMap = isNormalMap;
            IsSdfFont = isSdfFont;
            RequireTextureChannelSuffix = requireTextureChannelSuffix;
            Action = ResolutionAction.Ignore;

            Recalculate();
            ManualName = SuggestedName;
        }

        public void SetCategory(AssetCategory newCategory)
        {
            if (Category == newCategory)
            {
                return;
            }

            bool wasManualSynced = ManualName == SuggestedName;
            Category = newCategory;
            Recalculate();
            if (wasManualSynced)
            {
                ManualName = SuggestedName;
            }
        }

        public void Recalculate(bool? requireTextureChannelSuffix = null)
        {
            bool wasManualSynced = ManualName == SuggestedName;
            if (requireTextureChannelSuffix.HasValue)
            {
                RequireTextureChannelSuffix = requireTextureChannelSuffix.Value;
            }

            IsValid = AssetNamingRules.ValidateName(
                FileNameWithoutExt,
                Category,
                IsSdfFont,
                RequireTextureChannelSuffix,
                out string reason);
            ErrorReason = reason;
            SuggestedName = IsValid
                ? FileNameWithoutExt
                : AssetNamingRules.SuggestName(
                    FileNameWithoutExt,
                    AssetPath,
                    Category,
                    IsNormalMap,
                    IsSdfFont,
                    RequireTextureChannelSuffix);

            if (IsValid && Action == ResolutionAction.AutoRename)
            {
                Action = ResolutionAction.Ignore;
            }

            if (wasManualSynced)
            {
                ManualName = SuggestedName;
            }
        }

        public string GetTargetFileNameWithoutExt()
        {
            return Action switch
            {
                ResolutionAction.AutoRename => SuggestedName,
                ResolutionAction.ManualRename => ManualName?.Trim() ?? string.Empty,
                _ => FileNameWithoutExt
            };
        }
    }

    public static class AssetNamingScanner
    {
        private static readonly HashSet<string> ModelExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".fbx", ".obj", ".blend", ".dae", ".3ds", ".gltf", ".glb"
        };

        private static readonly HashSet<string> ImageExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".png", ".jpg", ".jpeg", ".tga", ".psd", ".tif", ".tiff", ".exr", ".hdr", ".bmp", ".webp", ".svg"
        };

        private static readonly HashSet<string> AudioExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".wav", ".ogg", ".mp3", ".aiff", ".aif", ".flac"
        };

        private static readonly HashSet<string> FontExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".ttf", ".otf", ".ttc", ".fontsettings"
        };

        private static readonly HashSet<string> DataExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".json", ".xml", ".csv", ".yaml", ".yml", ".bytes", ".inputactions"
        };

        private static readonly HashSet<string> AtlasExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".spriteatlas", ".spriteatlasv2"
        };

        public static List<AssetAuditItem> ScanFolder(string rootFolder)
        {
            return ScanFolder(rootFolder, null, requireTextureChannelSuffix: true, out _);
        }

        public static List<AssetAuditItem> ScanFolder(
            string rootFolder,
            AssetNamingExclusionStore exclusions,
            out int excludedCount)
        {
            return ScanFolder(rootFolder, exclusions, requireTextureChannelSuffix: true, out excludedCount);
        }

        public static List<AssetAuditItem> ScanFolder(
            string rootFolder,
            AssetNamingExclusionStore exclusions,
            bool requireTextureChannelSuffix,
            out int excludedCount)
        {
            excludedCount = 0;
            var results = new List<AssetAuditItem>();
            if (string.IsNullOrWhiteSpace(rootFolder) || !AssetDatabase.IsValidFolder(rootFolder))
            {
                return results;
            }

            exclusions?.RefreshMovedPaths(saveIfChanged: true);

            string normalizedRoot = rootFolder.TrimEnd('/').Replace('\\', '/');
            string[] guids = AssetDatabase.FindAssets(string.Empty, new[] { normalizedRoot });
            var seenPaths = new HashSet<string>(StringComparer.Ordinal);

            for (int i = 0; i < guids.Length; i++)
            {
                string guid = guids[i];
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path) || !seenPaths.Add(path))
                {
                    continue;
                }

                if (AssetDatabase.IsValidFolder(path))
                {
                    continue;
                }

                if (exclusions != null && exclusions.IsExcluded(path, guid))
                {
                    excludedCount++;
                    continue;
                }

                if (!TryClassifyAsset(
                        path,
                        out AssetCategory category,
                        out bool isNormalMap,
                        out bool isSdfFont))
                {
                    continue;
                }

                results.Add(new AssetAuditItem(path, category, isNormalMap, isSdfFont, requireTextureChannelSuffix));
            }

            results.Sort((a, b) => string.Compare(a.AssetPath, b.AssetPath, StringComparison.OrdinalIgnoreCase));
            return results;
        }

        public static void ApplyRenames(
            IReadOnlyList<AssetAuditItem> items,
            out int renamedCount,
            out int failedCount,
            out List<string> errors)
        {
            renamedCount = 0;
            failedCount = 0;
            errors = new List<string>();

            var plannedTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < items.Count; i++)
            {
                AssetAuditItem item = items[i];
                if (item.Action == ResolutionAction.Ignore)
                {
                    continue;
                }

                string targetName = item.GetTargetFileNameWithoutExt();
                if (string.IsNullOrWhiteSpace(targetName))
                {
                    failedCount++;
                    errors.Add($"{item.AssetPath}: пустое целевое имя.");
                    continue;
                }

                if (string.Equals(targetName, item.FileNameWithoutExt, StringComparison.Ordinal))
                {
                    continue;
                }

                string targetPath = string.IsNullOrEmpty(item.FolderPath)
                    ? targetName + item.Extension
                    : $"{item.FolderPath}/{targetName}{item.Extension}";

                bool isCaseOnlyChange = string.Equals(
                    targetName,
                    item.FileNameWithoutExt,
                    StringComparison.OrdinalIgnoreCase);

                if (!isCaseOnlyChange &&
                    (plannedTargets.Contains(targetPath) || !string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(targetPath))))
                {
                    // On disk/AssetDatabase check if asset actually exists at targetPath
                    if (File.Exists(targetPath) || plannedTargets.Contains(targetPath))
                    {
                        failedCount++;
                        errors.Add($"{item.AssetPath}: файл «{targetName}{item.Extension}» уже существует в этой папке.");
                        continue;
                    }
                }

                string renameError = AssetDatabase.RenameAsset(item.AssetPath, targetName);
                if (!string.IsNullOrEmpty(renameError))
                {
                    failedCount++;
                    errors.Add($"{item.AssetPath} -> {targetName}: {renameError}");
                    continue;
                }

                plannedTargets.Add(targetPath);
                renamedCount++;
            }

            if (renamedCount > 0)
            {
                AssetDatabase.SaveAssets();
            }
        }

        public static bool TryClassifyAsset(
            string assetPath,
            out AssetCategory category,
            out bool isNormalMap,
            out bool isSdfFont)
        {
            category = AssetCategory.Data;
            isNormalMap = false;
            isSdfFont = false;

            string ext = Path.GetExtension(assetPath);
            string fileNameLower = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            string pathLower = assetPath.ToLowerInvariant();

            if (string.Equals(ext, ".prefab", StringComparison.OrdinalIgnoreCase))
            {
                category = LooksLikeBoxVolumePrefab(assetPath, fileNameLower)
                    ? AssetCategory.BoxVolumePrefab
                    : AssetCategory.Prefab;
                return true;
            }

            if (string.Equals(ext, ".playable", StringComparison.OrdinalIgnoreCase))
            {
                category = AssetCategory.Timeline;
                return true;
            }

            if (string.Equals(ext, ".mat", StringComparison.OrdinalIgnoreCase))
            {
                category = AssetCategory.Material;
                return true;
            }

            if (string.Equals(ext, ".unity", StringComparison.OrdinalIgnoreCase))
            {
                category = AssetCategory.Scene;
                return true;
            }

            if (AtlasExtensions.Contains(ext))
            {
                category = AssetCategory.Atlas;
                return true;
            }

            if (ModelExtensions.Contains(ext))
            {
                category = LooksLikeCollision(fileNameLower, pathLower)
                    ? AssetCategory.Collision
                    : AssetCategory.Model;
                return true;
            }

            if (AudioExtensions.Contains(ext))
            {
                category = LooksLikeMusic(fileNameLower, pathLower)
                    ? AssetCategory.Music
                    : AssetCategory.Sound;
                return true;
            }

            if (FontExtensions.Contains(ext))
            {
                category = AssetCategory.Font;
                return true;
            }

            if (ImageExtensions.Contains(ext))
            {
                TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if ((importer != null && importer.textureType == TextureImporterType.Sprite) ||
                    pathLower.Contains("/sprites/"))
                {
                    category = AssetCategory.Sprite;
                }
                else
                {
                    category = AssetCategory.Texture;
                    isNormalMap = importer != null && importer.textureType == TextureImporterType.NormalMap;
                }

                return true;
            }

            if (DataExtensions.Contains(ext))
            {
                category = AssetCategory.Data;
                return true;
            }

            if (string.Equals(ext, ".asset", StringComparison.OrdinalIgnoreCase))
            {
                Type mainType = AssetDatabase.GetMainAssetTypeAtPath(assetPath);
                if (mainType == null)
                {
                    return false;
                }

                if (mainType.Name == "VolumeProfile")
                {
                    category = AssetCategory.VolumeProfile;
                    return true;
                }

                if (mainType.Name == "TMP_FontAsset" || mainType.Name == "FontAsset")
                {
                    category = AssetCategory.Font;
                    isSdfFont = true;
                    return true;
                }

                if (mainType.Name.Contains("SpriteAtlas"))
                {
                    category = AssetCategory.Atlas;
                    return true;
                }

                if (typeof(Material).IsAssignableFrom(mainType))
                {
                    category = AssetCategory.Material;
                    return true;
                }

                if (typeof(Mesh).IsAssignableFrom(mainType))
                {
                    category = LooksLikeCollision(fileNameLower, pathLower)
                        ? AssetCategory.Collision
                        : AssetCategory.Model;
                    return true;
                }

                if (typeof(ScriptableObject).IsAssignableFrom(mainType))
                {
                    string ns = mainType.Namespace ?? string.Empty;
                    if (ns.StartsWith("UnityEngine.Rendering", StringComparison.Ordinal) ||
                        ns.StartsWith("UnityEditor", StringComparison.Ordinal) ||
                        mainType.Name.Contains("Settings") ||
                        mainType.Name.Contains("Profile"))
                    {
                        return false;
                    }

                    category = AssetCategory.Data;
                    return true;
                }
            }

            return false;
        }

        private static bool LooksLikeBoxVolumePrefab(string assetPath, string fileNameLower)
        {
            if (fileNameLower.StartsWith("pf_vol_", StringComparison.Ordinal))
            {
                return true;
            }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null)
            {
                return false;
            }

            Component[] rootComponents = prefab.GetComponents<Component>();
            for (int i = 0; i < rootComponents.Length; i++)
            {
                Component comp = rootComponents[i];
                if (comp != null && comp.GetType().Name == "Volume")
                {
                    return true;
                }
            }

            return false;
        }

        private static bool LooksLikeCollision(string fileNameLower, string pathLower)
        {
            return fileNameLower.StartsWith("col_", StringComparison.Ordinal) ||
                   fileNameLower.StartsWith("ucx_", StringComparison.Ordinal) ||
                   fileNameLower.Contains("collision") ||
                   fileNameLower.Contains("collider") ||
                   pathLower.Contains("/collision") ||
                   pathLower.Contains("/colliders");
        }

        private static bool LooksLikeMusic(string fileNameLower, string pathLower)
        {
            return fileNameLower.StartsWith("mus_", StringComparison.Ordinal) ||
                   fileNameLower.StartsWith("bgm_", StringComparison.Ordinal) ||
                   fileNameLower.Contains("music") ||
                   fileNameLower.Contains("soundtrack") ||
                   fileNameLower.Contains("_bgm") ||
                   fileNameLower.Contains("_ost") ||
                   pathLower.Contains("/music") ||
                   pathLower.Contains("/bgm");
        }
    }
}
