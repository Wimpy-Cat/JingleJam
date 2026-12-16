using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CoopGame.Editor.GitHistory
{
    [InitializeOnLoad]
    public static class GitInspectorHeaderOverlay
    {
        private const string ShowPrefKey = "CoopGame.GitOverlay.ShowInInspector";
        private const string MenuPath = "Tools/CoopGame/Git History/Show in Inspector";

        static GitInspectorHeaderOverlay()
        {
            UnityEditor.Editor.finishedDefaultHeaderGUI += OnFinishedDefaultHeaderGUI;
        }

        public static bool Enabled
        {
            get => EditorPrefs.GetBool(ShowPrefKey, true);
            set => EditorPrefs.SetBool(ShowPrefKey, value);
        }

        [MenuItem(MenuPath, false, 51)]
        private static void ToggleEnabled()
        {
            Enabled = !Enabled;
        }

        [MenuItem(MenuPath, true)]
        private static bool ValidateToggleEnabled()
        {
            Menu.SetChecked(MenuPath, Enabled);
            return true;
        }

        private static void OnFinishedDefaultHeaderGUI(UnityEditor.Editor editor)
        {
            if (!Enabled || editor == null || editor.targets == null || editor.targets.Length != 1)
            {
                return;
            }

            UnityEngine.Object target = editor.target;
            if (target == null || target is Component)
            {
                return;
            }

            string assetPath = AssetDatabase.GetAssetPath(target);
            if (string.IsNullOrEmpty(assetPath) ||
                !assetPath.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) ||
                AssetDatabase.IsValidFolder(assetPath))
            {
                return;
            }

            if (!GitFileHistoryService.HasGitRepo)
            {
                return;
            }

            GitFileHistoryService.RequestFollowLookupAsync(assetPath);

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();

            if (GitFileHistoryService.TryGetHistory(assetPath, out GitFileHistoryEntry entry))
            {
                string statusText = entry.LocalStatus switch
                {
                    GitLocalStatus.Modified => "  [изменён локально]",
                    GitLocalStatus.Untracked => "  [не в Git]",
                    _ => string.Empty
                };

                EditorGUILayout.BeginVertical();
                EditorGUILayout.LabelField(
                    $"Git • Создал: {entry.CreatedDisplay}{statusText}",
                    EditorStyles.miniLabel);

                if (entry.HasCommitHistory)
                {
                    string commitInfo = string.IsNullOrEmpty(entry.LastCommitSubject)
                        ? entry.ModifiedDisplay
                        : $"{entry.ModifiedDisplay}  ({entry.LastCommitSubject})";
                    EditorGUILayout.LabelField($"Изменил: {commitInfo}", EditorStyles.miniLabel);
                }
                else if (File.Exists(assetPath))
                {
                    DateTime localCreated = File.GetCreationTime(assetPath);
                    DateTime localWrite = File.GetLastWriteTime(assetPath);
                    EditorGUILayout.LabelField(
                        $"Локально • Создан: {localCreated:dd.MM.yyyy HH:mm:ss} | Изменён: {localWrite:dd.MM.yyyy HH:mm:ss}",
                        EditorStyles.miniLabel);
                }

                EditorGUILayout.EndVertical();
            }
            else
            {
                string loadingText = GitFileHistoryService.IsRefreshing
                    ? "Git: загрузка истории..."
                    : "Git: файл ещё не в истории коммитов";
                EditorGUILayout.LabelField(loadingText, EditorStyles.miniLabel);
            }

            if (GUILayout.Button("↻", EditorStyles.miniButton, GUILayout.Width(24f), GUILayout.Height(18f)))
            {
                GitFileHistoryService.RefreshAsync();
            }

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
        }
    }
}
