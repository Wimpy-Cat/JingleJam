using System;
using System.IO;
using UnityEngine;

namespace CoopGame.Editor.AssetNaming
{
    [Serializable]
    public sealed class AssetNamingSettingsData
    {
        public bool ignoreTextureChannelSuffix;
    }

    public sealed class AssetNamingSettingsStore
    {
        public const string StorageRelativePath = "ProjectSettings/AssetNamingSettings.json";

        public AssetNamingSettingsData Settings { get; private set; } = new AssetNamingSettingsData();

        public bool RequireTextureChannelSuffix => !Settings.ignoreTextureChannelSuffix;

        public void Load()
        {
            Settings = new AssetNamingSettingsData();
            string fullPath = GetStorageFullPath();
            if (!File.Exists(fullPath))
            {
                return;
            }

            try
            {
                string json = File.ReadAllText(fullPath);
                if (!string.IsNullOrWhiteSpace(json))
                {
                    AssetNamingSettingsData loaded = JsonUtility.FromJson<AssetNamingSettingsData>(json);
                    if (loaded != null)
                    {
                        Settings = loaded;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[AssetNaming] Не удалось прочитать {StorageRelativePath}: {ex.Message}");
            }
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

                string json = JsonUtility.ToJson(Settings, prettyPrint: true);
                File.WriteAllText(fullPath, json);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[AssetNaming] Не удалось сохранить {StorageRelativePath}: {ex.Message}");
            }
        }

        public void SetIgnoreTextureChannelSuffix(bool ignore)
        {
            if (Settings.ignoreTextureChannelSuffix == ignore)
            {
                return;
            }

            Settings.ignoreTextureChannelSuffix = ignore;
            Save();
        }

        public void ResetToDefaults()
        {
            Settings = new AssetNamingSettingsData();
            Save();
        }

        private static string GetStorageFullPath()
        {
            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? string.Empty;
            return Path.Combine(projectRoot, StorageRelativePath);
        }
    }
}
