using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CoopGame.Editor.EnhancedInspector
{
    [InitializeOnLoad]
    public static class EnhancedHierarchyOverlay
    {
        private struct RowInfo
        {
            public GUIContent Icon;
            public bool IsFolder;
            public string DisplayName;
            public string ChildCountText;
            public Color Accent;
            public int MissingScriptCount;
        }

        private const string EnabledPrefKey = "EditorTools.EnhancedHierarchy.NativeOverlayEnabled";
        private const string HoverPreviewPrefKey = "EditorTools.EnhancedHierarchy.NativeHoverPreviewEnabled";
        private const double HoverPreviewDelaySeconds = 0.24;
        private const double HoverGraceSeconds = 0.20;

        private static readonly Color GuideLine = new Color(1f, 1f, 1f, 0.085f);
        private static readonly Color HoverTint = new Color(1f, 1f, 1f, 0.04f);
        private static readonly Color PhysicsAccent = new Color32(150, 118, 214, 255);
        private static readonly Color VfxAccent = new Color32(235, 130, 88, 255);
        private static readonly Color AudioAccent = new Color32(92, 196, 196, 255);
        private static readonly Color Transparent = Color.clear;

        private static readonly Dictionary<EntityId, RowInfo> RowInfos = new Dictionary<EntityId, RowInfo>(128);
        private static readonly List<Component> ComponentBuffer = new List<Component>(16);

        private static bool _enabledLoaded;
        private static bool _enabled = true;
        private static bool _hoverPreviewLoaded;
        private static bool _hoverPreviewEnabled = true;
        private static bool _iconsLoaded;

        private static EntityId _hoverCandidateEntityId;
        private static EntityId _hoverActiveEntityId;
        private static Rect _hoverCandidateScreenRect;
        private static double _hoverCandidateStartTime;
        private static double _hoverLeftAt;
        private static EditorWindow _hostHierarchyWindow;
        private static bool _hoverUpdateSubscribed;

        private static GUIContent _folderIcon;
        private static GUIContent _cameraIcon;
        private static GUIContent _lightIcon;
        private static GUIContent _uiIcon;
        private static GUIContent _vfxIcon;
        private static GUIContent _audioIcon;
        private static GUIContent _physicsIcon;
        private static GUIContent _meshIcon;
        private static GUIContent _scriptIcon;
        private static GUIContent _lockIcon;
        private static GUIContent _warnIcon;
        private static GUIContent _activateTooltip;
        private static GUIContent _deactivateTooltip;
        private static GUIContent _lockTooltip;
        private static GUIContent _unlockTooltip;
        private static GUIStyle _folderLabel;
        private static GUIStyle _folderLabelMuted;
        private static GUIStyle _toggleStyle;

        public static bool Enabled
        {
            get
            {
                if (!_enabledLoaded)
                {
                    _enabledLoaded = true;
                    _enabled = EditorPrefs.GetBool(EnabledPrefKey, true);
                }

                return _enabled;
            }
            set
            {
                _enabledLoaded = true;
                _enabled = value;
                EditorPrefs.SetBool(EnabledPrefKey, value);
                EditorApplication.RepaintHierarchyWindow();
            }
        }

        public static bool HoverPreviewEnabled
        {
            get
            {
                if (!_hoverPreviewLoaded)
                {
                    _hoverPreviewLoaded = true;
                    _hoverPreviewEnabled = EditorPrefs.GetBool(HoverPreviewPrefKey, true);
                }

                return _hoverPreviewEnabled;
            }
            set
            {
                _hoverPreviewLoaded = true;
                _hoverPreviewEnabled = value;
                EditorPrefs.SetBool(HoverPreviewPrefKey, value);
                if (!value)
                {
                    CancelNativeHoverPreview();
                }
            }
        }

        static EnhancedHierarchyOverlay()
        {
            EditorApplication.hierarchyWindowItemByEntityIdOnGUI -= OnHierarchyItemGui;
            EditorApplication.hierarchyWindowItemByEntityIdOnGUI += OnHierarchyItemGui;
            EditorApplication.hierarchyChanged -= OnHierarchyChanged;
            EditorApplication.hierarchyChanged += OnHierarchyChanged;
            AssemblyReloadEvents.beforeAssemblyReload -= OnBeforeAssemblyReload;
            AssemblyReloadEvents.beforeAssemblyReload += OnBeforeAssemblyReload;
        }

        [MenuItem("Tools/Enhanced Hierarchy/Hover Preview Enabled", false, 33)]
        private static void ToggleHoverPreview()
        {
            HoverPreviewEnabled = !HoverPreviewEnabled;
        }

        [MenuItem("Tools/Enhanced Hierarchy/Hover Preview Enabled", true)]
        private static bool ValidateToggleHoverPreview()
        {
            Menu.SetChecked("Tools/Enhanced Hierarchy/Hover Preview Enabled", HoverPreviewEnabled);
            return true;
        }

        private static void OnBeforeAssemblyReload()
        {
            SetHoverUpdateActive(false);
            NativeHierarchyHoverPopup.HideNow();
        }

        internal static bool IsFolder(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            return (name.StartsWith("[", StringComparison.Ordinal) && name.EndsWith("]", StringComparison.Ordinal))
                || name.StartsWith("---", StringComparison.Ordinal);
        }

        internal static string CleanFolderName(string name)
        {
            if (name.StartsWith("[", StringComparison.Ordinal) && name.EndsWith("]", StringComparison.Ordinal) && name.Length > 2)
            {
                return name.Substring(1, name.Length - 2).Trim();
            }

            if (name.StartsWith("---", StringComparison.Ordinal))
            {
                return name.Trim('-', ' ');
            }

            return name;
        }

        [MenuItem("Tools/Enhanced Hierarchy/Native Overlay Enabled", false, 30)]
        private static void ToggleNativeOverlay()
        {
            Enabled = !Enabled;
        }

        [MenuItem("Tools/Enhanced Hierarchy/Native Overlay Enabled", true)]
        private static bool ValidateToggleNativeOverlay()
        {
            Menu.SetChecked("Tools/Enhanced Hierarchy/Native Overlay Enabled", Enabled);
            return true;
        }

        [MenuItem("GameObject/Create Folder", false, 0)]
        private static void CreateFolder()
        {
            GameObject folder = new GameObject("[New Folder]");
            GameObject parent = Selection.activeGameObject;
            if (parent != null)
            {
                folder.transform.SetParent(parent.transform, false);
            }

            Undo.RegisterCreatedObjectUndo(folder, "Create Folder");
            Selection.activeGameObject = folder;
            EditorApplication.RepaintHierarchyWindow();
        }

        [MenuItem("GameObject/Create Folder From Selection", false, 1)]
        private static void CreateFolderFromSelection()
        {
            GameObject[] selected = Selection.gameObjects;
            if (selected == null || selected.Length == 0)
            {
                return;
            }

            List<Transform> roots = new List<Transform>(selected.Length);
            for (int index = 0; index < selected.Length; index++)
            {
                if (selected[index] == null)
                {
                    continue;
                }

                Transform parent = selected[index].transform.parent;
                if (parent != null && Selection.Contains(parent.gameObject))
                {
                    continue;
                }

                roots.Add(selected[index].transform);
            }

            if (roots.Count == 0)
            {
                return;
            }

            Transform commonParent = roots[0].parent;
            for (int index = 1; index < roots.Count; index++)
            {
                if (roots[index].parent != commonParent)
                {
                    commonParent = null;
                    break;
                }
            }

            GameObject folder = new GameObject("[New Folder]");
            if (commonParent != null)
            {
                folder.transform.SetParent(commonParent, false);
                folder.transform.SetSiblingIndex(roots[0].GetSiblingIndex());
            }

            Undo.RegisterCreatedObjectUndo(folder, "Create Folder From Selection");
            for (int index = 0; index < roots.Count; index++)
            {
                Undo.SetTransformParent(roots[index], folder.transform, "Move Into Folder");
            }

            Selection.activeGameObject = folder;
            EditorSceneManager.MarkSceneDirty(folder.scene);
            EditorApplication.RepaintHierarchyWindow();
        }

        [MenuItem("GameObject/Sort Children Alphabetically", false, 40)]
        private static void SortSelectedChildrenAlphabetically()
        {
            GameObject[] selected = Selection.gameObjects;
            if (selected == null || selected.Length == 0)
            {
                return;
            }

            for (int selectedIndex = 0; selectedIndex < selected.Length; selectedIndex++)
            {
                GameObject parent = selected[selectedIndex];
                if (parent == null || parent.transform.childCount < 2)
                {
                    continue;
                }

                Undo.RegisterFullObjectHierarchyUndo(parent, "Sort Children Alphabetically");
                Transform parentTransform = parent.transform;
                List<Transform> children = new List<Transform>(parentTransform.childCount);
                for (int childIndex = 0; childIndex < parentTransform.childCount; childIndex++)
                {
                    children.Add(parentTransform.GetChild(childIndex));
                }

                children.Sort((left, right) => string.Compare(left.name, right.name, StringComparison.OrdinalIgnoreCase));
                for (int childIndex = 0; childIndex < children.Count; childIndex++)
                {
                    children[childIndex].SetSiblingIndex(childIndex);
                }

                EditorSceneManager.MarkSceneDirty(parent.scene);
            }

            EditorApplication.RepaintHierarchyWindow();
        }

        [MenuItem("GameObject/Create Folder From Selection", true)]
        private static bool ValidateCreateFolderFromSelection()
        {
            return Selection.gameObjects != null && Selection.gameObjects.Length > 0;
        }

        [MenuItem("GameObject/Sort Children Alphabetically", true)]
        private static bool ValidateSortSelectedChildren()
        {
            GameObject[] selected = Selection.gameObjects;
            if (selected == null)
            {
                return false;
            }

            for (int index = 0; index < selected.Length; index++)
            {
                if (selected[index] != null && selected[index].transform.childCount > 1)
                {
                    return true;
                }
            }

            return false;
        }

        private static void OnHierarchyChanged()
        {
            if (RowInfos.Count > 0)
            {
                RowInfos.Clear();
            }
        }

        private static void EnsureResources()
        {
            if (_iconsLoaded && _folderLabel != null)
            {
                return;
            }

            EnhancedInspectorStyles.EnsureInit();
            _folderIcon = EnhancedInspectorStyles.GetIconSafe("Folder Icon");
            _cameraIcon = EnhancedInspectorStyles.GetIconSafe("Camera Icon");
            _lightIcon = EnhancedInspectorStyles.GetIconSafe("Light Icon");
            _uiIcon = EnhancedInspectorStyles.GetIconSafe("Canvas Icon", "RectTransform Icon");
            _vfxIcon = EnhancedInspectorStyles.GetIconSafe("ParticleSystem Icon");
            _audioIcon = EnhancedInspectorStyles.GetIconSafe("AudioSource Icon");
            _physicsIcon = EnhancedInspectorStyles.GetIconSafe("Rigidbody Icon", "Rigidbody2D Icon");
            _meshIcon = EnhancedInspectorStyles.GetIconSafe("MeshRenderer Icon", "GameObject Icon");
            _scriptIcon = EnhancedInspectorStyles.GetIconSafe("cs Script Icon");
            _lockIcon = EnhancedInspectorStyles.GetIconSafe("InspectorLock", "LockIcon-On");
            _warnIcon = EnhancedInspectorStyles.GetIconSafe("console.warnicon.sml", "console.warnicon");

            _activateTooltip = new GUIContent(string.Empty, "Activate GameObject");
            _deactivateTooltip = new GUIContent(string.Empty, "Deactivate GameObject");
            _lockTooltip = new GUIContent(string.Empty, "Lock Picking (Alt+Click for single)");
            _unlockTooltip = new GUIContent(string.Empty, "Unlock Picking (Alt+Click for single)");

            _folderLabel = new GUIStyle(EditorStyles.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };
            _folderLabel.normal.textColor = EnhancedInspectorStyles.TextPrimary;

            _folderLabelMuted = new GUIStyle(_folderLabel);
            _folderLabelMuted.normal.textColor = EnhancedInspectorStyles.TextMuted;

            _toggleStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0)
            };
            _toggleStyle.normal.textColor = EnhancedInspectorStyles.TextMuted;

            _iconsLoaded = true;
        }

        private static RowInfo GetRowInfo(EntityId entityId, GameObject gameObject)
        {
            if (RowInfos.TryGetValue(entityId, out RowInfo info))
            {
                return info;
            }

            bool folder = IsFolder(gameObject.name);
            ResolveIconAndAccent(gameObject, folder, out GUIContent icon, out Color accent);
            int childCount = gameObject.transform.childCount;

            info = new RowInfo
            {
                IsFolder = folder,
                DisplayName = folder ? CleanFolderName(gameObject.name) : gameObject.name,
                ChildCountText = childCount > 0 ? childCount.ToString() : string.Empty,
                Icon = icon,
                Accent = accent,
                MissingScriptCount = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(gameObject)
            };

            RowInfos[entityId] = info;
            return info;
        }

        private static void ResolveIconAndAccent(GameObject gameObject, bool isFolder, out GUIContent icon, out Color accent)
        {
            EnsureResources();
            if (isFolder)
            {
                icon = _folderIcon;
                accent = EnhancedInspectorStyles.Accent;
                return;
            }

            ComponentBuffer.Clear();
            gameObject.GetComponents(ComponentBuffer);
            bool hasRenderer = false;
            bool hasScript = false;

            for (int index = 0; index < ComponentBuffer.Count; index++)
            {
                Component component = ComponentBuffer[index];
                if (component == null)
                {
                    continue;
                }

                if (component is Camera)
                {
                    icon = _cameraIcon;
                    accent = EnhancedInspectorStyles.StatusOk;
                    return;
                }

                if (component is Light)
                {
                    icon = _lightIcon;
                    accent = EnhancedInspectorStyles.WarnDot;
                    return;
                }

                if (component is Canvas)
                {
                    icon = _uiIcon;
                    accent = EnhancedInspectorStyles.Info;
                    return;
                }

                if (component is ParticleSystem)
                {
                    icon = _vfxIcon;
                    accent = VfxAccent;
                    return;
                }

                if (component is AudioSource)
                {
                    icon = _audioIcon;
                    accent = AudioAccent;
                    return;
                }

                if (component is Rigidbody || component is Rigidbody2D)
                {
                    icon = _physicsIcon;
                    accent = PhysicsAccent;
                    return;
                }

                if (component is MeshRenderer || component is SkinnedMeshRenderer || component is SpriteRenderer)
                {
                    hasRenderer = true;
                }
                else if (component is MonoBehaviour)
                {
                    hasScript = true;
                }
            }

            if (hasScript)
            {
                icon = _scriptIcon;
                accent = EnhancedInspectorStyles.Accent;
                return;
            }

            if (hasRenderer)
            {
                icon = _meshIcon;
                accent = EnhancedInspectorStyles.TextSecondary;
                return;
            }

            icon = _scriptIcon;
            accent = EnhancedInspectorStyles.TextMuted;
        }

        private static void OnHierarchyItemGui(EntityId entityId, Rect selectionRect)
        {
            if (!Enabled)
            {
                return;
            }

            GameObject gameObject = EditorUtility.EntityIdToObject(entityId) as GameObject;
            if (gameObject == null)
            {
                return;
            }

            EnsureResources();

            Event currentEvent = Event.current;
            bool repaint = currentEvent.type == EventType.Repaint;
            bool isSelected = Selection.Contains(entityId);
            RowInfo info = GetRowInfo(entityId, gameObject);
            bool hovered = !isSelected && selectionRect.Contains(currentEvent.mousePosition);
            TrackNativeHoverPreview(entityId, selectionRect, info.IsFolder, currentEvent);
            Rect fullRow = new Rect(32f, selectionRect.y, selectionRect.xMax - 32f, selectionRect.height);

            if (info.IsFolder)
            {
                DrawFolderRow(gameObject, selectionRect, fullRow, info, isSelected, hovered, repaint);
                return;
            }

            if (repaint)
            {
                if (!isSelected && (Mathf.RoundToInt(selectionRect.y / selectionRect.height) & 1) == 1)
                {
                    EnhancedInspectorStyles.DrawRect(fullRow, EnhancedInspectorStyles.RowAlt);
                }

                if (hovered)
                {
                    EnhancedInspectorStyles.DrawRoundedBox(new Rect(fullRow.x, fullRow.y + 1f, fullRow.width, fullRow.height - 2f), HoverTint, Transparent, 4);
                }

                EnhancedInspectorStyles.DrawRoundedBox(new Rect(fullRow.x, selectionRect.y + (selectionRect.height - 12f) * 0.5f, 2f, 12f), info.Accent, Transparent, 1);
                DrawTreeGuides(gameObject.transform, selectionRect);

                if (info.Icon != null && info.Icon.image != null)
                {
                    Rect iconRect = new Rect(selectionRect.x + 2f, selectionRect.y + (selectionRect.height - 14f) * 0.5f, 14f, 14f);
                    Color previousColor = GUI.color;
                    GUI.color = gameObject.activeInHierarchy ? new Color(1f, 1f, 1f, 0.92f) : new Color(1f, 1f, 1f, 0.35f);
                    GUI.DrawTexture(iconRect, info.Icon.image, ScaleMode.ScaleToFit);
                    GUI.color = previousColor;
                }
            }

            if (info.MissingScriptCount > 0 && repaint && _warnIcon != null && _warnIcon.image != null)
            {
                Rect warnRect = new Rect(selectionRect.xMax - 50f, selectionRect.y + (selectionRect.height - 13f) * 0.5f, 13f, 13f);
                GUI.DrawTexture(warnRect, _warnIcon.image, ScaleMode.ScaleToFit);
            }

            DrawPickingLockToggle(gameObject, selectionRect, hovered, repaint);
            DrawActiveToggle(gameObject, selectionRect, repaint);
        }

        private static void DrawFolderRow(GameObject gameObject, Rect selectionRect, Rect fullRow, RowInfo info, bool isSelected, bool hovered, bool repaint)
        {
            if (repaint)
            {
                Color background = isSelected ? EnhancedInspectorStyles.FolderSelected : EnhancedInspectorStyles.FolderFill;
                Color border = isSelected ? EnhancedInspectorStyles.Accent : (hovered ? EnhancedInspectorStyles.BorderBright : EnhancedInspectorStyles.Border);
                Rect box = new Rect(fullRow.x, fullRow.y + 1f, fullRow.width, fullRow.height - 2f);
                EnhancedInspectorStyles.DrawRoundedBox(box, background, border, 3);
                if (hovered)
                {
                    EnhancedInspectorStyles.DrawRoundedBox(box, HoverTint, Transparent, 3);
                }

                EnhancedInspectorStyles.DrawAccentStripe(box, info.Accent, 2f);

                float iconX = selectionRect.x + 2f;
                if (info.Icon != null && info.Icon.image != null)
                {
                    Rect iconRect = new Rect(iconX, selectionRect.y + (selectionRect.height - 14f) * 0.5f, 14f, 14f);
                    Color previousColor = GUI.color;
                    GUI.color = gameObject.activeInHierarchy ? Color.white : new Color(1f, 1f, 1f, 0.4f);
                    GUI.DrawTexture(iconRect, info.Icon.image, ScaleMode.ScaleToFit);
                    GUI.color = previousColor;
                }

                Rect labelRect = new Rect(iconX + 18f, selectionRect.y, Mathf.Max(20f, selectionRect.width - 58f), selectionRect.height);
                GUI.Label(labelRect, info.DisplayName, gameObject.activeInHierarchy ? _folderLabel : _folderLabelMuted);

                if (!string.IsNullOrEmpty(info.ChildCountText))
                {
                    Rect countRect = new Rect(selectionRect.xMax - 58f, selectionRect.y + (selectionRect.height - 15f) * 0.5f, 22f, 15f);
                    EnhancedInspectorStyles.DrawPill(countRect, info.ChildCountText, gameObject.activeInHierarchy ? EnhancedInspectorStyles.Accent : EnhancedInspectorStyles.TextMuted);
                }
            }

            DrawPickingLockToggle(gameObject, selectionRect, hovered, repaint);
            DrawActiveToggle(gameObject, selectionRect, repaint);
        }

        private static void DrawPickingLockToggle(GameObject gameObject, Rect selectionRect, bool rowHovered, bool repaint)
        {
            Rect lockRect = new Rect(selectionRect.xMax - 34f, selectionRect.y, 16f, selectionRect.height);
            EventType eventType = Event.current.type;
            if (eventType != EventType.Repaint && eventType != EventType.MouseDown && eventType != EventType.MouseUp)
            {
                return;
            }

            bool locked = SceneVisibilityManager.instance.IsPickingDisabled(gameObject);

            if (repaint && (locked || rowHovered) && _lockIcon != null && _lockIcon.image != null)
            {
                Color previousColor = GUI.color;
                GUI.color = locked ? EnhancedInspectorStyles.Accent : new Color(1f, 1f, 1f, 0.35f);
                GUI.DrawTexture(new Rect(lockRect.x + 2f, lockRect.y + (lockRect.height - 12f) * 0.5f, 12f, 12f), _lockIcon.image, ScaleMode.ScaleToFit);
                GUI.color = previousColor;
            }

            if (GUI.Button(lockRect, locked ? _unlockTooltip : _lockTooltip, _toggleStyle))
            {
                bool includeChildren = !Event.current.alt;
                if (locked)
                {
                    SceneVisibilityManager.instance.EnablePicking(gameObject, includeChildren);
                }
                else
                {
                    SceneVisibilityManager.instance.DisablePicking(gameObject, includeChildren);
                }

                SceneView.RepaintAll();
                EditorApplication.RepaintHierarchyWindow();
            }
        }

        private static void DrawTreeGuides(Transform transform, Rect selectionRect)
        {
            Transform parent = transform.parent;
            if (parent == null)
            {
                return;
            }

            float x = selectionRect.x - 10f;
            float midY = selectionRect.y + selectionRect.height * 0.5f;
            EnhancedInspectorStyles.DrawRect(new Rect(x, midY - 0.5f, 8f, 1f), GuideLine);
            bool lastSibling = transform.GetSiblingIndex() == parent.childCount - 1;
            float height = selectionRect.height * (lastSibling ? 0.5f : 1f);
            EnhancedInspectorStyles.DrawRect(new Rect(x, selectionRect.y, 1f, height), GuideLine);
        }

        private static void DrawActiveToggle(GameObject gameObject, Rect selectionRect, bool repaint)
        {
            Rect toggleRect = new Rect(selectionRect.xMax - 18f, selectionRect.y, 16f, selectionRect.height);
            bool active = gameObject.activeSelf;

            if (repaint)
            {
                bool hovered = toggleRect.Contains(Event.current.mousePosition);
                if (hovered)
                {
                    Rect halo = new Rect(toggleRect.x + 2f, toggleRect.center.y - 6f, 12f, 12f);
                    EnhancedInspectorStyles.DrawRoundedBox(halo, new Color(1f, 1f, 1f, 0.09f), Transparent, 4);
                }

                Rect dotRect = new Rect(toggleRect.x + 5f, toggleRect.y + (toggleRect.height - 6f) * 0.5f, 6f, 6f);
                EnhancedInspectorStyles.DrawRoundedBox(dotRect, active ? EnhancedInspectorStyles.StatusOk : EnhancedInspectorStyles.Border, Transparent, 3);
            }

            if (GUI.Button(toggleRect, active ? _deactivateTooltip : _activateTooltip, _toggleStyle))
            {
                Undo.RecordObject(gameObject, active ? "Disable GameObject" : "Enable GameObject");
                gameObject.SetActive(!active);
                EditorApplication.RepaintHierarchyWindow();
            }
        }

        private static void TrackNativeHoverPreview(EntityId entityId, Rect selectionRect, bool isFolder, Event currentEvent)
        {
            if (!HoverPreviewEnabled)
            {
                return;
            }

            EventType eventType = currentEvent.type;
            if (eventType != EventType.MouseMove && eventType != EventType.Repaint)
            {
                return;
            }

            if (GUIUtility.hotControl != 0 || (DragAndDrop.objectReferences != null && DragAndDrop.objectReferences.Length > 0))
            {
                CancelNativeHoverPreview();
                return;
            }

            // Do not trigger hover preview when pointing at the right-side Lock/Active buttons
            Rect hoverZone = new Rect(selectionRect.x, selectionRect.y, Mathf.Max(20f, selectionRect.width - 38f), selectionRect.height);
            bool containsMouse = !isFolder && hoverZone.Contains(currentEvent.mousePosition);
            double now = EditorApplication.timeSinceStartup;

            if (!containsMouse)
            {
                if (eventType == EventType.MouseMove && entityId == _hoverCandidateEntityId)
                {
                    if (_hoverLeftAt <= 0.0)
                    {
                        _hoverLeftAt = now;
                    }
                }

                return;
            }

            EditorWindow overWindow = EditorWindow.mouseOverWindow;
            if (overWindow != null && !NativeHierarchyHoverPopup.IsPopupWindow(overWindow))
            {
                _hostHierarchyWindow = overWindow;
            }

            _hoverLeftAt = 0.0;
            Rect screenRect = GUIUtility.GUIToScreenRect(selectionRect);

            if (entityId != _hoverCandidateEntityId)
            {
                _hoverCandidateEntityId = entityId;
                _hoverCandidateScreenRect = screenRect;
                _hoverCandidateStartTime = now;
            }
            else
            {
                _hoverCandidateScreenRect = screenRect;
            }

            SetHoverUpdateActive(true);
        }

        private static void OnHoverUpdate()
        {
            if (!Enabled || !HoverPreviewEnabled)
            {
                CancelNativeHoverPreview();
                SetHoverUpdateActive(false);
                return;
            }

            double now = EditorApplication.timeSinceStartup;
            EditorWindow overWindow = EditorWindow.mouseOverWindow;
            bool insideHost = _hostHierarchyWindow != null && overWindow == _hostHierarchyWindow;

            if (!insideHost)
            {
                CancelNativeHoverPreview();
                SetHoverUpdateActive(false);
                return;
            }

            if (_hoverLeftAt > 0.0)
            {
                if ((now - _hoverLeftAt) >= HoverGraceSeconds)
                {
                    CancelNativeHoverPreview();
                    SetHoverUpdateActive(false);
                }

                return;
            }

            if (_hoverCandidateEntityId != default && _hoverCandidateEntityId != _hoverActiveEntityId)
            {
                double delay = NativeHierarchyHoverPopup.IsVisible ? 0.08 : HoverPreviewDelaySeconds;
                if ((now - _hoverCandidateStartTime) >= delay)
                {
                    GameObject targetObject = EditorUtility.EntityIdToObject(_hoverCandidateEntityId) as GameObject;
                    if (targetObject != null)
                    {
                        _hoverActiveEntityId = _hoverCandidateEntityId;
                        RowInfo meta = GetRowInfo(_hoverCandidateEntityId, targetObject);
                        NativeHierarchyHoverPopup.ShowForGameObject(targetObject, meta.Icon != null ? meta.Icon.image : null, _hoverCandidateScreenRect);
                    }
                    else
                    {
                        CancelNativeHoverPreview();
                    }
                }
            }
        }

        private static void CancelNativeHoverPreview()
        {
            _hoverCandidateEntityId = default;
            _hoverActiveEntityId = default;
            _hoverLeftAt = 0.0;
            NativeHierarchyHoverPopup.HideNow();
        }

        private static void SetHoverUpdateActive(bool active)
        {
            if (_hoverUpdateSubscribed == active)
            {
                return;
            }

            _hoverUpdateSubscribed = active;
            if (active)
            {
                EditorApplication.update += OnHoverUpdate;
            }
            else
            {
                EditorApplication.update -= OnHoverUpdate;
            }
        }
    }

    internal sealed class NativeHierarchyHoverPopup : EditorWindow
    {
        private static NativeHierarchyHoverPopup _instance;
        private HierarchyHoverPreview _preview;
        private bool _tickSubscribed;
        private double _lastTickTime;

        public static bool IsVisible
        {
            get
            {
                return _instance != null;
            }
        }

        public static bool IsPopupWindow(EditorWindow window)
        {
            return _instance != null && window == _instance;
        }

        private void OnDisable()
        {
            SetTickActive(false);
            if (_preview != null)
            {
                _preview.Dispose();
                _preview = null;
            }
        }

        private void OnDestroy()
        {
            SetTickActive(false);
            if (_preview != null)
            {
                _preview.Dispose();
                _preview = null;
            }

            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void OnGUI()
        {
            if (_preview == null || _preview.Target == null)
            {
                return;
            }

            _preview.DrawInsideRect(new Rect(0f, 0f, position.width, position.height));
        }

        public static void ShowForGameObject(GameObject targetObject, Texture icon, Rect anchorScreenRect)
        {
            if (targetObject == null)
            {
                return;
            }

            if (_instance == null)
            {
                _instance = CreateInstance<NativeHierarchyHoverPopup>();
                _instance.hideFlags = HideFlags.DontSave;
                _instance.ShowPopup();
            }

            if (_instance._preview == null)
            {
                _instance._preview = new HierarchyHoverPreview();
            }

            _instance._preview.Prepare(targetObject, icon);
            _instance.SetTickActive(_instance._preview.Is3DMeshPreview);
            Vector2 cardSize = _instance._preview.GetDesiredCardSize(216f);

            float x = anchorScreenRect.xMax + 8f;
            float y = anchorScreenRect.y - 8f;

            Rect mainWindowRect = EditorGUIUtility.GetMainWindowPosition();
            if (x + cardSize.x > mainWindowRect.xMax - 12f)
            {
                x = anchorScreenRect.xMin - cardSize.x - 8f;
            }

            if (x < mainWindowRect.xMin + 8f)
            {
                x = mainWindowRect.xMin + 8f;
            }

            if (y + cardSize.y > mainWindowRect.yMax - 12f)
            {
                y = mainWindowRect.yMax - cardSize.y - 12f;
            }

            if (y < mainWindowRect.yMin + 8f)
            {
                y = mainWindowRect.yMin + 8f;
            }

            _instance.position = new Rect(x, y, cardSize.x, cardSize.y);
            _instance.Repaint();
        }

        public static void HideNow()
        {
            if (_instance == null)
            {
                return;
            }

            NativeHierarchyHoverPopup popup = _instance;
            _instance = null;
            popup.SetTickActive(false);
            popup.Close();
        }

        private void OnRotationTick()
        {
            if (_preview == null || !_preview.Is3DMeshPreview)
            {
                SetTickActive(false);
                return;
            }

            double now = EditorApplication.timeSinceStartup;
            float deltaTime = Mathf.Clamp((float)(now - _lastTickTime), 0f, 0.1f);
            _lastTickTime = now;
            _preview.AdvanceRotation(deltaTime);
            Repaint();
        }

        private void SetTickActive(bool active)
        {
            if (_tickSubscribed == active)
            {
                return;
            }

            _tickSubscribed = active;
            if (active)
            {
                _lastTickTime = EditorApplication.timeSinceStartup;
                EditorApplication.update += OnRotationTick;
            }
            else
            {
                EditorApplication.update -= OnRotationTick;
            }
        }
    }
}
