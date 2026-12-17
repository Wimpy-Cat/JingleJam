using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CoopGame.Editor.AssetOrganizer
{
    public enum FolderWatcherMode
    {
        Off = 0,
        AskUser = 1,
        AutoMove = 2
    }

    public sealed class AssetFolderWatcher : AssetPostprocessor
    {
        private const string ModePrefKey = "CoopGame.AssetOrganizer.WatcherMode";
        private const string IncludeTestPrefKey = "CoopGame.AssetOrganizer.IncludeTest";

        private static readonly List<string> PendingMovedTo = new List<string>();
        private static readonly List<string> PendingMovedFrom = new List<string>();
        private static bool _delayScheduled;
        private static bool _isApplyingProgrammaticMoves;

        public static FolderWatcherMode Mode
        {
            get => (FolderWatcherMode)EditorPrefs.GetInt(ModePrefKey, (int)FolderWatcherMode.AskUser);
            set => EditorPrefs.SetInt(ModePrefKey, (int)value);
        }

        public static bool IncludeTestFolder
        {
            get => EditorPrefs.GetBool(IncludeTestPrefKey, false);
            set => EditorPrefs.SetBool(IncludeTestPrefKey, value);
        }

        public static void ExecuteWithWatcherSuppressed(Action action)
        {
            _isApplyingProgrammaticMoves = true;
            try
            {
                action?.Invoke();
            }
            finally
            {
                _isApplyingProgrammaticMoves = false;
            }
        }

        private static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths)
        {
            if (_isApplyingProgrammaticMoves || Mode == FolderWatcherMode.Off)
            {
                return;
            }

            if (movedAssets == null || movedAssets.Length == 0)
            {
                return;
            }

            AssetOrganizerExclusionStore exclusions = AssetOrganizerExclusionStore.Shared;
            bool addedAny = false;
            for (int i = 0; i < movedAssets.Length; i++)
            {
                string path = movedAssets[i];
                if (string.IsNullOrEmpty(path) ||
                    !path.StartsWith(FolderStandardConfig.ProjectGameRoot + "/", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (AssetDatabase.IsValidFolder(path) || exclusions.IsExcluded(path))
                {
                    continue;
                }

                PendingMovedTo.Add(path);
                PendingMovedFrom.Add(movedFromAssetPaths != null && i < movedFromAssetPaths.Length
                    ? movedFromAssetPaths[i]
                    : string.Empty);
                addedAny = true;
            }

            if (addedAny && !_delayScheduled)
            {
                _delayScheduled = true;
                EditorApplication.delayCall += ProcessPendingMoves;
            }
        }

        private static void ProcessPendingMoves()
        {
            _delayScheduled = false;
            if (PendingMovedTo.Count == 0 || Mode == FolderWatcherMode.Off)
            {
                PendingMovedTo.Clear();
                PendingMovedFrom.Clear();
                return;
            }

            string[] movedTo = PendingMovedTo.ToArray();
            string[] movedFrom = PendingMovedFrom.ToArray();
            PendingMovedTo.Clear();
            PendingMovedFrom.Clear();

            List<FolderMoveProposal> proposals = RelatedAssetFinder.FindProposalsForMovedBatch(
                movedTo,
                movedFrom,
                IncludeTestFolder,
                AssetOrganizerExclusionStore.Shared);

            if (proposals.Count == 0)
            {
                return;
            }

            if (Mode == FolderWatcherMode.AutoMove)
            {
                ExecuteWithWatcherSuppressed(() =>
                {
                    RelatedAssetFinder.ApplyMoves(
                        proposals,
                        out int movedCount,
                        out int failedCount,
                        out List<string> errors);

                    if (movedCount > 0)
                    {
                        Debug.Log($"[AssetOrganizer] Автоматически синхронизировано связанных файлов: {movedCount}.");
                    }

                    if (failedCount > 0)
                    {
                        Debug.LogWarning($"[AssetOrganizer] Ошибок при авто-переносе ({failedCount}):\n" +
                                         string.Join("\n", errors));
                    }
                });
            }
            else if (Mode == FolderWatcherMode.AskUser)
            {
                AssetOrganizerWindow.OpenWithPendingProposals(proposals);
            }
        }
    }
}
