using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace CoopGame.Editor.EnhancedInspector
{
[InitializeOnLoad]
internal static class EnhancedPlayModeChanges
{
    private static readonly Dictionary<string, string> PendingJsonByGlobalId = new Dictionary<string, string>(16);

    static EnhancedPlayModeChanges()
    {
        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    public static void Queue(string globalId, string json)
    {
        if (string.IsNullOrEmpty(globalId) || string.IsNullOrEmpty(json))
        {
            return;
        }

        PendingJsonByGlobalId[globalId] = json;
    }

    public static bool IsQueued(string globalId)
    {
        if (string.IsNullOrEmpty(globalId))
        {
            return false;
        }

        return PendingJsonByGlobalId.ContainsKey(globalId);
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode || PendingJsonByGlobalId.Count == 0)
        {
            return;
        }

        foreach (KeyValuePair<string, string> kvp in PendingJsonByGlobalId)
        {
            if (GlobalObjectId.TryParse(kvp.Key, out GlobalObjectId gid))
            {
                UnityEngine.Object obj = GlobalObjectId.GlobalObjectIdentifierToObjectSlow(gid);
                if (obj != null)
                {
                    Undo.RecordObject(obj, "Keep Play Mode Changes");
                    EditorJsonUtility.FromJsonOverwrite(kvp.Value, obj);
                    EditorUtility.SetDirty(obj);
                }
            }
        }
        PendingJsonByGlobalId.Clear();
    }
}

[CustomEditor(typeof(MonoBehaviour), true)]
[CanEditMultipleObjects]
public class EnhancedMonoBehaviourInspector : UnityEditor.Editor
{
    private class SectionGroup
    {
        public string Name;
        public string Key;
        public readonly List<string> PropertyPaths = new List<string>();
    }

    private struct ContextActionInfo
    {
        public string Label;
        public MethodInfo Method;
    }

    private const string SearchControlName = "EnhancedInspectorSearchField";
    private const string CompactModePrefKey = "EnhancedInspector.CompactMode";
    private const string EnabledPrefKey = "EditorTools.EnhancedInspector.Enabled";

    private static bool _inspectorEnabledLoaded;
    private static bool _inspectorEnabled = true;
    private static readonly Dictionary<Type, Action<MonoBehaviour>> CustomRuntimeDrawers = new Dictionary<Type, Action<MonoBehaviour>>();

    public static bool InspectorEnabled
    {
        get
        {
            if (!_inspectorEnabledLoaded)
            {
                _inspectorEnabledLoaded = true;
                _inspectorEnabled = EditorPrefs.GetBool(EnabledPrefKey, true);
            }

            return _inspectorEnabled;
        }
        set
        {
            _inspectorEnabledLoaded = true;
            _inspectorEnabled = value;
            EditorPrefs.SetBool(EnabledPrefKey, value);
            ActiveEditorTracker.sharedTracker.ForceRebuild();
        }
    }

    public static void RegisterRuntimeDrawer(Type componentType, Action<MonoBehaviour> drawer)
    {
        if (componentType == null || drawer == null)
        {
            return;
        }

        CustomRuntimeDrawers[componentType] = drawer;
    }

    [MenuItem("Tools/Enhanced Inspector/Enabled", false, 35)]
    private static void ToggleInspectorEnabled()
    {
        InspectorEnabled = !InspectorEnabled;
    }

    [MenuItem("Tools/Enhanced Inspector/Enabled", true)]
    private static bool ValidateToggleInspectorEnabled()
    {
        Menu.SetChecked("Tools/Enhanced Inspector/Enabled", InspectorEnabled);
        return true;
    }

    private readonly List<SectionGroup> _sections = new List<SectionGroup>();
    private readonly Dictionary<string, SerializedProperty> _propCache = new Dictionary<string, SerializedProperty>(32);
    private readonly List<SerializedProperty> _visibleProps = new List<SerializedProperty>(16);
    private readonly Dictionary<string, string> _headerMap = new Dictionary<string, string>(16);
    private readonly HashSet<string> _pinnedPaths = new HashSet<string>(StringComparer.Ordinal);
    private readonly List<ContextActionInfo> _contextActions = new List<ContextActionInfo>(8);
    private readonly List<FieldInfo> _debugFields = new List<FieldInfo>(16);

    private string _search = string.Empty;
    private bool _onlyModified;
    private bool _onlyNulls;
    private bool _showDebug;
    private bool _showNotes;
    private bool _compactMode;
    private string _noteText = string.Empty;
    private string _notePrefKey = string.Empty;
    private string _pinsPrefKey = string.Empty;
    private string _snapshotPrefixKey = string.Empty;

    private string _lastTypeName;
    private string _displayTitle;
    private string _cachedGlobalId = string.Empty;
    private MonoScript _cachedMonoScript;
    private string _cachedScriptFileName = string.Empty;
    private int _overrideCount;
    private int _nullRefCount;
    private int _totalPropCount;
    private int _matchedPropCount;
    private bool _searchFocusRequested;
    private string _statusMessage = string.Empty;
    private double _statusExpireTime;
    private double _lastRuntimeRepaint;

    private static string _copiedJson;
    private static Type _copiedType;
    private static UnityEngine.Object _jumpHighlightTarget;
    private static string _jumpHighlightQuery = string.Empty;
    private static double _jumpHighlightExpireTime;
    private static bool _jumpScrollPending;
    private static SerializedPropertyType _copiedPropType;
    private static string _copiedPropValueStr;
    private static long _copiedPropLong;
    private static double _copiedPropDouble;
    private static bool _copiedPropBool;
    private static Color _copiedPropColor;
    private static Vector4 _copiedPropVec4;
    private static Rect _copiedPropRect;
    private static Bounds _copiedPropBounds;
    private static UnityEngine.Object _copiedPropObj;
    private static bool _hasCopiedProp;

    private static readonly GUIContent ModifiedBtnContent = new GUIContent("Modified", "Show only prefab overrides");
    private static readonly GUIContent NullsBtnContent = new GUIContent("Nulls", "Show only unassigned object references");
    private static readonly GUIContent DebugBtnContent = new GUIContent("Debug", "Peek non-serialized fields");
    private static readonly GUIContent CopyBtnContent = new GUIContent("Copy", "Copy component values as JSON (Ctrl+Shift+C)");
    private static readonly GUIContent PasteBtnContent = new GUIContent("Paste", "Paste copied component values (Ctrl+Shift+V)");
    private static readonly GUIContent KeepBtnContent = new GUIContent("Keep", "Keep Play Mode changes when exiting Play Mode");
    private static readonly GUIContent MenuBtnContent = new GUIContent("Menu", "More actions");
    private static readonly GUIContent ResetBtnContent = new GUIContent("Reset", "Revert section overrides");

    public static void RequestJumpToMatch(UnityEngine.Object targetObject, string query)
    {
        _jumpHighlightTarget = targetObject;
        _jumpHighlightQuery = query ?? string.Empty;
        _jumpHighlightExpireTime = EditorApplication.timeSinceStartup + 1.6;
        _jumpScrollPending = true;
    }

    private void OnEnable()
    {
        _compactMode = EditorPrefs.GetBool(CompactModePrefKey, false);
        RebuildSections();
    }

    private void OnDisable()
    {
        _propCache.Clear();
    }

    private void RebuildSections()
    {
        _sections.Clear();
        _propCache.Clear();
        _contextActions.Clear();
        _debugFields.Clear();
        _pinnedPaths.Clear();

        if (target == null)
        {
            return;
        }

        Type type = target.GetType();
        _lastTypeName = type.FullName;
        _displayTitle = FormatTypeName(type.Name);
        _cachedGlobalId = GlobalObjectId.GetGlobalObjectIdSlow(target).ToString();
        if (target is MonoBehaviour behaviourTarget)
        {
            _cachedMonoScript = MonoScript.FromMonoBehaviour(behaviourTarget);
        }
        else if (target is ScriptableObject scriptableTarget)
        {
            _cachedMonoScript = MonoScript.FromScriptableObject(scriptableTarget);
        }
        else
        {
            _cachedMonoScript = null;
        }
        _cachedScriptFileName = _cachedMonoScript != null ? _cachedMonoScript.name + ".cs" : string.Empty;
        _pinsPrefKey = "EnhancedInspector.Pins." + type.FullName;
        _snapshotPrefixKey = "EnhancedInspector.Snap." + type.FullName + ".";
        _notePrefKey = "EnhancedInspector.Note." + _cachedGlobalId;
        _noteText = EditorPrefs.GetString(_notePrefKey, string.Empty);
        _showNotes = !string.IsNullOrEmpty(_noteText);

        string savedPins = EditorPrefs.GetString(_pinsPrefKey, string.Empty);
        if (!string.IsNullOrEmpty(savedPins))
        {
            string[] parts = savedPins.Split('|');
            for (int i = 0; i < parts.Length; i++)
            {
                if (!string.IsNullOrEmpty(parts[i])) _pinnedPaths.Add(parts[i]);
            }
        }

        _headerMap.Clear();
        BuildTypeMetadata(type);
        SectionGroup current = null;

        SerializedProperty iter = serializedObject.GetIterator();
        bool enterChildren = true;
        while (iter.NextVisible(enterChildren))
        {
            enterChildren = false;
            if (iter.name == "m_Script")
            {
                continue;
            }

            if (_headerMap.TryGetValue(iter.name, out string headerName) && !string.IsNullOrEmpty(headerName))
            {
                current = GetOrCreateSection(headerName, type.Name);
            }
            else if (current == null)
            {
                current = GetOrCreateSection("General", type.Name);
            }

            current.PropertyPaths.Add(iter.propertyPath);
        }
    }

    private SectionGroup GetOrCreateSection(string name, string typeName)
    {
        for (int i = 0; i < _sections.Count; i++)
        {
            if (_sections[i].Name == name)
            {
                return _sections[i];
            }
        }

        SectionGroup group = new SectionGroup
        {
            Name = name,
            Key = $"EnhancedInspector.{typeName}.{name}"
        };
        _sections.Add(group);
        return group;
    }

    private void BuildTypeMetadata(Type type)
    {
        List<Type> hierarchy = new List<Type>(6);
        Type cur = type;
        while (cur != null && cur != typeof(MonoBehaviour) && cur != typeof(object))
        {
            hierarchy.Add(cur);
            cur = cur.BaseType;
        }
        hierarchy.Reverse();

        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        for (int t = 0; t < hierarchy.Count; t++)
        {
            FieldInfo[] fields = hierarchy[t].GetFields(flags);
            for (int f = 0; f < fields.Length; f++)
            {
                FieldInfo fi = fields[f];
                object[] attrs = fi.GetCustomAttributes(typeof(HeaderAttribute), false);
                if (attrs.Length > 0)
                {
                    HeaderAttribute header = (HeaderAttribute)attrs[0];
                    if (!string.IsNullOrEmpty(header.header))
                    {
                        _headerMap[fi.Name] = header.header;
                    }
                }

                bool isNonSerialized = (fi.IsPrivate && fi.GetCustomAttribute<SerializeField>() == null)
                    || fi.GetCustomAttribute<NonSerializedAttribute>() != null;
                if (isNonSerialized && !fi.IsInitOnly && !fi.Name.StartsWith("<", StringComparison.Ordinal))
                {
                    _debugFields.Add(fi);
                }
            }

            MethodInfo[] methods = hierarchy[t].GetMethods(flags);
            for (int m = 0; m < methods.Length; m++)
            {
                MethodInfo mi = methods[m];
                if (mi.GetParameters().Length != 0) continue;
                object[] ctxAttrs = mi.GetCustomAttributes(typeof(ContextMenu), false);
                for (int c = 0; c < ctxAttrs.Length; c++)
                {
                    ContextMenu cm = (ContextMenu)ctxAttrs[c];
                    if (!cm.validate && !string.IsNullOrEmpty(cm.menuItem))
                    {
                        _contextActions.Add(new ContextActionInfo { Label = cm.menuItem, Method = mi });
                    }
                }
            }
        }
    }

    private void CacheProperties()
    {
        _propCache.Clear();
        _overrideCount = 0;
        _nullRefCount = 0;
        _totalPropCount = 0;

        SerializedProperty iterator = serializedObject.GetIterator();
        bool enterChildren = true;
        while (iterator.NextVisible(enterChildren))
        {
            enterChildren = false;
            if (iterator.name == "m_Script")
            {
                continue;
            }

            SerializedProperty copy = iterator.Copy();
            _propCache[copy.propertyPath] = copy;
            _totalPropCount++;
            if (copy.prefabOverride)
            {
                _overrideCount++;
            }

            if (copy.propertyType == SerializedPropertyType.ObjectReference
                && copy.objectReferenceValue == null
                && !copy.hasMultipleDifferentValues)
            {
                _nullRefCount++;
            }
        }
    }

    private bool TryGetCachedProp(string path, out SerializedProperty prop)
    {
        if (_propCache.TryGetValue(path, out prop) && prop != null)
        {
            return true;
        }
        prop = serializedObject.FindProperty(path);
        if (prop != null)
        {
            _propCache[path] = prop;
            return true;
        }
        return false;
    }

    private void SetStatus(string msg)
    {
        _statusMessage = msg;
        _statusExpireTime = EditorApplication.timeSinceStartup + 1.8;
        Repaint();
    }

    public override void OnInspectorGUI()
    {
        if (target == null)
        {
            return;
        }

        if (!InspectorEnabled || target is EditorWindow)
        {
            base.OnInspectorGUI();
            return;
        }

        if (target is ScriptableObject && string.IsNullOrEmpty(AssetDatabase.GetAssetPath(target)))
        {
            base.OnInspectorGUI();
            return;
        }

        EnhancedInspectorStyles.EnsureInit();
        serializedObject.Update();

        if (_lastTypeName != target.GetType().FullName)
        {
            RebuildSections();
        }

        HandleInspectorKeys();
        if (Event.current.type == EventType.Layout || _propCache.Count == 0)
        {
            CacheProperties();
        }

        DrawComponentHeader();
        GUILayout.Space(_compactMode ? 2f : 4f);
        DrawToolbar();
        GUILayout.Space(_compactMode ? 3f : 6f);

        if (_showNotes)
        {
            DrawStickyNoteCard();
            GUILayout.Space(4f);
        }

        if (_contextActions.Count > 0 && targets.Length == 1)
        {
            if (DrawContextActionsBar())
            {
                GUILayout.Space(4f);
            }
        }

        if (targets.Length == 1 && Application.isPlaying)
        {
            if (DrawRuntimePanel())
            {
                GUILayout.Space(5f);
            }
        }

        if (_pinnedPaths.Count > 0)
        {
            DrawPinnedSection();
        }

        bool searching = !string.IsNullOrEmpty(_search);
        _matchedPropCount = 0;
        for (int i = 0; i < _sections.Count; i++)
        {
            DrawSection(_sections[i], searching);
        }

        if (_showDebug && targets.Length == 1)
        {
            DrawDebugPeekSection();
        }

        DrawStatusToast();
        serializedObject.ApplyModifiedProperties();

        if (_jumpHighlightTarget == target && EditorApplication.timeSinceStartup < _jumpHighlightExpireTime)
        {
            Repaint();
        }
    }

    private void HandleInspectorKeys()
    {
        Event e = Event.current;
        if (e.type != EventType.KeyDown) return;

        if ((e.control || e.command) && !e.shift && e.keyCode == KeyCode.F)
        {
            _searchFocusRequested = true;
            e.Use();
        }
        else if ((e.control || e.command) && e.shift && e.keyCode == KeyCode.C)
        {
            _copiedJson = EditorJsonUtility.ToJson(target);
            _copiedType = target.GetType();
            SetStatus("Copied " + _displayTitle + " values");
            e.Use();
        }
        else if ((e.control || e.command) && e.shift && e.keyCode == KeyCode.V)
        {
            PasteValues();
            e.Use();
        }
        else if (e.keyCode == KeyCode.Escape && (!string.IsNullOrEmpty(_search) || _onlyModified || _onlyNulls))
        {
            _search = string.Empty;
            _onlyModified = false;
            _onlyNulls = false;
            GUI.FocusControl(null);
            e.Use();
            Repaint();
        }
    }

    private void DrawComponentHeader()
    {
        Rect bar = GUILayoutUtility.GetRect(0f, 40f, GUILayout.ExpandWidth(true));
        bool showEnabled = targets.Length == 1 && target is Behaviour && bar.width > 240f;
        float reserve = (showEnabled ? 64f : 0f) + (_overrideCount > 0 ? 78f : 0f) + (_nullRefCount > 0 ? 54f : 0f);

        if (Event.current.type == EventType.Repaint)
        {
            EnhancedInspectorStyles.DrawRoundedBox(bar, EnhancedInspectorStyles.SurfaceHeader, EnhancedInspectorStyles.Border, 3);
            EnhancedInspectorStyles.DrawGradient(new Rect(bar.x + 2f, bar.y + 2f, bar.width * 0.45f, bar.height - 4f), new Color(1f, 1f, 1f, 0.025f));
            EnhancedInspectorStyles.DrawAccentStripe(bar, EnhancedInspectorStyles.Accent, 2f);

            Texture2D thumb = AssetPreview.GetMiniThumbnail(target);
            if (thumb != null)
            {
                GUI.DrawTexture(new Rect(bar.x + 10f, bar.y + 11f, 18f, 18f), thumb, ScaleMode.ScaleToFit);
            }
        }

        Rect titleRect = new Rect(bar.x + 32f, bar.y + 4f, Mathf.Max(40f, bar.width - 42f - reserve), 18f);
        string title = _displayTitle + (targets.Length > 1 ? $"  ({targets.Length})" : string.Empty);
        GUI.Label(titleRect, title, EnhancedInspectorStyles.Title);

        Rect metaRect = new Rect(bar.x + 32f, bar.y + 21f, Mathf.Max(40f, bar.width - 42f - reserve), 15f);
        if (_cachedMonoScript != null)
        {
            if (GUI.Button(metaRect, _cachedScriptFileName, EnhancedInspectorStyles.Meta))
            {
                if (Event.current.clickCount >= 2)
                {
                    AssetDatabase.OpenAsset(_cachedMonoScript);
                }
                else
                {
                    EditorGUIUtility.PingObject(_cachedMonoScript);
                }
            }
        }

        float px = bar.xMax - 8f;
        if (showEnabled && target is Behaviour behaviour)
        {
            Rect enRect = new Rect(px - 58f, bar.y + (bar.height - 18f) * 0.5f, 58f, 18f);
            if (EnhancedInspectorStyles.DrawChipButton(enRect, behaviour.enabled ? "Enabled" : "Disabled", behaviour.enabled,
                    behaviour.enabled ? EnhancedInspectorStyles.StatusOk : EnhancedInspectorStyles.TextMuted))
            {
                Undo.RecordObject(behaviour, behaviour.enabled ? "Disable Component" : "Enable Component");
                behaviour.enabled = !behaviour.enabled;
                EditorUtility.SetDirty(behaviour);
                SetStatus(behaviour.enabled ? "Component enabled" : "Component disabled");
            }
            px -= 64f;
        }

        if (_overrideCount > 0)
        {
            Rect ovRect = new Rect(px - 72f, bar.y + (bar.height - 16f) * 0.5f, 72f, 16f);
            EnhancedInspectorStyles.DrawPill(ovRect, _overrideCount + " mod", EnhancedInspectorStyles.PrefabOverride);
            px -= 78f;
        }

        if (_nullRefCount > 0)
        {
            Rect nullRect = new Rect(px - 48f, bar.y + (bar.height - 16f) * 0.5f, 48f, 16f);
            EnhancedInspectorStyles.DrawPill(nullRect, _nullRefCount + " null", EnhancedInspectorStyles.WarnDot);
        }
    }

    private void DrawToolbar()
    {
        Rect row = GUILayoutUtility.GetRect(0f, 22f, GUILayout.ExpandWidth(true));
        bool isPlaying = Application.isPlaying && targets.Length == 1;
        int buttonCount = isPlaying ? 7 : 6;
        const float gap = 3f;
        float btnW = Mathf.Clamp((row.width - 110f) / buttonCount, 34f, 48f);
        float rightW = btnW * buttonCount + gap * (buttonCount - 1);
        float clearW = string.IsNullOrEmpty(_search) ? 0f : 18f;
        Rect searchRect = new Rect(row.x, row.y + 1f, Mathf.Max(50f, row.width - rightW - clearW - 6f), 20f);

        GUI.SetNextControlName(SearchControlName);
        string placeholder = string.IsNullOrEmpty(_search)
            ? "Search... (Ctrl+F)"
            : string.Empty;
        string newSearch = EnhancedInspectorStyles.DrawSearchField(searchRect, _search, placeholder);
        if (newSearch != _search)
        {
            _search = newSearch;
            Repaint();
        }
        if (_searchFocusRequested)
        {
            EditorGUI.FocusTextInControl(SearchControlName);
            _searchFocusRequested = false;
        }

        if (!string.IsNullOrEmpty(_search))
        {
            if (Event.current.type == EventType.Repaint && searchRect.width > 110f)
            {
                GUI.Label(new Rect(searchRect.xMax - 42f, searchRect.y, 38f, 20f), $"{_matchedPropCount}/{_totalPropCount}", EnhancedInspectorStyles.MetaRight);
            }
            Rect clearRect = new Rect(searchRect.xMax + 2f, row.y + 1f, 16f, 20f);
            if (EnhancedInspectorStyles.DrawFlatButton(clearRect, "x"))
            {
                _search = string.Empty;
                GUI.FocusControl(null);
                Repaint();
            }
        }

        float bx = row.xMax - rightW;
        if (EnhancedInspectorStyles.DrawFlatButton(new Rect(bx, row.y + 1f, btnW, 20f), ModifiedBtnContent, _onlyModified))
        {
            _onlyModified = !_onlyModified;
        }
        bx += btnW + gap;

        if (EnhancedInspectorStyles.DrawFlatButton(new Rect(bx, row.y + 1f, btnW, 20f), NullsBtnContent, _onlyNulls))
        {
            _onlyNulls = !_onlyNulls;
        }
        bx += btnW + gap;

        if (EnhancedInspectorStyles.DrawFlatButton(new Rect(bx, row.y + 1f, btnW, 20f), DebugBtnContent, _showDebug))
        {
            _showDebug = !_showDebug;
        }
        bx += btnW + gap;

        if (EnhancedInspectorStyles.DrawFlatButton(new Rect(bx, row.y + 1f, btnW, 20f), CopyBtnContent))
        {
            _copiedJson = EditorJsonUtility.ToJson(target);
            _copiedType = target.GetType();
            SetStatus("Copied " + _displayTitle + " values");
        }
        bx += btnW + gap;

        bool canPaste = !string.IsNullOrEmpty(_copiedJson) && _copiedType == target.GetType();
        using (new EditorGUI.DisabledScope(!canPaste))
        {
            if (EnhancedInspectorStyles.DrawFlatButton(new Rect(bx, row.y + 1f, btnW, 20f), PasteBtnContent))
            {
                PasteValues();
            }
        }
        bx += btnW + gap;

        if (isPlaying)
        {
            bool queued = EnhancedPlayModeChanges.IsQueued(_cachedGlobalId);
            if (EnhancedInspectorStyles.DrawFlatButton(new Rect(bx, row.y + 1f, btnW, 20f), KeepBtnContent, queued))
            {
                EnhancedPlayModeChanges.Queue(_cachedGlobalId, EditorJsonUtility.ToJson(target));
                SetStatus("Queued Play Mode changes to keep");
            }
            bx += btnW + gap;
        }

        if (EnhancedInspectorStyles.DrawFlatButton(new Rect(bx, row.y + 1f, btnW, 20f), MenuBtnContent))
        {
            ShowInspectorMenu();
        }
    }

    private void DrawStickyNoteCard()
    {
        EditorGUILayout.BeginVertical(EnhancedInspectorStyles.PanelStyle, GUILayout.ExpandWidth(true));
        Rect hdr = GUILayoutUtility.GetRect(0f, 16f, GUILayout.ExpandWidth(true));
        GUI.Label(new Rect(hdr.x, hdr.y, hdr.width - 40f, 16f), "Component Note", EnhancedInspectorStyles.BoldSmall);
        if (EnhancedInspectorStyles.DrawFlatButton(new Rect(hdr.xMax - 38f, hdr.y, 38f, 16f), "Hide"))
        {
            _showNotes = false;
        }
        string next = EditorGUILayout.TextArea(_noteText, GUILayout.MinHeight(34f));
        if (next != _noteText)
        {
            _noteText = next;
            if (string.IsNullOrEmpty(_noteText)) EditorPrefs.DeleteKey(_notePrefKey);
            else EditorPrefs.SetString(_notePrefKey, _noteText);
        }
        EditorGUILayout.EndVertical();
    }

    private bool DrawContextActionsBar()
    {
        string key = "EnhancedInspector.Actions." + _lastTypeName;
        bool open = EnhancedInspectorStyles.GetFoldout(key, true);
        Rect hdr = GUILayoutUtility.GetRect(0f, 20f, GUILayout.ExpandWidth(true));
        if (Event.current.type == EventType.Repaint)
        {
            EnhancedInspectorStyles.DrawRoundedBox(hdr, EnhancedInspectorStyles.SurfaceHeader, EnhancedInspectorStyles.Border, 3);
            GUI.Label(new Rect(hdr.x + 8f, hdr.y, hdr.width - 16f, hdr.height), (open ? "▾ " : "▸ ") + "Actions", EnhancedInspectorStyles.BoldSmall);
        }
        if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && hdr.Contains(Event.current.mousePosition))
        {
            EnhancedInspectorStyles.SetFoldout(key, !open);
            Event.current.Use();
            return true;
        }
        if (!open) return true;

        EditorGUILayout.BeginVertical(EnhancedInspectorStyles.PanelStyle, GUILayout.ExpandWidth(true));
        const int perRow = 3;
        for (int i = 0; i < _contextActions.Count; i += perRow)
        {
            int count = Mathf.Min(perRow, _contextActions.Count - i);
            Rect row = GUILayoutUtility.GetRect(0f, 20f, GUILayout.ExpandWidth(true));
            float w = (row.width - (count - 1) * 4f) / count;
            for (int c = 0; c < count; c++)
            {
                ContextActionInfo act = _contextActions[i + c];
                if (EnhancedInspectorStyles.DrawFlatButton(new Rect(row.x + c * (w + 4f), row.y, w, 20f), act.Label))
                {
                    Undo.RecordObject(target, act.Label);
                    act.Method.Invoke(target, null);
                    EditorUtility.SetDirty(target);
                    SetStatus("Ran " + act.Label);
                }
            }
            if (i + perRow < _contextActions.Count) GUILayout.Space(2f);
        }
        EditorGUILayout.EndVertical();
        return true;
    }

    private void DrawPinnedSection()
    {
        _visibleProps.Clear();
        foreach (string path in _pinnedPaths)
        {
            if (TryGetCachedProp(path, out SerializedProperty prop))
            {
                _visibleProps.Add(prop);
            }
        }
        if (_visibleProps.Count == 0) return;

        Rect hdr = GUILayoutUtility.GetRect(0f, 22f, GUILayout.ExpandWidth(true));
        if (Event.current.type == EventType.Repaint)
        {
            EnhancedInspectorStyles.DrawRoundedBox(hdr, EnhancedInspectorStyles.SurfaceHeader, EnhancedInspectorStyles.BorderBright, 3);
            EnhancedInspectorStyles.DrawAccentStripe(hdr, EnhancedInspectorStyles.Accent, 2f);
            GUI.Label(new Rect(hdr.x + 10f, hdr.y, hdr.width - 50f, hdr.height), "Pinned", EnhancedInspectorStyles.SectionTitle);
            EnhancedInspectorStyles.DrawPill(new Rect(hdr.xMax - 34f, hdr.y + 3f, 26f, 16f), _visibleProps.Count.ToString(), EnhancedInspectorStyles.Accent);
        }

        EditorGUILayout.BeginVertical(EnhancedInspectorStyles.PanelStyle, GUILayout.ExpandWidth(true));
        for (int i = 0; i < _visibleProps.Count; i++)
        {
            DrawPropertyRow(_visibleProps[i]);
        }
        EditorGUILayout.EndVertical();
        GUILayout.Space(_compactMode ? 3f : 5f);
    }

    private void DrawDebugPeekSection()
    {
        if (_debugFields.Count == 0) return;
        Rect hdr = GUILayoutUtility.GetRect(0f, 22f, GUILayout.ExpandWidth(true));
        if (Event.current.type == EventType.Repaint)
        {
            EnhancedInspectorStyles.DrawRoundedBox(hdr, EnhancedInspectorStyles.SurfaceHeader, EnhancedInspectorStyles.Border, 3);
            GUI.Label(new Rect(hdr.x + 10f, hdr.y, hdr.width - 50f, hdr.height), "Debug (Non-Serialized)", EnhancedInspectorStyles.SectionTitle);
            EnhancedInspectorStyles.DrawPill(new Rect(hdr.xMax - 34f, hdr.y + 3f, 26f, 16f), _debugFields.Count.ToString(), EnhancedInspectorStyles.TextMuted);
        }

        EditorGUILayout.BeginVertical(EnhancedInspectorStyles.PanelStyle, GUILayout.ExpandWidth(true));
        using (new EditorGUI.DisabledScope(true))
        {
            for (int i = 0; i < _debugFields.Count; i++)
            {
                FieldInfo fi = _debugFields[i];
                object val = fi.GetValue(target);
                EditorGUILayout.TextField(fi.Name, val != null ? val.ToString() : "null");
            }
        }
        EditorGUILayout.EndVertical();
        GUILayout.Space(4f);
    }

    private void ShowInspectorMenu()
    {
        GenericMenu menu = new GenericMenu();
        MonoBehaviour behaviourTarget = target as MonoBehaviour;
        MonoScript script = _cachedMonoScript;

        if (_overrideCount > 0)
        {
            menu.AddItem(new GUIContent("Prefab/Revert All Overrides"), false, RevertAllOverrides);
            menu.AddItem(new GUIContent("Prefab/Apply All Overrides"), false, ApplyAllOverrides);
        }
        else
        {
            menu.AddDisabledItem(new GUIContent("Prefab/Revert All Overrides"));
            menu.AddDisabledItem(new GUIContent("Prefab/Apply All Overrides"));
        }

        menu.AddItem(new GUIContent("Snapshots/Save Snapshot 1"), false, () => SaveSnapshot(1));
        menu.AddItem(new GUIContent("Snapshots/Save Snapshot 2"), false, () => SaveSnapshot(2));
        if (SessionState.GetString(_snapshotPrefixKey + "1", string.Empty).Length > 0)
            menu.AddItem(new GUIContent("Snapshots/Restore Snapshot 1"), false, () => RestoreSnapshot(1));
        if (SessionState.GetString(_snapshotPrefixKey + "2", string.Empty).Length > 0)
            menu.AddItem(new GUIContent("Snapshots/Restore Snapshot 2"), false, () => RestoreSnapshot(2));

        menu.AddSeparator(string.Empty);
        menu.AddItem(new GUIContent("Compact Mode"), _compactMode, () =>
        {
            _compactMode = !_compactMode;
            EditorPrefs.SetBool(CompactModePrefKey, _compactMode);
            Repaint();
        });
        menu.AddItem(new GUIContent("Show Sticky Note"), _showNotes, () =>
        {
            _showNotes = !_showNotes;
            Repaint();
        });
        menu.AddItem(new GUIContent("Expand All Sections"), false, () => SetAllFoldouts(true));
        menu.AddItem(new GUIContent("Collapse All Sections"), false, () => SetAllFoldouts(false));
        menu.AddItem(new GUIContent("Clear Filters"), false, () =>
        {
            _search = string.Empty;
            _onlyModified = false;
            _onlyNulls = false;
            GUI.FocusControl(null);
            Repaint();
        });

        menu.AddSeparator(string.Empty);
        if (behaviourTarget != null)
        {
            menu.AddItem(new GUIContent("Move Up"), false, () => ComponentUtility.MoveComponentUp(behaviourTarget));
            menu.AddItem(new GUIContent("Move Down"), false, () => ComponentUtility.MoveComponentDown(behaviourTarget));
        }
        menu.AddItem(new GUIContent("Reset Component"), false, ResetComponent);
        if (targets.Length == 1 && behaviourTarget != null)
        {
            menu.AddItem(new GUIContent("Remove Component"), false, () => Undo.DestroyObjectImmediate(behaviourTarget));
        }

        menu.AddSeparator(string.Empty);
        if (script != null)
        {
            menu.AddItem(new GUIContent("Open Script"), false, () => AssetDatabase.OpenAsset(script));
            menu.AddItem(new GUIContent("Ping Script"), false, () => EditorGUIUtility.PingObject(script));
        }
        if (behaviourTarget != null)
        {
            menu.AddItem(new GUIContent("Ping GameObject"), false, () => EditorGUIUtility.PingObject(behaviourTarget.gameObject));
        }
        menu.AddItem(new GUIContent("Copy Type Name"), false, () =>
        {
            EditorGUIUtility.systemCopyBuffer = target.GetType().FullName;
            SetStatus("Copied type name");
        });
        menu.AddSeparator(string.Empty);
        menu.AddItem(new GUIContent("Help & Guide"), false, () => EnhancedInspectorHelpWindow.Open(1));

        menu.ShowAsContext();
    }

    private void SaveSnapshot(int slot)
    {
        SessionState.SetString(_snapshotPrefixKey + slot, EditorJsonUtility.ToJson(target));
        SetStatus($"Saved Snapshot {slot}");
    }

    private void RestoreSnapshot(int slot)
    {
        string json = SessionState.GetString(_snapshotPrefixKey + slot, string.Empty);
        if (string.IsNullOrEmpty(json)) return;
        Undo.RecordObjects(targets, $"Restore Snapshot {slot}");
        for (int i = 0; i < targets.Length; i++)
        {
            EditorJsonUtility.FromJsonOverwrite(json, targets[i]);
            EditorUtility.SetDirty(targets[i]);
        }
        serializedObject.Update();
        SetStatus($"Restored Snapshot {slot}");
    }

    private void ResetComponent()
    {
        Undo.RecordObjects(targets, "Reset " + _displayTitle);
        MethodInfo smartReset = typeof(Unsupported).GetMethod("SmartReset", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        for (int i = 0; i < targets.Length; i++)
        {
            if (smartReset != null) smartReset.Invoke(null, new object[] { targets[i] });
            EditorUtility.SetDirty(targets[i]);
        }
        serializedObject.Update();
        SetStatus("Reset " + _displayTitle);
        Repaint();
    }

    private void PasteValues()
    {
        if (string.IsNullOrEmpty(_copiedJson) || _copiedType != target.GetType()) return;
        Undo.RecordObjects(targets, "Paste component values");
        for (int i = 0; i < targets.Length; i++)
        {
            EditorJsonUtility.FromJsonOverwrite(_copiedJson, targets[i]);
            EditorUtility.SetDirty(targets[i]);
        }
        serializedObject.Update();
        SetStatus("Pasted values onto " + targets.Length + " object" + (targets.Length == 1 ? string.Empty : "s"));
        Repaint();
    }

    private void RevertAllOverrides()
    {
        bool reverted = false;
        for (int s = 0; s < _sections.Count; s++)
        {
            SectionGroup section = _sections[s];
            for (int i = 0; i < section.PropertyPaths.Count; i++)
            {
                SerializedProperty prop = serializedObject.FindProperty(section.PropertyPaths[i]);
                if (prop != null && prop.prefabOverride)
                {
                    PrefabUtility.RevertPropertyOverride(prop, InteractionMode.UserAction);
                    reverted = true;
                }
            }
        }
        if (reverted)
        {
            serializedObject.Update();
            SetStatus("Reverted all prefab overrides");
        }
    }

    private void ApplyAllOverrides()
    {
        string assetPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(target);
        if (string.IsNullOrEmpty(assetPath)) return;

        bool applied = false;
        for (int s = 0; s < _sections.Count; s++)
        {
            SectionGroup section = _sections[s];
            for (int i = 0; i < section.PropertyPaths.Count; i++)
            {
                SerializedProperty prop = serializedObject.FindProperty(section.PropertyPaths[i]);
                if (prop != null && prop.prefabOverride)
                {
                    PrefabUtility.ApplyPropertyOverride(prop, assetPath, InteractionMode.UserAction);
                    applied = true;
                }
            }
        }
        if (applied)
        {
            serializedObject.Update();
            SetStatus("Applied overrides to prefab");
        }
    }

    private void DrawStatusToast()
    {
        if (string.IsNullOrEmpty(_statusMessage)) return;
        float remaining = (float)(_statusExpireTime - EditorApplication.timeSinceStartup);
        if (remaining <= 0f)
        {
            _statusMessage = string.Empty;
            return;
        }

        float alpha = Mathf.Clamp01(remaining / 0.35f);
        Rect r = GUILayoutUtility.GetRect(0f, 20f, GUILayout.ExpandWidth(true));
        if (Event.current.type == EventType.Repaint)
        {
            Color prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            EnhancedInspectorStyles.DrawRoundedBox(r, EnhancedInspectorStyles.SurfaceHeader, EnhancedInspectorStyles.Border, 3);
            EnhancedInspectorStyles.DrawAccentStripe(r, EnhancedInspectorStyles.Accent, 2f);
            GUI.Label(new Rect(r.x + 9f, r.y, r.width - 16f, r.height), _statusMessage, EnhancedInspectorStyles.Meta);
            GUI.color = prev;
        }
        Repaint();
    }

    private void DrawStateRow(params (string label, bool on, Color tint)[] states)
    {
        if (states == null || states.Length == 0) return;
        Rect row = GUILayoutUtility.GetRect(0f, 18f, GUILayout.ExpandWidth(true));
        const float gap = 4f;
        float w = (row.width - gap * (states.Length - 1)) / states.Length;
        for (int i = 0; i < states.Length; i++)
        {
            Rect r = new Rect(row.x + i * (w + gap), row.y + 1f, w, 16f);
            Color c = states[i].on ? states[i].tint : EnhancedInspectorStyles.TextMuted;
            EnhancedInspectorStyles.DrawPill(r, states[i].label, c);
        }
    }

    private bool DrawRuntimePanel()
    {
        if (!(target is MonoBehaviour behaviour))
        {
            return false;
        }

        if (CustomRuntimeDrawers.TryGetValue(behaviour.GetType(), out Action<MonoBehaviour> customDrawer))
        {
            BeginCard("Runtime  ·  " + _displayTitle);
            customDrawer(behaviour);
            EndCard();
            RequestRuntimeRepaint(false);
            return true;
        }

        return false;
    }

    private void RequestRuntimeRepaint(bool animating)
    {
        double now = EditorApplication.timeSinceStartup;
        if (animating || now - _lastRuntimeRepaint >= 0.066)
        {
            _lastRuntimeRepaint = now;
            Repaint();
        }
    }

    private void BeginCard(string title)
    {
        EditorGUILayout.BeginVertical(EnhancedInspectorStyles.PanelStyle, GUILayout.ExpandWidth(true));
        Rect header = GUILayoutUtility.GetRect(0f, 18f, GUILayout.ExpandWidth(true));
        if (Event.current.type == EventType.Repaint)
        {
            GUI.Label(new Rect(header.x, header.y, Mathf.Max(20f, header.width - 50f), header.height), title, EnhancedInspectorStyles.SectionTitle);
            EnhancedInspectorStyles.DrawPill(new Rect(header.xMax - 44f, header.y + 1f, 44f, 15f), "LIVE", EnhancedInspectorStyles.StatusOk);
        }
        GUILayout.Space(4f);
    }

    private void EndCard()
    {
        GUILayout.Space(2f);
        EditorGUILayout.EndVertical();
    }

    private static void DrawActionRow(params (string label, Action action)[] buttons)
    {
        Rect row = GUILayoutUtility.GetRect(0f, 22f, GUILayout.ExpandWidth(true));
        float gap = 4f;
        float w = (row.width - gap * (buttons.Length - 1)) / buttons.Length;
        for (int i = 0; i < buttons.Length; i++)
        {
            Rect r = new Rect(row.x + i * (w + gap), row.y, w, row.height);
            if (EnhancedInspectorStyles.DrawFlatButton(r, new GUIContent(buttons[i].label, buttons[i].label)))
            {
                buttons[i].action?.Invoke();
            }
        }
    }

    private void DrawSection(SectionGroup section, bool searching)
    {
        _visibleProps.Clear();
        bool hasOverride = false;
        bool sectionMatchesSearch = searching && section.Name.IndexOf(_search, StringComparison.OrdinalIgnoreCase) >= 0;

        for (int i = 0; i < section.PropertyPaths.Count; i++)
        {
            if (!TryGetCachedProp(section.PropertyPaths[i], out SerializedProperty prop)) continue;
            if (prop.prefabOverride) hasOverride = true;
            if (_onlyModified && !prop.prefabOverride) continue;
            bool isNullRef = prop.propertyType == SerializedPropertyType.ObjectReference && prop.objectReferenceValue == null && !prop.hasMultipleDifferentValues;
            if (_onlyNulls && !isNullRef) continue;
            if (searching && !sectionMatchesSearch && !MatchesSearch(prop, _search)) continue;
            _visibleProps.Add(prop);
        }

        if (_visibleProps.Count == 0) return;
        _matchedPropCount += _visibleProps.Count;

        bool isOpen = searching || _onlyModified || _onlyNulls || EnhancedInspectorStyles.GetFoldout(section.Key, true);
        float hdrH = _compactMode ? 22f : 26f;
        Rect headerRect = GUILayoutUtility.GetRect(0f, hdrH, GUILayout.ExpandWidth(true));
        Event e = Event.current;
        bool hovered = headerRect.Contains(e.mousePosition);
        bool showReset = isOpen && hasOverride;
        Rect resetRect = new Rect(headerRect.xMax - 50f, headerRect.y + (hdrH - 20f) * 0.5f, 44f, 20f);

        if (e.type == EventType.Repaint)
        {
            EnhancedInspectorStyles.DrawRoundedBox(headerRect, hovered ? EnhancedInspectorStyles.SurfaceHover : EnhancedInspectorStyles.SurfaceHeader,
                isOpen ? EnhancedInspectorStyles.BorderBright : EnhancedInspectorStyles.Border, 3);
            if (isOpen) EnhancedInspectorStyles.DrawAccentStripe(headerRect, EnhancedInspectorStyles.Accent, 2f);

            GUI.Label(new Rect(headerRect.x + 9f, headerRect.y, 12f, headerRect.height), isOpen ? "▾" : "▸", EnhancedInspectorStyles.Meta);

            float pillRight = showReset ? headerRect.xMax - 56f : headerRect.xMax - 8f;
            Rect countRect = new Rect(pillRight - 28f, headerRect.y + (headerRect.height - 16f) * 0.5f, 28f, 16f);
            EnhancedInspectorStyles.DrawPill(countRect, _visibleProps.Count.ToString(), hasOverride ? EnhancedInspectorStyles.PrefabOverride : EnhancedInspectorStyles.TextMuted);

            float titleX = headerRect.x + 24f;
            GUI.Label(new Rect(titleX, headerRect.y, Mathf.Max(20f, countRect.x - titleX - 10f), headerRect.height), section.Name, EnhancedInspectorStyles.SectionTitle);
        }

        if (showReset && EnhancedInspectorStyles.DrawFlatButton(resetRect, ResetBtnContent, false))
        {
            RevertSectionOverrides(section);
            return;
        }

        if (e.type == EventType.MouseDown && e.button == 0 && headerRect.Contains(e.mousePosition))
        {
            if (!(showReset && resetRect.Contains(e.mousePosition)))
            {
                if (e.alt) SetAllFoldouts(!isOpen);
                else EnhancedInspectorStyles.SetFoldout(section.Key, !isOpen);
                e.Use();
                Repaint();
            }
        }
        else if (e.type == EventType.ContextClick && headerRect.Contains(e.mousePosition))
        {
            GenericMenu menu = new GenericMenu();
            menu.AddItem(new GUIContent(isOpen ? "Collapse Section" : "Expand Section"), false, () =>
            {
                EnhancedInspectorStyles.SetFoldout(section.Key, !isOpen);
                Repaint();
            });
            menu.AddItem(new GUIContent("Expand All"), false, () => SetAllFoldouts(true));
            menu.AddItem(new GUIContent("Collapse All"), false, () => SetAllFoldouts(false));
            if (hasOverride) menu.AddItem(new GUIContent("Revert Section Overrides"), false, () => RevertSectionOverrides(section));
            menu.ShowAsContext();
            e.Use();
        }

        if (isOpen)
        {
            EditorGUILayout.BeginVertical(EnhancedInspectorStyles.PanelStyle, GUILayout.ExpandWidth(true));
            for (int i = 0; i < _visibleProps.Count; i++)
            {
                DrawPropertyRow(_visibleProps[i]);
            }
            EditorGUILayout.EndVertical();
        }

        GUILayout.Space(_compactMode ? 3f : 5f);
    }

    private void DrawPropertyRow(SerializedProperty prop)
    {
        Event e = Event.current;
        bool isMissingRef = prop.propertyType == SerializedPropertyType.ObjectReference && prop.objectReferenceValue == null && !prop.hasMultipleDifferentValues;
        Rect propRect = EditorGUILayout.GetControlRect(true, EditorGUI.GetPropertyHeight(prop, true));

        string headerQuery = target is Component componentTarget
            ? EnhancedGameObjectHeader.GetActiveQuery(componentTarget.gameObject)
            : string.Empty;
        string effectiveQuery = !string.IsNullOrEmpty(_search) ? _search : headerQuery;
        bool matchesActiveSearch = !string.IsNullOrEmpty(effectiveQuery) && MatchesSearch(prop, effectiveQuery);
        bool isJumpHighlighted = _jumpHighlightTarget == target
            && EditorApplication.timeSinceStartup < _jumpHighlightExpireTime
            && (string.IsNullOrEmpty(_jumpHighlightQuery) || MatchesSearch(prop, _jumpHighlightQuery));

        if (_jumpScrollPending && isJumpHighlighted && e.type == EventType.Repaint)
        {
            _jumpScrollPending = false;
            GUI.ScrollTo(new Rect(propRect.x, Mathf.Max(0f, propRect.y - 36f), propRect.width, propRect.height + 72f));
        }

        if (e.type == EventType.Repaint)
        {
            if (isJumpHighlighted)
            {
                float pulse = Mathf.Clamp01((float)(_jumpHighlightExpireTime - EditorApplication.timeSinceStartup) / 1.6f);
                Rect bgRect = new Rect(propRect.x - 4f, propRect.y - 1f, propRect.width + 8f, propRect.height + 2f);
                EditorGUI.DrawRect(bgRect, new Color(1f, 0.78f, 0.22f, 0.26f * pulse));
                EditorGUI.DrawRect(new Rect(bgRect.x, bgRect.y, 3f, bgRect.height), new Color(1f, 0.78f, 0.22f, 0.95f * pulse));
            }
            else if (matchesActiveSearch)
            {
                Rect bgRect = new Rect(propRect.x - 4f, propRect.y - 1f, propRect.width + 8f, propRect.height + 2f);
                EditorGUI.DrawRect(bgRect, new Color(0.28f, 0.62f, 1f, 0.18f));
                EditorGUI.DrawRect(new Rect(bgRect.x, bgRect.y, 3f, bgRect.height), new Color(0.32f, 0.68f, 1f, 0.9f));
            }

            if (prop.prefabOverride)
            {
                EnhancedInspectorStyles.DrawRoundedBox(new Rect(propRect.x - 5f, propRect.y + 4f, 2f, Mathf.Max(6f, propRect.height - 8f)), EnhancedInspectorStyles.PrefabOverride, new Color(0f, 0f, 0f, 0f), 1);
            }
            if (isMissingRef)
            {
                EnhancedInspectorStyles.DrawRoundedBox(new Rect(propRect.x - 5f, propRect.y + 7f, 3f, 3f), EnhancedInspectorStyles.WarnDot, new Color(0f, 0f, 0f, 0f), 1);
            }
        }
        EditorGUI.PropertyField(propRect, prop, true);
        if (e.type == EventType.ContextClick && propRect.Contains(e.mousePosition))
        {
            ShowPropertyMenu(prop);
            e.Use();
        }
        if (!_compactMode) GUILayout.Space(2f);
    }

    private void ShowPropertyMenu(SerializedProperty prop)
    {
        GenericMenu menu = new GenericMenu();
        string path = prop.propertyPath;
        bool pinned = _pinnedPaths.Contains(path);

        menu.AddItem(new GUIContent(pinned ? "Unpin Field" : "Pin Field"), false, () => TogglePin(path));

        if (prop.prefabOverride)
        {
            menu.AddItem(new GUIContent("Revert Override"), false, () =>
            {
                PrefabUtility.RevertPropertyOverride(prop, InteractionMode.UserAction);
                serializedObject.Update();
                SetStatus("Reverted " + prop.displayName);
            });
        }
        else
        {
            menu.AddDisabledItem(new GUIContent("Revert Override"));
        }

        menu.AddSeparator(string.Empty);
        menu.AddItem(new GUIContent("Copy Value"), false, () => CopyPropertyValue(prop));
        if (_hasCopiedProp && _copiedPropType == prop.propertyType)
        {
            menu.AddItem(new GUIContent("Paste Value"), false, () => PastePropertyValue(prop));
        }
        else
        {
            menu.AddDisabledItem(new GUIContent("Paste Value"));
        }

        if (prop.propertyType == SerializedPropertyType.ObjectReference && target is Component comp)
        {
            Type fieldType = GetPropertyFieldType(target.GetType(), prop.name);
            if (fieldType != null && typeof(Component).IsAssignableFrom(fieldType))
            {
                menu.AddItem(new GUIContent("Auto-Find/On Self"), false, () => AssignObjRef(prop, comp.GetComponent(fieldType)));
                menu.AddItem(new GUIContent("Auto-Find/In Children"), false, () => AssignObjRef(prop, comp.GetComponentInChildren(fieldType, true)));
                menu.AddItem(new GUIContent("Auto-Find/In Parent"), false, () => AssignObjRef(prop, comp.GetComponentInParent(fieldType)));
                menu.AddItem(new GUIContent("Auto-Find/In Scene"), false, () => AssignObjRef(prop, UnityEngine.Object.FindAnyObjectByType(fieldType)));
            }
        }

        if (prop.propertyType == SerializedPropertyType.Integer || prop.propertyType == SerializedPropertyType.Float
            || prop.propertyType == SerializedPropertyType.Vector2 || prop.propertyType == SerializedPropertyType.Vector3)
        {
            menu.AddItem(new GUIContent("Math/Zero"), false, () => ApplyNumericMath(prop, 0));
            menu.AddItem(new GUIContent("Math/Negate"), false, () => ApplyNumericMath(prop, 1));
            menu.AddItem(new GUIContent("Math/× 0.5"), false, () => ApplyNumericMath(prop, 2));
            menu.AddItem(new GUIContent("Math/× 2"), false, () => ApplyNumericMath(prop, 3));
            menu.AddItem(new GUIContent("Math/Round"), false, () => ApplyNumericMath(prop, 4));
        }

        if (prop.isArray && prop.propertyType != SerializedPropertyType.String)
        {
            menu.AddItem(new GUIContent("Array/Clear"), false, () => { prop.ClearArray(); serializedObject.ApplyModifiedProperties(); });
            menu.AddItem(new GUIContent("Array/Reverse"), false, () => ReverseArray(prop));
            if (prop.arraySize > 0)
            {
                menu.AddItem(new GUIContent("Array/Duplicate Last"), false, () =>
                {
                    prop.InsertArrayElementAtIndex(prop.arraySize - 1);
                    serializedObject.ApplyModifiedProperties();
                });
                menu.AddItem(new GUIContent("Array/Remove Nulls"), false, () => RemoveArrayNulls(prop));
                menu.AddItem(new GUIContent("Array/Sort by Name"), false, () => SortArrayByName(prop));
            }
        }

        menu.AddSeparator(string.Empty);
        menu.AddItem(new GUIContent("Copy/Field Name"), false, () => { EditorGUIUtility.systemCopyBuffer = prop.name; SetStatus("Copied field name"); });
        menu.AddItem(new GUIContent("Copy/Property Path"), false, () => { EditorGUIUtility.systemCopyBuffer = prop.propertyPath; SetStatus("Copied property path"); });
        menu.AddItem(new GUIContent("Copy/FindProperty Snippet"), false, () =>
        {
            EditorGUIUtility.systemCopyBuffer = $"serializedObject.FindProperty(\"{prop.propertyPath}\")";
            SetStatus("Copied FindProperty snippet");
        });
        menu.ShowAsContext();
    }

    private void TogglePin(string path)
    {
        if (_pinnedPaths.Contains(path)) _pinnedPaths.Remove(path);
        else _pinnedPaths.Add(path);

        StringBuilder sb = new StringBuilder();
        foreach (string p in _pinnedPaths)
        {
            if (sb.Length > 0) sb.Append('|');
            sb.Append(p);
        }
        if (sb.Length == 0) EditorPrefs.DeleteKey(_pinsPrefKey);
        else EditorPrefs.SetString(_pinsPrefKey, sb.ToString());
        Repaint();
    }

    private void CopyPropertyValue(SerializedProperty prop)
    {
        _copiedPropType = prop.propertyType;
        _hasCopiedProp = true;
        switch (prop.propertyType)
        {
            case SerializedPropertyType.Integer: _copiedPropLong = prop.longValue; break;
            case SerializedPropertyType.Float: _copiedPropDouble = prop.doubleValue; break;
            case SerializedPropertyType.Boolean: _copiedPropBool = prop.boolValue; break;
            case SerializedPropertyType.String: _copiedPropValueStr = prop.stringValue; break;
            case SerializedPropertyType.Color: _copiedPropColor = prop.colorValue; break;
            case SerializedPropertyType.Vector2: _copiedPropVec4 = prop.vector2Value; break;
            case SerializedPropertyType.Vector3: _copiedPropVec4 = prop.vector3Value; break;
            case SerializedPropertyType.Vector4: _copiedPropVec4 = prop.vector4Value; break;
            case SerializedPropertyType.Rect: _copiedPropRect = prop.rectValue; break;
            case SerializedPropertyType.Bounds: _copiedPropBounds = prop.boundsValue; break;
            case SerializedPropertyType.Enum: _copiedPropLong = prop.enumValueIndex; break;
            case SerializedPropertyType.ObjectReference: _copiedPropObj = prop.objectReferenceValue; break;
            case SerializedPropertyType.LayerMask: _copiedPropLong = prop.intValue; break;
            default: _hasCopiedProp = false; break;
        }
        SetStatus(_hasCopiedProp ? "Copied " + prop.displayName : "Unsupported property type");
    }

    private void PastePropertyValue(SerializedProperty prop)
    {
        if (!_hasCopiedProp || _copiedPropType != prop.propertyType) return;
        switch (prop.propertyType)
        {
            case SerializedPropertyType.Integer: prop.longValue = _copiedPropLong; break;
            case SerializedPropertyType.Float: prop.doubleValue = _copiedPropDouble; break;
            case SerializedPropertyType.Boolean: prop.boolValue = _copiedPropBool; break;
            case SerializedPropertyType.String: prop.stringValue = _copiedPropValueStr; break;
            case SerializedPropertyType.Color: prop.colorValue = _copiedPropColor; break;
            case SerializedPropertyType.Vector2: prop.vector2Value = _copiedPropVec4; break;
            case SerializedPropertyType.Vector3: prop.vector3Value = _copiedPropVec4; break;
            case SerializedPropertyType.Vector4: prop.vector4Value = _copiedPropVec4; break;
            case SerializedPropertyType.Rect: prop.rectValue = _copiedPropRect; break;
            case SerializedPropertyType.Bounds: prop.boundsValue = _copiedPropBounds; break;
            case SerializedPropertyType.Enum: prop.enumValueIndex = (int)_copiedPropLong; break;
            case SerializedPropertyType.ObjectReference: prop.objectReferenceValue = _copiedPropObj; break;
            case SerializedPropertyType.LayerMask: prop.intValue = (int)_copiedPropLong; break;
        }
        serializedObject.ApplyModifiedProperties();
        SetStatus("Pasted " + prop.displayName);
    }

    private void AssignObjRef(SerializedProperty prop, UnityEngine.Object found)
    {
        if (found == null)
        {
            SetStatus("No matching component found");
            return;
        }
        prop.objectReferenceValue = found;
        serializedObject.ApplyModifiedProperties();
        SetStatus("Assigned " + found.name);
    }

    private static Type GetPropertyFieldType(Type type, string fieldName)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        while (type != null && type != typeof(object))
        {
            FieldInfo fi = type.GetField(fieldName, flags);
            if (fi != null) return fi.FieldType;
            type = type.BaseType;
        }
        return null;
    }

    private void ApplyNumericMath(SerializedProperty prop, int op)
    {
        switch (prop.propertyType)
        {
            case SerializedPropertyType.Integer:
                int iv = prop.intValue;
                prop.intValue = op == 0 ? 0 : op == 1 ? -iv : op == 2 ? iv / 2 : op == 3 ? iv * 2 : iv;
                break;
            case SerializedPropertyType.Float:
                float fv = prop.floatValue;
                prop.floatValue = op == 0 ? 0f : op == 1 ? -fv : op == 2 ? fv * 0.5f : op == 3 ? fv * 2f : Mathf.Round(fv);
                break;
            case SerializedPropertyType.Vector2:
                Vector2 v2 = prop.vector2Value;
                prop.vector2Value = op == 0 ? Vector2.zero : op == 1 ? -v2 : op == 2 ? v2 * 0.5f : op == 3 ? v2 * 2f : new Vector2(Mathf.Round(v2.x), Mathf.Round(v2.y));
                break;
            case SerializedPropertyType.Vector3:
                Vector3 v3 = prop.vector3Value;
                prop.vector3Value = op == 0 ? Vector3.zero : op == 1 ? -v3 : op == 2 ? v3 * 0.5f : op == 3 ? v3 * 2f : new Vector3(Mathf.Round(v3.x), Mathf.Round(v3.y), Mathf.Round(v3.z));
                break;
        }
        serializedObject.ApplyModifiedProperties();
    }

    private void ReverseArray(SerializedProperty property)
    {
        int count = property.arraySize;
        for (int index = 0; index < count - 1; index++)
        {
            property.MoveArrayElement(count - 1, index);
        }

        serializedObject.ApplyModifiedProperties();
    }

    private void RemoveArrayNulls(SerializedProperty prop)
    {
        for (int i = prop.arraySize - 1; i >= 0; i--)
        {
            SerializedProperty el = prop.GetArrayElementAtIndex(i);
            if (el.propertyType == SerializedPropertyType.ObjectReference && el.objectReferenceValue == null)
            {
                prop.DeleteArrayElementAtIndex(i);
                if (i < prop.arraySize && prop.GetArrayElementAtIndex(i).objectReferenceValue == null)
                {
                    prop.DeleteArrayElementAtIndex(i);
                }
            }
        }
        serializedObject.ApplyModifiedProperties();
    }

    private void SortArrayByName(SerializedProperty prop)
    {
        int n = prop.arraySize;
        for (int i = 0; i < n - 1; i++)
        {
            for (int j = i + 1; j < n; j++)
            {
                SerializedProperty a = prop.GetArrayElementAtIndex(i);
                SerializedProperty b = prop.GetArrayElementAtIndex(j);
                if (a.propertyType == SerializedPropertyType.ObjectReference && b.propertyType == SerializedPropertyType.ObjectReference)
                {
                    string na = a.objectReferenceValue != null ? a.objectReferenceValue.name : string.Empty;
                    string nb = b.objectReferenceValue != null ? b.objectReferenceValue.name : string.Empty;
                    if (string.Compare(na, nb, StringComparison.OrdinalIgnoreCase) > 0)
                    {
                        prop.MoveArrayElement(j, i);
                    }
                }
            }
        }
        serializedObject.ApplyModifiedProperties();
    }

    private void RevertSectionOverrides(SectionGroup section)
    {
        for (int i = 0; i < section.PropertyPaths.Count; i++)
        {
            SerializedProperty prop = serializedObject.FindProperty(section.PropertyPaths[i]);
            if (prop != null && prop.prefabOverride)
            {
                PrefabUtility.RevertPropertyOverride(prop, InteractionMode.UserAction);
            }
        }
        serializedObject.Update();
        SetStatus("Reverted " + section.Name + " overrides");
    }

    private void SetAllFoldouts(bool open)
    {
        for (int i = 0; i < _sections.Count; i++)
        {
            EnhancedInspectorStyles.SetFoldout(_sections[i].Key, open);
        }
        Repaint();
    }

    private static bool MatchesSearch(SerializedProperty prop, string query)
    {
        return prop.displayName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
            || prop.name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static string FormatTypeName(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return raw;
        StringBuilder sb = new StringBuilder(raw.Length + 4);
        sb.Append(raw[0]);
        for (int i = 1; i < raw.Length; i++)
        {
            char c = raw[i];
            char prev = raw[i - 1];
            if (char.IsUpper(c) && (char.IsLower(prev) || (i + 1 < raw.Length && char.IsLower(raw[i + 1]))))
            {
                sb.Append(' ');
            }
            sb.Append(c);
        }
        return sb.ToString();
    }
}

[CustomEditor(typeof(ScriptableObject), true, isFallback = true)]
[CanEditMultipleObjects]
public class EnhancedScriptableObjectInspector : EnhancedMonoBehaviourInspector
{
}
}
