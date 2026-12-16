using System;
using UnityEditor;
using UnityEngine;

namespace CoopGame.Editor.GitHistory
{
    [InitializeOnLoad]
    public static class GitProjectHoverTooltip
    {
        private const string ShowPrefKey = "CoopGame.GitOverlay.ShowOnHover";
        private const string MenuPath = "Tools/CoopGame/Git History/Show on Project Hover";

        static GitProjectHoverTooltip()
        {
            EditorApplication.projectWindowItemOnGUI += OnProjectWindowItemGUI;
        }

        public static bool Enabled
        {
            get => EditorPrefs.GetBool(ShowPrefKey, true);
            set => EditorPrefs.SetBool(ShowPrefKey, value);
        }

        [MenuItem(MenuPath, false, 52)]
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

        private static void OnProjectWindowItemGUI(string guid, Rect selectionRect)
        {
            if (!Enabled || !GitFileHistoryService.HasGitRepo)
            {
                return;
            }

            Event evt = Event.current;
            if (evt == null ||
                evt.type != EventType.Repaint ||
                !selectionRect.Contains(evt.mousePosition))
            {
                return;
            }

            string assetPath = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(assetPath) ||
                !assetPath.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) ||
                AssetDatabase.IsValidFolder(assetPath))
            {
                return;
            }

            if (GitFileHistoryService.TryGetHistory(assetPath, out GitFileHistoryEntry entry))
            {
                GUI.Label(selectionRect, entry.HoverTooltipContent);
            }
        }
    }
}
