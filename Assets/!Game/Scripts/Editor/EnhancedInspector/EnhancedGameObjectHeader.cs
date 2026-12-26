using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace CoopGame.Editor.EnhancedInspector
{
    [InitializeOnLoad]
    internal static class EnhancedGameObjectHeader
    {
        private sealed class ComponentMatch
        {
            public Component Component;
            public string ComponentName;
            public Texture Icon;
            public bool NameMatched;
            public readonly List<string> MatchedPropertyPaths = new List<string>(6);
        }

        private const string EnabledPrefKey = "EditorTools.EnhancedInspector.GameObjectHeaderEnabled";

        private static bool _enabledLoaded;
        private static bool _enabled = true;
        private static readonly List<Component> ComponentBuffer = new List<Component>(16);
        private static readonly Dictionary<EntityId, string> SearchByTarget = new Dictionary<EntityId, string>(16);
        private static readonly List<ComponentMatch> CachedMatches = new List<ComponentMatch>(8);
        private static EntityId _lastMatchedTarget;
        private static string _lastMatchedQuery = string.Empty;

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
                ActiveEditorTracker.sharedTracker.ForceRebuild();
            }
        }

        static EnhancedGameObjectHeader()
        {
            UnityEditor.Editor.finishedDefaultHeaderGUI -= OnFinishedDefaultHeaderGUI;
            UnityEditor.Editor.finishedDefaultHeaderGUI += OnFinishedDefaultHeaderGUI;
        }

        public static string GetActiveQuery(GameObject gameObject)
        {
            if (!Enabled || gameObject == null)
            {
                return string.Empty;
            }

            return SearchByTarget.TryGetValue(gameObject.GetEntityId(), out string query) ? query : string.Empty;
        }

        [MenuItem("Tools/Enhanced Inspector/GameObject Header Enabled", false, 36)]
        private static void ToggleEnabled()
        {
            Enabled = !Enabled;
        }

        [MenuItem("Tools/Enhanced Inspector/GameObject Header Enabled", true)]
        private static bool ValidateToggleEnabled()
        {
            Menu.SetChecked("Tools/Enhanced Inspector/GameObject Header Enabled", Enabled);
            return true;
        }

        private static void OnFinishedDefaultHeaderGUI(UnityEditor.Editor editor)
        {
            if (!Enabled || editor == null || editor.targets == null || editor.targets.Length != 1)
            {
                return;
            }

            GameObject gameObject = editor.target as GameObject;
            if (gameObject == null)
            {
                return;
            }

            EnhancedInspectorStyles.EnsureInit();

            EntityId entityId = gameObject.GetEntityId();
            if (!SearchByTarget.TryGetValue(entityId, out string search))
            {
                search = string.Empty;
            }

            ComponentBuffer.Clear();
            gameObject.GetComponents(ComponentBuffer);
            int missingScripts = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(gameObject);

            EditorGUILayout.Space(2f);
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);

            EditorGUI.BeginChangeCheck();
            string nextSearch = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField, GUILayout.ExpandWidth(true));
            if (!string.IsNullOrEmpty(nextSearch))
            {
                if (GUILayout.Button("×", EditorStyles.toolbarButton, GUILayout.Width(18f)))
                {
                    nextSearch = string.Empty;
                    GUI.FocusControl(null);
                }
            }

            if (EditorGUI.EndChangeCheck() || !string.Equals(nextSearch, search, StringComparison.Ordinal))
            {
                if (SearchByTarget.Count > 64)
                {
                    SearchByTarget.Clear();
                }

                SearchByTarget[entityId] = nextSearch;
                UpdateMatchesAndTracker(gameObject, nextSearch);
                editor.Repaint();
            }

            if (GUILayout.Button("Expand", EditorStyles.toolbarButton, GUILayout.Width(50f)))
            {
                SetAllComponentsExpanded(gameObject, true);
            }

            if (GUILayout.Button("Fold", EditorStyles.toolbarButton, GUILayout.Width(38f)))
            {
                SetAllComponentsExpanded(gameObject, false);
            }

            if (missingScripts > 0)
            {
                Color prevColor = GUI.backgroundColor;
                GUI.backgroundColor = new Color(0.95f, 0.65f, 0.25f, 1f);
                if (GUILayout.Button($"Fix {missingScripts}", EditorStyles.toolbarButton, GUILayout.Width(44f)))
                {
                    Undo.RegisterFullObjectHierarchyUndo(gameObject, "Remove Missing Scripts");
                    GameObjectUtility.RemoveMonoBehavioursWithMissingScript(gameObject);
                }

                GUI.backgroundColor = prevColor;
            }

            if (GUILayout.Button("?", EditorStyles.toolbarButton, GUILayout.Width(22f)))
            {
                EnhancedInspectorHelpWindow.Open(1);
            }

            EditorGUILayout.EndHorizontal();

            if (!string.IsNullOrEmpty(nextSearch))
            {
                EnsureMatchesUpToDate(entityId, gameObject, nextSearch);
                DrawHighlightedSearchResults(gameObject, nextSearch);
            }
        }

        private static void EnsureMatchesUpToDate(EntityId entityId, GameObject gameObject, string query)
        {
            if (_lastMatchedTarget == entityId && string.Equals(_lastMatchedQuery, query, StringComparison.Ordinal))
            {
                return;
            }

            _lastMatchedTarget = entityId;
            _lastMatchedQuery = query;
            CachedMatches.Clear();

            for (int index = 0; index < ComponentBuffer.Count; index++)
            {
                Component component = ComponentBuffer[index];
                if (component == null)
                {
                    continue;
                }

                string typeName = component.GetType().Name;
                bool nameMatched = typeName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
                ComponentMatch match = null;

                if (nameMatched)
                {
                    match = CreateMatch(component, typeName, true);
                }

                CollectMatchingPropertyPaths(component, query, ref match, typeName);
                if (match != null)
                {
                    CachedMatches.Add(match);
                }
            }
        }

        private static ComponentMatch CreateMatch(Component component, string typeName, bool nameMatched)
        {
            GUIContent content = EditorGUIUtility.ObjectContent(component, component.GetType());
            return new ComponentMatch
            {
                Component = component,
                ComponentName = typeName,
                Icon = content != null ? content.image : null,
                NameMatched = nameMatched
            };
        }

        private static void CollectMatchingPropertyPaths(Component component, string query, ref ComponentMatch match, string typeName)
        {
            using (SerializedObject serializedObject = new SerializedObject(component))
            {
                SerializedProperty iterator = serializedObject.GetIterator();
                bool enterChildren = true;
                int inspectedCount = 0;
                while (iterator.NextVisible(enterChildren) && inspectedCount < 180)
                {
                    enterChildren = true;
                    inspectedCount++;
                    if (iterator.name == "m_Script")
                    {
                        continue;
                    }

                    bool labelHit = iterator.displayName != null && iterator.displayName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
                    bool nameHit = iterator.name != null && iterator.name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (labelHit || nameHit)
                    {
                        if (match == null)
                        {
                            match = CreateMatch(component, typeName, false);
                        }

                        if (match.MatchedPropertyPaths.Count < 6)
                        {
                            match.MatchedPropertyPaths.Add(iterator.propertyPath);
                        }
                    }
                }
            }
        }

        private static void UpdateMatchesAndTracker(GameObject gameObject, string query)
        {
            EntityId entityId = gameObject.GetEntityId();
            EnsureMatchesUpToDate(entityId, gameObject, query);

            bool hasQuery = !string.IsNullOrEmpty(query);
            ActiveEditorTracker tracker = ActiveEditorTracker.sharedTracker;
            UnityEditor.Editor[] editors = tracker.activeEditors;

            for (int index = 0; index < editors.Length; index++)
            {
                UnityEditor.Editor activeEditor = editors[index];
                if (activeEditor == null || !(activeEditor.target is Component component) || component.gameObject != gameObject)
                {
                    continue;
                }

                bool shouldExpand = !hasQuery || IsComponentMatched(component);
                InternalEditorUtility.SetIsInspectorExpanded(component, shouldExpand);
                tracker.SetVisible(index, shouldExpand ? 1 : 0);
            }

            tracker.ForceRebuild();
        }

        private static bool IsComponentMatched(Component component)
        {
            for (int index = 0; index < CachedMatches.Count; index++)
            {
                if (CachedMatches[index].Component == component)
                {
                    return true;
                }
            }

            return false;
        }

        private static void DrawHighlightedSearchResults(GameObject gameObject, string query)
        {
            EditorGUILayout.Space(2f);
            Rect boxRect = EditorGUILayout.BeginVertical(EnhancedInspectorStyles.PanelStyle, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint)
            {
                EnhancedInspectorStyles.DrawAccentStripe(boxRect, EnhancedInspectorStyles.Accent, 2f);
            }

            if (CachedMatches.Count == 0)
            {
                GUILayout.Label($"Нет совпадений для \"{query}\"", EnhancedInspectorStyles.Meta);
                EditorGUILayout.EndVertical();
                return;
            }

            GUILayout.Label($"Совпадения ({CachedMatches.Count}) — нажмите на компонент для перехода:", EnhancedInspectorStyles.BoldSmall);
            GUILayout.Space(2f);

            int maxShownComponents = Mathf.Min(CachedMatches.Count, 5);
            for (int index = 0; index < maxShownComponents; index++)
            {
                ComponentMatch match = CachedMatches[index];
                if (match.Component == null)
                {
                    continue;
                }

                Rect headerRect = GUILayoutUtility.GetRect(0f, 20f, GUILayout.ExpandWidth(true));
                bool hovered = headerRect.Contains(Event.current.mousePosition);
                if (Event.current.type == EventType.Repaint)
                {
                    Color fill = hovered ? new Color(0.28f, 0.58f, 0.92f, 0.34f) : new Color(0.24f, 0.52f, 0.85f, 0.22f);
                    Color border = new Color(0.35f, 0.68f, 1f, hovered ? 0.95f : 0.6f);
                    EnhancedInspectorStyles.DrawRoundedBox(headerRect, fill, border, 3);

                    float textX = headerRect.x + 6f;
                    if (match.Icon != null)
                    {
                        GUI.DrawTexture(new Rect(textX, headerRect.y + 3f, 14f, 14f), match.Icon, ScaleMode.ScaleToFit);
                        textX += 18f;
                    }

                    string headerTitle = match.MatchedPropertyPaths.Count > 0
                        ? $"{match.ComponentName}  ({match.MatchedPropertyPaths.Count} пол.)"
                        : match.ComponentName;
                    GUI.Label(new Rect(textX, headerRect.y, headerRect.width - (textX - headerRect.x) - 54f, headerRect.height), headerTitle, EnhancedInspectorStyles.BoldSmall);
                    GUI.Label(new Rect(headerRect.xMax - 52f, headerRect.y, 46f, headerRect.height), "Перейти", EnhancedInspectorStyles.MetaRight);
                }

                if (GUI.Button(headerRect, GUIContent.none, GUIStyle.none))
                {
                    JumpToMatchedComponent(gameObject, match, query);
                }

                if (match.MatchedPropertyPaths.Count > 0)
                {
                    DrawMatchedFieldsInline(match);
                }

                if (index < maxShownComponents - 1)
                {
                    GUILayout.Space(2f);
                }
            }

            if (CachedMatches.Count > maxShownComponents)
            {
                GUILayout.Label($"... и ещё {CachedMatches.Count - maxShownComponents}", EnhancedInspectorStyles.Meta);
            }

            EditorGUILayout.EndVertical();
        }

        private static void DrawMatchedFieldsInline(ComponentMatch match)
        {
            using (SerializedObject serializedObject = new SerializedObject(match.Component))
            {
                serializedObject.Update();
                for (int index = 0; index < match.MatchedPropertyPaths.Count; index++)
                {
                    SerializedProperty property = serializedObject.FindProperty(match.MatchedPropertyPaths[index]);
                    if (property == null)
                    {
                        continue;
                    }

                    float height = EditorGUI.GetPropertyHeight(property, true);
                    Rect rowRect = EditorGUILayout.GetControlRect(true, height);
                    if (Event.current.type == EventType.Repaint)
                    {
                        Rect bgRect = new Rect(rowRect.x + 8f, rowRect.y - 1f, rowRect.width - 8f, rowRect.height + 2f);
                        EditorGUI.DrawRect(bgRect, new Color(1f, 0.80f, 0.25f, 0.12f));
                        EditorGUI.DrawRect(new Rect(bgRect.x, bgRect.y, 2f, bgRect.height), new Color(1f, 0.80f, 0.25f, 0.9f));
                    }

                    Rect indentedRect = new Rect(rowRect.x + 12f, rowRect.y, Mathf.Max(20f, rowRect.width - 12f), rowRect.height);
                    EditorGUI.PropertyField(indentedRect, property, true);
                }

                serializedObject.ApplyModifiedProperties();
            }
        }

        private static void JumpToMatchedComponent(GameObject gameObject, ComponentMatch match, string query)
        {
            if (match.Component == null)
            {
                return;
            }

            ActiveEditorTracker tracker = ActiveEditorTracker.sharedTracker;
            UnityEditor.Editor[] editors = tracker.activeEditors;
            for (int index = 0; index < editors.Length; index++)
            {
                UnityEditor.Editor activeEditor = editors[index];
                if (activeEditor == null || !(activeEditor.target is Component component) || component.gameObject != gameObject)
                {
                    continue;
                }

                bool isTarget = component == match.Component;
                InternalEditorUtility.SetIsInspectorExpanded(component, isTarget);
                tracker.SetVisible(index, isTarget ? 1 : 0);
            }

            tracker.ForceRebuild();
            if (match.Component is MonoBehaviour)
            {
                EnhancedMonoBehaviourInspector.RequestJumpToMatch(match.Component, query);
            }
        }

        private static void SetAllComponentsExpanded(GameObject gameObject, bool expanded)
        {
            ActiveEditorTracker tracker = ActiveEditorTracker.sharedTracker;
            UnityEditor.Editor[] editors = tracker.activeEditors;
            for (int index = 0; index < editors.Length; index++)
            {
                UnityEditor.Editor activeEditor = editors[index];
                if (activeEditor != null && activeEditor.target is Component component && component.gameObject == gameObject)
                {
                    InternalEditorUtility.SetIsInspectorExpanded(component, expanded);
                    tracker.SetVisible(index, expanded ? 1 : 0);
                }
            }

            tracker.ForceRebuild();
        }
    }
}
