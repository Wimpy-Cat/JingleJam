using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CoopGame.Editor.PrefabRenameSync
{
    public enum PrefabRenameSyncMode
    {
        Off = 0,
        AskUser = 1,
        AutoSync = 2
    }

    public sealed class PrefabRenameWatcher : AssetPostprocessor
    {
        private const string ModePrefKey = "CoopGame.PrefabRenameSync.Mode";
        private const string NormalizeDotPrefKey = "CoopGame.PrefabRenameSync.NormalizeDot";

        private readonly struct PendingRename
        {
            public readonly string NewPrefabPath;
            public readonly string OldPrefabName;

            public PendingRename(string newPrefabPath, string oldPrefabName)
            {
                NewPrefabPath = newPrefabPath;
                OldPrefabName = oldPrefabName;
            }
        }

        private static readonly List<PendingRename> PendingRenames = new List<PendingRename>();
        private static bool _delayScheduled;
        private static bool _suppressed;

        public static PrefabRenameSyncMode Mode
        {
            get => (PrefabRenameSyncMode)EditorPrefs.GetInt(ModePrefKey, (int)PrefabRenameSyncMode.AskUser);
            set => EditorPrefs.SetInt(ModePrefKey, (int)value);
        }

        public static bool NormalizeCopyStyleToDot
        {
            get => EditorPrefs.GetBool(NormalizeDotPrefKey, true);
            set => EditorPrefs.SetBool(NormalizeDotPrefKey, value);
        }

        public static void ExecuteSuppressed(Action action)
        {
            _suppressed = true;
            try
            {
                action?.Invoke();
            }
            finally
            {
                _suppressed = false;
            }
        }

        private static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths)
        {
            if (_suppressed || Mode == PrefabRenameSyncMode.Off)
            {
                return;
            }

            if (movedAssets == null || movedFromAssetPaths == null || movedAssets.Length == 0)
            {
                return;
            }

            int count = Math.Min(movedAssets.Length, movedFromAssetPaths.Length);
            bool addedAny = false;

            for (int i = 0; i < count; i++)
            {
                string newPath = movedAssets[i]?.Replace('\\', '/') ?? string.Empty;
                string oldPath = movedFromAssetPaths[i]?.Replace('\\', '/') ?? string.Empty;

                if (!newPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) ||
                    !oldPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string oldName = Path.GetFileNameWithoutExtension(oldPath);
                string newName = Path.GetFileNameWithoutExtension(newPath);
                if (string.IsNullOrEmpty(oldName) ||
                    string.IsNullOrEmpty(newName) ||
                    string.Equals(oldName, newName, StringComparison.Ordinal))
                {
                    // Pure folder move without renaming
                    continue;
                }

                PendingRenames.Add(new PendingRename(newPath, oldName));
                addedAny = true;
            }

            if (addedAny && !_delayScheduled)
            {
                _delayScheduled = true;
                EditorApplication.delayCall += ProcessPendingRenames;
            }
        }

        private static void ProcessPendingRenames()
        {
            _delayScheduled = false;
            if (PendingRenames.Count == 0 || Mode == PrefabRenameSyncMode.Off)
            {
                PendingRenames.Clear();
                return;
            }

            PendingRename[] batch = PendingRenames.ToArray();
            PendingRenames.Clear();

            if (Mode == PrefabRenameSyncMode.AutoSync)
            {
                int totalInstances = 0;
                int totalPrefabs = 0;
                int totalScenes = 0;
                var allErrors = new List<string>();

                for (int i = 0; i < batch.Length; i++)
                {
                    List<PrefabRenameProposal> proposals = PrefabRenameSyncService.FindUsages(
                        batch[i].NewPrefabPath,
                        batch[i].OldPrefabName,
                        scanAllScenes: true,
                        scanNestedPrefabs: true,
                        includeCustomNames: false,
                        normalizeCopyStyleToDot: NormalizeCopyStyleToDot);

                    if (proposals.Count == 0)
                    {
                        continue;
                    }

                    PrefabRenameSyncService.ApplyProposals(
                        proposals,
                        out int renamed,
                        out int modPrefabs,
                        out int modScenes,
                        out List<string> errors);

                    totalInstances += renamed;
                    totalPrefabs += modPrefabs;
                    totalScenes += modScenes;
                    allErrors.AddRange(errors);
                }

                if (totalInstances > 0)
                {
                    Debug.Log(
                        $"[PrefabRenameSync] Автоматически обновлено инстансов: {totalInstances} " +
                        $"(сцен: {totalScenes}, префабов: {totalPrefabs}).");
                }

                if (allErrors.Count > 0)
                {
                    Debug.LogWarning("[PrefabRenameSync] Предупреждения:\n" + string.Join("\n", allErrors));
                }

                return;
            }

            // AskUser mode: collect all proposals and open window only if usages exist
            var combinedProposals = new List<PrefabRenameProposal>();
            for (int i = 0; i < batch.Length; i++)
            {
                combinedProposals.AddRange(PrefabRenameSyncService.FindUsages(
                    batch[i].NewPrefabPath,
                    batch[i].OldPrefabName,
                    scanAllScenes: true,
                    scanNestedPrefabs: true,
                    includeCustomNames: true,
                    normalizeCopyStyleToDot: NormalizeCopyStyleToDot));
            }

            if (combinedProposals.Count > 0)
            {
                PendingRename last = batch[batch.Length - 1];
                PrefabRenameSyncWindow.OpenWithPendingProposals(
                    last.NewPrefabPath,
                    last.OldPrefabName,
                    combinedProposals);
            }
        }
    }
}
