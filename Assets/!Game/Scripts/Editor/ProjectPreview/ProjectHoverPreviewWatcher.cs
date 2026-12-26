using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CoopGame.Editor.ProjectPreview
{
    [InitializeOnLoad]
    internal static class ProjectHoverPreviewWatcher
    {
        private const double HoverGraceSeconds = 0.34;
        private const double QuickSwitchDelaySeconds = 0.09;

        private static string _candidateGuid = string.Empty;
        private static Rect _candidateScreenRect;
        private static double _candidateStartTime;
        private static double _leftCandidateAt;
        private static double _outsideWindowAt;
        private static string _activeGuid = string.Empty;
        private static EditorWindow _hostProjectWindow;
        private static bool _updateSubscribed;

        static ProjectHoverPreviewWatcher()
        {
            EditorApplication.projectWindowItemOnGUI -= OnProjectWindowItemGui;
            EditorApplication.projectWindowItemOnGUI += OnProjectWindowItemGui;
            AssemblyReloadEvents.beforeAssemblyReload -= OnBeforeAssemblyReload;
            AssemblyReloadEvents.beforeAssemblyReload += OnBeforeAssemblyReload;
        }

        private static void OnBeforeAssemblyReload()
        {
            SetUpdateActive(false);
            ProjectHoverPreviewPopup.HideNow();
        }

        private static void OnProjectWindowItemGui(string guid, Rect selectionRect)
        {
            if (!ProjectHoverPreviewSettings.Enabled)
            {
                return;
            }

            if (string.IsNullOrEmpty(guid))
            {
                return;
            }

            Event currentEvent = Event.current;
            if (currentEvent == null)
            {
                return;
            }

            EventType eventType = currentEvent.type;
            if (eventType != EventType.MouseMove && eventType != EventType.Repaint)
            {
                return;
            }

            if (DragAndDrop.objectReferences != null && DragAndDrop.objectReferences.Length > 0)
            {
                CancelHover();
                return;
            }

            if (GUIUtility.hotControl != 0)
            {
                return;
            }

            bool containsMouse = selectionRect.Contains(currentEvent.mousePosition);
            double now = EditorApplication.timeSinceStartup;

            if (!containsMouse)
            {
                if (eventType == EventType.MouseMove && string.Equals(_candidateGuid, guid, StringComparison.Ordinal))
                {
                    if (_leftCandidateAt <= 0.0)
                    {
                        _leftCandidateAt = now;
                    }
                }

                return;
            }

            if (ProjectHoverPreviewPopup.IsVisible && ProjectHoverPreviewPopup.IsPinned)
            {
                return;
            }

            EditorWindow overWindow = EditorWindow.mouseOverWindow;
            if (overWindow != null && !ProjectHoverPreviewPopup.IsPopupWindow(overWindow))
            {
                _hostProjectWindow = overWindow;
            }

            _leftCandidateAt = 0.0;
            _outsideWindowAt = 0.0;

            Rect screenRect = GUIUtility.GUIToScreenRect(selectionRect);
            if (!string.Equals(_candidateGuid, guid, StringComparison.Ordinal))
            {
                _candidateGuid = guid;
                _candidateScreenRect = screenRect;
                _candidateStartTime = now;
            }
            else
            {
                _candidateScreenRect = screenRect;
            }

            SetUpdateActive(true);
        }

        private static void OnEditorUpdate()
        {
            if (!ProjectHoverPreviewSettings.Enabled)
            {
                CancelHover();
                SetUpdateActive(false);
                return;
            }

            if (ProjectHoverPreviewPopup.IsVisible && ProjectHoverPreviewPopup.IsPinned)
            {
                return;
            }

            double now = EditorApplication.timeSinceStartup;

            if (ProjectHoverPreviewPopup.IsPointerInsideOrBridging())
            {
                _leftCandidateAt = 0.0;
                _outsideWindowAt = 0.0;
                return;
            }

            EditorWindow overWindow = EditorWindow.mouseOverWindow;
            bool insideHostProject = _hostProjectWindow != null && overWindow == _hostProjectWindow;

            if (insideHostProject)
            {
                _outsideWindowAt = 0.0;

                if (_leftCandidateAt > 0.0)
                {
                    if ((now - _leftCandidateAt) >= HoverGraceSeconds)
                    {
                        CancelHover();
                        SetUpdateActive(false);
                    }

                    return;
                }

                if (!string.IsNullOrEmpty(_candidateGuid) && !string.Equals(_activeGuid, _candidateGuid, StringComparison.Ordinal))
                {
                    double requiredDelay = ProjectHoverPreviewPopup.IsVisible
                        ? Math.Min(ProjectHoverPreviewSettings.HoverDelaySeconds, QuickSwitchDelaySeconds)
                        : ProjectHoverPreviewSettings.HoverDelaySeconds;

                    if ((now - _candidateStartTime) >= requiredDelay)
                    {
                        string assetPath = AssetDatabase.GUIDToAssetPath(_candidateGuid);
                        if (IsSupportedAssetPath(assetPath))
                        {
                            _activeGuid = _candidateGuid;
                            ProjectHoverPreviewPopup.ShowForAsset(_candidateGuid, assetPath, _candidateScreenRect);
                        }
                        else
                        {
                            _activeGuid = _candidateGuid;
                            ProjectHoverPreviewPopup.HideNow();
                        }
                    }
                }

                return;
            }

            // Mouse left the Project window; give a short grace bridge to reach the popup
            if (_outsideWindowAt <= 0.0)
            {
                _outsideWindowAt = now;
            }

            if ((now - _outsideWindowAt) >= HoverGraceSeconds)
            {
                CancelHover();
                SetUpdateActive(false);
            }
        }

        private static void CancelHover()
        {
            _candidateGuid = string.Empty;
            _activeGuid = string.Empty;
            _leftCandidateAt = 0.0;
            _outsideWindowAt = 0.0;
            if (!ProjectHoverPreviewPopup.IsPinned)
            {
                ProjectHoverPreviewPopup.HideNow();
            }
        }

        private static void SetUpdateActive(bool active)
        {
            if (_updateSubscribed == active)
            {
                return;
            }

            _updateSubscribed = active;
            if (active)
            {
                EditorApplication.update += OnEditorUpdate;
            }
            else
            {
                EditorApplication.update -= OnEditorUpdate;
            }
        }

        internal static bool IsSupportedAssetPath(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath) || AssetDatabase.IsValidFolder(assetPath))
            {
                return false;
            }

            string extension = Path.GetExtension(assetPath);
            if (string.IsNullOrEmpty(extension))
            {
                return false;
            }

            if (string.Equals(extension, ".prefab", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".mat", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".fbx", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".obj", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".glb", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".gltf", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".blend", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".dae", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".3ds", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".png", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".jpg", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".jpeg", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".tga", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".psd", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".bmp", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".tif", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".tiff", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".exr", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".hdr", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".wav", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".mp3", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".ogg", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".aiff", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".aif", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (string.Equals(extension, ".asset", StringComparison.OrdinalIgnoreCase))
            {
                Type mainType = AssetDatabase.GetMainAssetTypeAtPath(assetPath);
                if (mainType == typeof(Mesh) || mainType == typeof(Material))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
