using System;
using System.Collections.Generic;
using System.IO;
using CoopGame.Editor.AssetNaming;

namespace CoopGame.Editor.AssetOrganizer
{
    public static class FolderStandardConfig
    {
        public const string ProjectGameRoot = "Assets/!Game";
        public const string TestFolderRoot = "Assets/!Game/Test";

        private static readonly Dictionary<AssetCategory, string> CategoryRoots =
            new Dictionary<AssetCategory, string>
            {
                { AssetCategory.Model, "Assets/!Game/Art/Models" },
                { AssetCategory.Collision, "Assets/!Game/Art/Models" },
                { AssetCategory.Prefab, "Assets/!Game/Art/Prefabs" },
                { AssetCategory.BoxVolumePrefab, "Assets/!Game/Art/Prefabs/Volumes" },
                { AssetCategory.Material, "Assets/!Game/Art/Materials" },
                { AssetCategory.Texture, "Assets/!Game/Art/Textures" },
                { AssetCategory.Sound, "Assets/!Game/Art/Audio/Sounds" },
                { AssetCategory.Music, "Assets/!Game/Art/Audio/Music" },
                { AssetCategory.Sprite, "Assets/!Game/Art/Sprites" },
                { AssetCategory.Atlas, "Assets/!Game/Art/Sprites/Atlases" },
                { AssetCategory.Font, "Assets/!Game/Art/Fonts" },
                { AssetCategory.Data, "Assets/!Game/Data" },
                { AssetCategory.VolumeProfile, "Assets/!Game/Art/VolumeProfiles" },
                { AssetCategory.Timeline, "Assets/!Game/Art/Timelines" },
                { AssetCategory.Scene, "Assets/!Game/Scenes" }
            };

        public static string GetCategoryRoot(AssetCategory category)
        {
            return CategoryRoots.TryGetValue(category, out string root)
                ? root
                : ProjectGameRoot;
        }

        public static bool IsInsideCategoryRoot(string assetPath, AssetCategory category)
        {
            return TryGetSubPath(assetPath, category, out _);
        }

        public static bool TryGetSubPath(string assetPath, AssetCategory category, out string subPath)
        {
            subPath = string.Empty;
            if (string.IsNullOrEmpty(assetPath))
            {
                return false;
            }

            string folder = Path.GetDirectoryName(assetPath)?.Replace('\\', '/').TrimEnd('/') ?? string.Empty;
            string root = GetCategoryRoot(category);

            if (string.Equals(folder, root, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (folder.StartsWith(root + "/", StringComparison.OrdinalIgnoreCase))
            {
                subPath = folder.Substring(root.Length + 1);
                return true;
            }

            return false;
        }

        public static string BuildTargetFolder(AssetCategory category, string subPath)
        {
            string root = GetCategoryRoot(category);
            if (string.IsNullOrWhiteSpace(subPath))
            {
                return root;
            }

            string cleanSub = subPath.Replace('\\', '/').Trim('/');
            return string.IsNullOrEmpty(cleanSub) ? root : $"{root}/{cleanSub}";
        }

        public static bool IsInTestFolder(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath))
            {
                return false;
            }

            string normalized = assetPath.Replace('\\', '/');
            return normalized.Equals(TestFolderRoot, StringComparison.OrdinalIgnoreCase) ||
                   normalized.StartsWith(TestFolderRoot + "/", StringComparison.OrdinalIgnoreCase);
        }

        public static IReadOnlyDictionary<AssetCategory, string> GetAllRoots()
        {
            return CategoryRoots;
        }
    }
}
