using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CoopGame.Editor.EnhancedInspector
{
public class EnhancedHierarchyWindow : EditorWindow
{
    private readonly List<GameObject> _rootObjectsBuffer = new List<GameObject>(64);
    private Scene _cachedDdolScene;
    private bool _suppressHierarchyChanged;
    private float CurrentRowHeight => _compactRows ? 18f : 22f;
    private const float IndentWidth = 14f;
    private const string SessionCollapsedKey = "EnhancedHierarchyWindow.Collapsed";
    private const string SessionCollapsedScenesKey = "EnhancedHierarchyWindow.CollapsedScenes";
    private const string SessionSearchKey = "EnhancedHierarchyWindow.Search";
    private const string SessionLockedKey = "EnhancedHierarchyWindow.Locked";
    private const string SessionPreviewKey = "EnhancedHierarchyWindow.HoverPreview";
    private const string SessionCategoryKey = "EnhancedHierarchyWindow.Category";
    private const string SessionGroupByCatKey = "EnhancedHierarchyWindow.GroupByCategory";
    private const string SessionBookmarksKey = "EnhancedHierarchyWindow.Bookmarks";
    private const string SessionCompIconsKey = "EnhancedHierarchyWindow.CompIcons";
    private const string SessionCompactRowsKey = "EnhancedHierarchyWindow.CompactRows";
    private const double HoverPreviewDelay = 0.22;

    private enum ObjectCategory
    {
        All,
        Folders,
        Scripts,
        VFX,
        Lights,
        Cameras,
        Physics,
        Visuals,
        Audio,
        UI,
        Other
    }

    private struct VisibleRow
    {
        public bool IsSceneHeader;
        public bool IsCategoryHeader;
        public Scene Scene;
        public string SceneTitle;
        public bool IsDontDestroyOnLoad;
        public ObjectCategory Category;
        public int CategoryCount;
        public GameObject Go;
        public int Depth;
    }

    private struct RowMeta
    {
        public GUIContent Icon;
        public bool IsFolder;
        public bool IsPrefab;
        public bool IsPrefabRoot;
        public string DisplayName;
        public int MissingScripts;
        public ObjectCategory Category;
        public Color CategoryColor;
        public Texture2D[] MiniIcons;
    }

    private enum DropPosition
    {
        None,
        Before,
        Inside,
        After
    }

    [SerializeField] private string _search = string.Empty;
    [SerializeField] private bool _onlyActive;
    [SerializeField] private bool _onlyIssues;
    [SerializeField] private ObjectCategory _selectedCategory = ObjectCategory.All;
    [SerializeField] private bool _groupByCategory;
    [SerializeField] private bool _isLocked;
    [SerializeField] private bool _showHoverPreview = true;
    [SerializeField] private bool _showComponentIcons = true;
    [SerializeField] private bool _compactRows = true;
    [SerializeField] private Vector2 _scroll;
    [SerializeField] private List<string> _collapsedPaths = new List<string>();
    [SerializeField] private List<string> _collapsedScenes = new List<string>();
    [SerializeField] private List<string> _bookmarkPaths = new List<string>();

    private readonly HashSet<string> _collapsedPathSet = new HashSet<string>(StringComparer.Ordinal);
    private readonly HashSet<string> _collapsedSceneSet = new HashSet<string>(StringComparer.Ordinal);
    private readonly HashSet<string> _bookmarkPathSet = new HashSet<string>(StringComparer.Ordinal);
    private readonly HashSet<ObjectCategory> _collapsedCategories = new HashSet<ObjectCategory>();
    private readonly List<GameObject> _selectionHistory = new List<GameObject>(40);
    private int _historyIndex = -1;
    private bool _navigatingHistory;
    private int _totalIssuesCount;
    private static Vector3 _copiedWorldPos;
    private static bool _hasCopiedWorldPos;
    private static readonly Dictionary<Type, Texture2D> MiniTypeThumbCache = new Dictionary<Type, Texture2D>(32);
    private readonly List<VisibleRow> _visibleRows = new List<VisibleRow>(256);
    private readonly Dictionary<EntityId, RowMeta> _rowMetaCache = new Dictionary<EntityId, RowMeta>(256);
    private readonly List<Component> _componentBuffer = new List<Component>(16);
    private readonly StringBuilder _pathBuilder = new StringBuilder(128);

    private bool _rowsDirty = true;
    private GameObject _renamingTarget;
    private string _renameBuffer = string.Empty;
    private bool _focusRename;
    private GameObject _dragSource;
    private GameObject _lastSelectedAnchor;
    private int _dropRowIndex = -1;
    private DropPosition _dropPosition = DropPosition.None;

    private readonly HierarchyHoverPreview _hoverPreview = new HierarchyHoverPreview();
    private GameObject _hoveredGo;
    private double _hoverStartTime;
    private Vector2 _lastMousePos;
    private bool _previewPending;

    private static GUIStyle _rowLabel;
    private static GUIStyle _rowLabelMuted;
    private static GUIStyle _rowLabelPrefab;
    private static GUIStyle _sceneHeaderLabel;
    private static GUIStyle _badgeStyle;

    private static GUIContent _folderIcon;
    private static GUIContent _cameraIcon;
    private static GUIContent _lightIcon;
    private static GUIContent _charIcon;
    private static GUIContent _worldIcon;
    private static GUIContent _physicsIcon;
    private static GUIContent _objectIcon;
    private static GUIContent _prefabIcon;
    private static GUIContent _prefabVariantIcon;
    private static GUIContent _sceneIcon;
    private static GUIContent _eyeIcon;
    private static GUIContent _lockIcon;
    private static GUIContent _warnIcon;
    private static GUIContent _lockWindowContent;
    private static GUIContent _createBtnContent;
    private static GUIContent _activeBtnContent;
    private static GUIContent _groupBtnContent;
    private static GUIContent _issuesBtnContent;
    private static GUIContent _expandBtnContent;
    private static GUIContent _foldBtnContent;

    private static readonly string[] LayerNames = new string[32];
    private static bool _layersCached;
    private static string[] _cachedCreateMenuPaths;

    private static readonly HashSet<string> ExcludedGameObjectMenus = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "GameObject/Move To View",
        "GameObject/Align With View",
        "GameObject/Align View to Selected",
        "GameObject/Toggle Active State",
        "GameObject/Set as first sibling",
        "GameObject/Set as last sibling",
        "GameObject/Make Parent",
        "GameObject/Clear Parent",
        "GameObject/Center On Children",
        "GameObject/Break Prefab Instance",
        "GameObject/Create Folder",
        "GameObject/Create Folder From Selection",
        "GameObject/Sort Children Alphabetically",
        "GameObject/Convert To Prefab"
    };

    private static readonly string[] FallbackCreateMenuPaths =
    {
        "GameObject/Create Empty",
        "GameObject/Create Empty Child",
        "GameObject/Create Empty Parent",
        "GameObject/3D Object/Cube",
        "GameObject/3D Object/Sphere",
        "GameObject/3D Object/Capsule",
        "GameObject/3D Object/Cylinder",
        "GameObject/3D Object/Plane",
        "GameObject/3D Object/Quad",
        "GameObject/3D Object/Text - TextMeshPro",
        "GameObject/3D Object/Ragdoll...",
        "GameObject/3D Object/Terrain",
        "GameObject/3D Object/Tree",
        "GameObject/3D Object/Wind Zone",
        "GameObject/2D Object/Sprites/Square",
        "GameObject/2D Object/Sprites/Circle",
        "GameObject/2D Object/Sprites/Capsule",
        "GameObject/2D Object/Sprites/Isometric Diamond",
        "GameObject/2D Object/Sprites/Hexagon Flat-Top",
        "GameObject/2D Object/Sprites/Hexagon Pointed-Top",
        "GameObject/2D Object/Sprites/9-Sliced",
        "GameObject/2D Object/Sprite Shape/Open Shape",
        "GameObject/2D Object/Sprite Shape/Closed Shape",
        "GameObject/2D Object/Tilemap/Rectangular",
        "GameObject/2D Object/Tilemap/Hexagonal Point-Top",
        "GameObject/2D Object/Tilemap/Hexagonal Flat-Top",
        "GameObject/2D Object/Tilemap/Isometric",
        "GameObject/2D Object/Tilemap/Isometric Z as Y",
        "GameObject/2D Object/Physics/Static Sprite",
        "GameObject/2D Object/Physics/Dynamic Sprite",
        "GameObject/2D Object/Sprite Mask",
        "GameObject/Effects/Particle System",
        "GameObject/Effects/Particle System Force Field",
        "GameObject/Effects/Trail",
        "GameObject/Effects/Line",
        "GameObject/Light/Directional Light",
        "GameObject/Light/Point Light",
        "GameObject/Light/Spot Light",
        "GameObject/Light/Area Light",
        "GameObject/Light/Reflection Probe",
        "GameObject/Light/Light Probe Group",
        "GameObject/Audio/Audio Source",
        "GameObject/Audio/Audio Reverb Zone",
        "GameObject/Video/Video Player",
        "GameObject/UI/Text - TextMeshPro",
        "GameObject/UI/Image",
        "GameObject/UI/Raw Image",
        "GameObject/UI/Button - TextMeshPro",
        "GameObject/UI/Toggle",
        "GameObject/UI/Slider",
        "GameObject/UI/Scrollbar",
        "GameObject/UI/Dropdown - TextMeshPro",
        "GameObject/UI/Input Field - TextMeshPro",
        "GameObject/UI/Panel",
        "GameObject/UI/Scroll View",
        "GameObject/UI/Canvas",
        "GameObject/UI/Event System",
        "GameObject/UI Toolkit/UI Document",
        "GameObject/Volume/Global Volume",
        "GameObject/Volume/Box Volume",
        "GameObject/Volume/Sphere Volume",
        "GameObject/Volume/Convex Mesh Volume",
        "GameObject/Camera"
    };

    [MenuItem("Tools/Enhanced Hierarchy/Hierarchy Window", false, 31)]
    public static void Open()
    {
        EnhancedHierarchyWindow win = GetWindow<EnhancedHierarchyWindow>("Hierarchy");
        win.minSize = new Vector2(240f, 320f);
        win.Show();
    }

    private void OnEnable()
    {
        wantsMouseMove = true;
        RestoreState();
        Selection.selectionChanged += OnSelectionChanged;
        EditorApplication.hierarchyChanged += OnHierarchyChanged;
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        EditorApplication.update += OnEditorUpdate;
        EditorSceneManager.sceneOpened += OnSceneOpened;
        EditorSceneManager.sceneClosed += OnSceneClosed;
        _rowsDirty = true;
    }

    private void OnDisable()
    {
        SaveState();
        _hoverPreview.Dispose();
        Selection.selectionChanged -= OnSelectionChanged;
        EditorApplication.hierarchyChanged -= OnHierarchyChanged;
        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        EditorApplication.update -= OnEditorUpdate;
        EditorSceneManager.sceneOpened -= OnSceneOpened;
        EditorSceneManager.sceneClosed -= OnSceneClosed;
    }

    private double _lastHoverRotationTick;

    private void OnEditorUpdate()
    {
        if (!_showHoverPreview || _hoveredGo == null)
        {
            return;
        }

        double now = EditorApplication.timeSinceStartup;
        if (_previewPending)
        {
            if (now - _hoverStartTime >= HoverPreviewDelay)
            {
                _previewPending = false;
                _lastHoverRotationTick = now;
                Repaint();
            }

            return;
        }

        if (_hoverPreview.Is3DMeshPreview)
        {
            float deltaTime = Mathf.Clamp((float)(now - _lastHoverRotationTick), 0f, 0.1f);
            _lastHoverRotationTick = now;
            _hoverPreview.AdvanceRotation(deltaTime);
            Repaint();
        }
    }

    private void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode || state == PlayModeStateChange.ExitingPlayMode)
        {
            SaveState();
        }
        else if (state == PlayModeStateChange.EnteredPlayMode || state == PlayModeStateChange.EnteredEditMode)
        {
            _cachedDdolScene = default;
            RestoreState();
            _rowMetaCache.Clear();
            _hoverPreview.Clear();
            _hoveredGo = null;
            _rowsDirty = true;
            Repaint();
        }
    }

    private void OnSceneOpened(Scene scene, OpenSceneMode mode)
    {
        _rowMetaCache.Clear();
        _rowsDirty = true;
        Repaint();
    }

    private void OnSceneClosed(Scene scene)
    {
        _rowMetaCache.Clear();
        _rowsDirty = true;
        Repaint();
    }

    private void OnHierarchyChanged()
    {
        if (_suppressHierarchyChanged)
        {
            return;
        }

        _rowMetaCache.Clear();
        _hoverPreview.Clear();
        _rowsDirty = true;
        Repaint();
    }

    private void OnSelectionChanged()
    {
        GameObject active = Selection.activeGameObject;
        if (!_navigatingHistory && active != null)
        {
            if (_historyIndex < _selectionHistory.Count - 1)
            {
                _selectionHistory.RemoveRange(_historyIndex + 1, _selectionHistory.Count - _historyIndex - 1);
            }
            if (_selectionHistory.Count == 0 || _selectionHistory[_selectionHistory.Count - 1] != active)
            {
                _selectionHistory.Add(active);
                if (_selectionHistory.Count > 40) _selectionHistory.RemoveAt(0);
                _historyIndex = _selectionHistory.Count - 1;
            }
        }
        if (!_isLocked && active != null)
        {
            RevealAndScrollTo(active);
        }
        Repaint();
    }

    private void SaveState()
    {
        _collapsedPaths.Clear();
        foreach (string p in _collapsedPathSet)
        {
            _collapsedPaths.Add(p);
        }

        _collapsedScenes.Clear();
        foreach (string s in _collapsedSceneSet)
        {
            _collapsedScenes.Add(s);
        }

        _bookmarkPaths.Clear();
        foreach (string b in _bookmarkPathSet)
        {
            _bookmarkPaths.Add(b);
        }

        SessionState.SetString(SessionCollapsedKey, string.Join("\n", _collapsedPaths));
        SessionState.SetString(SessionCollapsedScenesKey, string.Join("\n", _collapsedScenes));
        SessionState.SetString(SessionBookmarksKey, string.Join("\n", _bookmarkPaths));
        SessionState.SetString(SessionSearchKey, _search ?? string.Empty);
        SessionState.SetBool(SessionLockedKey, _isLocked);
        SessionState.SetBool(SessionPreviewKey, _showHoverPreview);
        SessionState.SetInt(SessionCategoryKey, (int)_selectedCategory);
        SessionState.SetBool(SessionGroupByCatKey, _groupByCategory);
        SessionState.SetBool(SessionCompIconsKey, _showComponentIcons);
        SessionState.SetBool(SessionCompactRowsKey, _compactRows);
    }

    private void RestoreState()
    {
        _collapsedPathSet.Clear();
        if (_collapsedPaths != null && _collapsedPaths.Count > 0)
        {
            for (int i = 0; i < _collapsedPaths.Count; i++)
            {
                if (!string.IsNullOrEmpty(_collapsedPaths[i])) _collapsedPathSet.Add(_collapsedPaths[i]);
            }
        }
        else
        {
            string saved = SessionState.GetString(SessionCollapsedKey, string.Empty);
            if (!string.IsNullOrEmpty(saved))
            {
                string[] parts = saved.Split('\n');
                for (int i = 0; i < parts.Length; i++)
                {
                    if (!string.IsNullOrEmpty(parts[i])) _collapsedPathSet.Add(parts[i]);
                }
            }
        }

        _collapsedSceneSet.Clear();
        if (_collapsedScenes != null && _collapsedScenes.Count > 0)
        {
            for (int i = 0; i < _collapsedScenes.Count; i++)
            {
                if (!string.IsNullOrEmpty(_collapsedScenes[i])) _collapsedSceneSet.Add(_collapsedScenes[i]);
            }
        }
        else
        {
            string savedScenes = SessionState.GetString(SessionCollapsedScenesKey, string.Empty);
            if (!string.IsNullOrEmpty(savedScenes))
            {
                string[] parts = savedScenes.Split('\n');
                for (int i = 0; i < parts.Length; i++)
                {
                    if (!string.IsNullOrEmpty(parts[i])) _collapsedSceneSet.Add(parts[i]);
                }
            }
        }

        if (string.IsNullOrEmpty(_search))
        {
            _search = SessionState.GetString(SessionSearchKey, string.Empty);
        }
        _isLocked = SessionState.GetBool(SessionLockedKey, _isLocked);
        _showHoverPreview = SessionState.GetBool(SessionPreviewKey, _showHoverPreview);
        _selectedCategory = (ObjectCategory)SessionState.GetInt(SessionCategoryKey, (int)_selectedCategory);
        _groupByCategory = SessionState.GetBool(SessionGroupByCatKey, _groupByCategory);
        _showComponentIcons = SessionState.GetBool(SessionCompIconsKey, _showComponentIcons);
        _compactRows = SessionState.GetBool(SessionCompactRowsKey, _compactRows);

        _bookmarkPathSet.Clear();
        string savedBookmarks = SessionState.GetString(SessionBookmarksKey, string.Empty);
        if (!string.IsNullOrEmpty(savedBookmarks))
        {
            string[] parts = savedBookmarks.Split('\n');
            for (int i = 0; i < parts.Length; i++)
            {
                if (!string.IsNullOrEmpty(parts[i])) _bookmarkPathSet.Add(parts[i]);
            }
        }
    }

    // Unity native tab-bar lock button
    private void ShowButton(Rect position)
    {
        EnsureStyles();
        bool next = GUI.Toggle(position, _isLocked, _lockWindowContent, "IN LockButton");
        if (next != _isLocked)
        {
            _isLocked = next;
            SessionState.SetBool(SessionLockedKey, _isLocked);
        }
    }

    private static void EnsureStyles()
    {
        EnhancedInspectorStyles.EnsureInit();
        if (!_layersCached)
        {
            for (int i = 0; i < 32; i++)
            {
                LayerNames[i] = LayerMask.LayerToName(i);
            }
            _layersCached = true;
        }

        if (_rowLabel != null)
        {
            _rowLabel.normal.textColor = EnhancedInspectorStyles.TextPrimary;
            _rowLabelMuted.normal.textColor = EnhancedInspectorStyles.TextMuted;
            _rowLabelPrefab.normal.textColor = EnhancedInspectorStyles.PrefabText;
            _sceneHeaderLabel.normal.textColor = EnhancedInspectorStyles.TextPrimary;
            _badgeStyle.normal.textColor = EnhancedInspectorStyles.TextMuted;
            return;
        }

        _rowLabel = new GUIStyle(EditorStyles.label)
        {
            fontSize = 11,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(0, 0, 0, 0),
            margin = new RectOffset(0, 0, 0, 0),
            clipping = TextClipping.Clip
        };
        _rowLabel.normal.textColor = EnhancedInspectorStyles.TextPrimary;

        _rowLabelMuted = new GUIStyle(_rowLabel);
        _rowLabelMuted.normal.textColor = EnhancedInspectorStyles.TextMuted;

        _rowLabelPrefab = new GUIStyle(_rowLabel);
        _rowLabelPrefab.normal.textColor = EnhancedInspectorStyles.PrefabText;

        _sceneHeaderLabel = new GUIStyle(_rowLabel)
        {
            fontStyle = FontStyle.Bold
        };
        _sceneHeaderLabel.normal.textColor = EnhancedInspectorStyles.TextPrimary;

        _badgeStyle = new GUIStyle(EditorStyles.miniLabel)
        {
            fontSize = 9,
            alignment = TextAnchor.MiddleRight,
            padding = new RectOffset(0, 0, 0, 0),
            margin = new RectOffset(0, 0, 0, 0),
            clipping = TextClipping.Clip
        };
        _badgeStyle.normal.textColor = EnhancedInspectorStyles.TextMuted;

        _folderIcon = EnhancedInspectorStyles.GetIconSafe("Folder Icon");
        _cameraIcon = EnhancedInspectorStyles.GetIconSafe("Camera Icon", "GameObject Icon");
        _lightIcon = EnhancedInspectorStyles.GetIconSafe("Light Icon", "GameObject Icon");
        _charIcon = EnhancedInspectorStyles.GetIconSafe("cs Script Icon", "GameObject Icon");
        _worldIcon = EnhancedInspectorStyles.GetIconSafe("ParticleSystem Icon", "GameObject Icon");
        _physicsIcon = EnhancedInspectorStyles.GetIconSafe("Rigidbody2D Icon", "GameObject Icon");
        _objectIcon = EnhancedInspectorStyles.GetIconSafe("GameObject Icon");
        _prefabIcon = EnhancedInspectorStyles.GetIconSafe("Prefab Icon", "GameObject Icon");
        _prefabVariantIcon = EnhancedInspectorStyles.GetIconSafe("PrefabVariant Icon", "Prefab Icon");
        _sceneIcon = EnhancedInspectorStyles.GetIconSafe("SceneAsset Icon", "GameObject Icon");
        _eyeIcon = EnhancedInspectorStyles.GetIconSafe("d_SceneViewVisibility", "SceneViewVisibility");
        _lockIcon = EnhancedInspectorStyles.GetIconSafe("InspectorLock", "LockIcon-On");
        _warnIcon = EnhancedInspectorStyles.GetIconSafe("console.warnicon.sml", "console.warnicon");

        _lockWindowContent = new GUIContent(string.Empty, "Lock Hierarchy (stops auto-scroll on selection)");
        _createBtnContent = new GUIContent("+ Create", "Create GameObject or Folder");
        _activeBtnContent = new GUIContent("Active", "Show only active GameObjects");
        _groupBtnContent = new GUIContent("Group", "Group objects by Category");
        _issuesBtnContent = new GUIContent("Issues", "Show GameObjects with missing scripts");
        _expandBtnContent = new GUIContent("Expand", "Expand all");
        _foldBtnContent = new GUIContent("Fold", "Collapse all folders");
    }

    private void OnGUI()
    {
        EnsureStyles();
        EnhancedInspectorStyles.DrawRect(new Rect(0f, 0f, position.width, position.height), EnhancedInspectorStyles.Surface);

        DrawTopBar();
        DrawFilterBar();

        if (_rowsDirty)
        {
            BuildVisibleRows();
            _rowsDirty = false;
        }

        float topOffset = 48f;
        if (_bookmarkPathSet.Count > 0)
        {
            DrawBookmarksBar(topOffset);
            topOffset += 22f;
        }
        bool isIsolated = SceneVisibilityManager.instance.IsCurrentStageIsolated();
        if (isIsolated)
        {
            DrawIsolationBanner(topOffset);
            topOffset += 22f;
        }

        float rowH = CurrentRowHeight;
        Rect listArea = new Rect(0f, topOffset, position.width, Mathf.Max(20f, position.height - topOffset - 22f));
        EnhancedInspectorStyles.DrawRect(listArea, EnhancedInspectorStyles.Surface);

        float contentHeight = _visibleRows.Count * rowH + 8f;
        bool hasVScroll = contentHeight > listArea.height;
        Rect viewRect = new Rect(0f, 0f, listArea.width - (hasVScroll ? 13f : 0f), contentHeight);

        _scroll = GUI.BeginScrollView(listArea, _scroll, viewRect);

        int firstVisible = Mathf.Max(0, Mathf.FloorToInt(_scroll.y / rowH) - 1);
        int lastVisible = Mathf.Min(_visibleRows.Count - 1, Mathf.CeilToInt((_scroll.y + listArea.height) / rowH) + 1);
        bool isFocused = focusedWindow == this;

        for (int i = firstVisible; i <= lastVisible; i++)
        {
            VisibleRow vr = _visibleRows[i];
            if (vr.IsSceneHeader)
            {
                DrawSceneHeaderRow(i, vr, viewRect.width);
            }
            else if (vr.IsCategoryHeader)
            {
                DrawCategoryHeaderRow(i, vr, viewRect.width);
            }
            else if (vr.Go != null)
            {
                DrawRow(i, vr.Go, vr.Depth, viewRect.width, isFocused);
            }
        }

        HandleEmptyAreaDrop(new Rect(0f, _visibleRows.Count * rowH, viewRect.width, Mathf.Max(rowH, listArea.height - _visibleRows.Count * rowH)));
        GUI.EndScrollView();

        Event curEvent = Event.current;
        if (curEvent.type == EventType.MouseMove || curEvent.type == EventType.MouseLeaveWindow)
        {
            GameObject nextHovered = null;
            if (curEvent.type == EventType.MouseMove && listArea.Contains(curEvent.mousePosition) && _renamingTarget == null && DragAndDrop.objectReferences.Length == 0)
            {
                int rowIdx = Mathf.FloorToInt((curEvent.mousePosition.y - listArea.y + _scroll.y) / rowH);
                if (rowIdx >= 0 && rowIdx < _visibleRows.Count && !_visibleRows[rowIdx].IsSceneHeader && !_visibleRows[rowIdx].IsCategoryHeader)
                {
                    nextHovered = _visibleRows[rowIdx].Go;
                }
            }
            _lastMousePos = curEvent.mousePosition;
            if (nextHovered != _hoveredGo)
            {
                bool wasShowing = _hoveredGo != null && !_previewPending;
                _hoveredGo = nextHovered;
                _hoverStartTime = EditorApplication.timeSinceStartup;
                _previewPending = _hoveredGo != null;
                if (wasShowing)
                {
                    Repaint();
                }
            }
        }

        if (curEvent.type == EventType.DragExited)
        {
            _dropRowIndex = -1;
            _dropPosition = DropPosition.None;
        }

        DrawFooter();
        HandleKeyboard();

        if (_showHoverPreview && _hoveredGo != null && _renamingTarget == null && DragAndDrop.objectReferences.Length == 0
            && EditorApplication.timeSinceStartup - _hoverStartTime >= HoverPreviewDelay)
        {
            _hoverPreview.Prepare(_hoveredGo);
            _hoverPreview.DrawNearCursor(new Rect(4f, 26f, position.width - 8f, position.height - 30f), _lastMousePos);
        }
    }

    private void DrawTopBar()
    {
        Rect bar = new Rect(0f, 0f, position.width, 24f);
        EnhancedInspectorStyles.DrawBorderedBox(bar, EnhancedInspectorStyles.SurfaceHeader, EnhancedInspectorStyles.Border);

        if (EnhancedInspectorStyles.DrawFlatButton(new Rect(4f, 2f, 64f, 20f), _createBtnContent))
        {
            ShowCreateOnlyMenu(Selection.activeGameObject);
        }

        using (new EditorGUI.DisabledScope(_historyIndex <= 0))
        {
            if (EnhancedInspectorStyles.DrawFlatButton(new Rect(71f, 2f, 20f, 20f), "<"))
            {
                NavigateHistory(-1);
            }
        }
        using (new EditorGUI.DisabledScope(_historyIndex < 0 || _historyIndex >= _selectionHistory.Count - 1))
        {
            if (EnhancedInspectorStyles.DrawFlatButton(new Rect(93f, 2f, 20f, 20f), ">"))
            {
                NavigateHistory(1);
            }
        }

        Scene activeScene = SceneManager.GetActiveScene();
        string sceneName = string.IsNullOrEmpty(activeScene.name) ? "Untitled" : activeScene.name;
        if (activeScene.isDirty) sceneName += " *";

        float titleX = 118f;
        float rightControlsW = 176f;
        GUI.Label(new Rect(titleX, 0f, Mathf.Max(30f, bar.width - titleX - rightControlsW), bar.height), sceneName, EnhancedInspectorStyles.Meta);

        if (EnhancedInspectorStyles.DrawFlatButton(new Rect(bar.width - 172f, 2f, 52f, 20f), "Preview", _showHoverPreview))
        {
            _showHoverPreview = !_showHoverPreview;
            SessionState.SetBool(SessionPreviewKey, _showHoverPreview);
            if (!_showHoverPreview) _hoverPreview.Clear();
        }

        if (EnhancedInspectorStyles.DrawFlatButton(new Rect(bar.width - 116f, 2f, 44f, 20f), _isLocked ? "Locked" : "Lock", _isLocked))
        {
            _isLocked = !_isLocked;
            SessionState.SetBool(SessionLockedKey, _isLocked);
        }

        if (EnhancedInspectorStyles.DrawFlatButton(new Rect(bar.width - 68f, 2f, 22f, 20f), "?"))
        {
            EnhancedInspectorHelpWindow.Open(0);
        }

        if (EnhancedInspectorStyles.DrawFlatButton(new Rect(bar.width - 44f, 2f, 40f, 20f), "⋯"))
        {
            ShowOptionsMenu();
        }
    }

    private void DrawFilterBar()
    {
        Rect bar = new Rect(0f, 24f, position.width, 24f);
        EnhancedInspectorStyles.DrawBorderedBox(bar, EnhancedInspectorStyles.SurfaceHeader, EnhancedInspectorStyles.Border);

        float rightW = 212f;
        float clearW = string.IsNullOrEmpty(_search) ? 0f : 18f;
        Rect searchRect = new Rect(4f, 26f, Mathf.Max(50f, bar.width - rightW - clearW - 10f), 20f);

        GUI.SetNextControlName("EnhancedHierarchySearch");
        string nextSearch = EnhancedInspectorStyles.DrawSearchField(searchRect, _search, "Search (t:Type, l:Layer, tag:Tag)");
        if (nextSearch != _search)
        {
            _search = nextSearch;
            _rowsDirty = true;
        }

        if (!string.IsNullOrEmpty(_search))
        {
            if (EnhancedInspectorStyles.DrawFlatButton(new Rect(searchRect.xMax + 2f, 26f, 16f, 20f), "x"))
            {
                _search = string.Empty;
                _rowsDirty = true;
                GUI.FocusControl(null);
            }
        }

        float bx = bar.width - rightW + 2f;
        string catLabel = (_selectedCategory == ObjectCategory.All ? "All" : _selectedCategory.ToString()) + " ▾";
        if (EnhancedInspectorStyles.DrawFlatButton(new Rect(bx, 26f, 68f, 20f), catLabel, _selectedCategory != ObjectCategory.All))
        {
            ShowCategoryMenu();
        }
        bx += 70f;
        if (EnhancedInspectorStyles.DrawFlatButton(new Rect(bx, 26f, 44f, 20f), _groupBtnContent, _groupByCategory))
        {
            _groupByCategory = !_groupByCategory;
            _rowsDirty = true;
        }
        bx += 46f;
        if (EnhancedInspectorStyles.DrawFlatButton(new Rect(bx, 26f, 46f, 20f), _activeBtnContent, _onlyActive))
        {
            _onlyActive = !_onlyActive;
            _rowsDirty = true;
        }
        bx += 48f;
        if (EnhancedInspectorStyles.DrawFlatButton(new Rect(bx, 26f, 46f, 20f), _issuesBtnContent, _onlyIssues))
        {
            _onlyIssues = !_onlyIssues;
            _rowsDirty = true;
        }
    }

    private void DrawFooter()
    {
        Rect footer = new Rect(0f, position.height - 22f, position.width, 22f);
        EnhancedInspectorStyles.DrawBorderedBox(footer, EnhancedInspectorStyles.SurfaceHeader, EnhancedInspectorStyles.Border);

        int selCount = Selection.gameObjects.Length;
        string info = $"{_visibleRows.Count} items" + (selCount > 0 ? $"  ·  {selCount} selected" : string.Empty);
        GUI.Label(new Rect(8f, footer.y, footer.width - 180f, footer.height), info, EnhancedInspectorStyles.Meta);

        if (_totalIssuesCount > 0)
        {
            Rect issueRect = new Rect(footer.width - 172f, footer.y + 2f, 64f, 18f);
            EnhancedInspectorStyles.DrawPill(issueRect, $"{_totalIssuesCount} issues", _onlyIssues ? EnhancedInspectorStyles.Accent : EnhancedInspectorStyles.WarnDot);
            if (GUI.Button(issueRect, GUIContent.none, GUIStyle.none))
            {
                _onlyIssues = !_onlyIssues;
                _rowsDirty = true;
            }
        }

        if (EnhancedInspectorStyles.DrawFlatButton(new Rect(footer.width - 104f, footer.y + 1f, 48f, 20f), _expandBtnContent))
        {
            _collapsedPathSet.Clear();
            _collapsedSceneSet.Clear();
            _rowsDirty = true;
        }
        if (EnhancedInspectorStyles.DrawFlatButton(new Rect(footer.width - 52f, footer.y + 1f, 48f, 20f), _foldBtnContent))
        {
            CollapseAllFolders();
            _rowsDirty = true;
        }
    }

    private void BuildVisibleRows()
    {
        _visibleRows.Clear();
        _totalIssuesCount = 0;
        if (_groupByCategory)
        {
            BuildCategoryGroupedRows();
            return;
        }

        int sceneCount = SceneManager.sceneCount;
        bool showSceneHeaders = sceneCount > 1 || Application.isPlaying;

        for (int s = 0; s < sceneCount; s++)
        {
            Scene scene = SceneManager.GetSceneAt(s);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                continue;
            }

            string sceneKey = string.IsNullOrEmpty(scene.path) ? scene.name : scene.path;
            string sceneTitle = (string.IsNullOrEmpty(scene.name) ? "Untitled" : scene.name) + (scene.isDirty ? " *" : string.Empty);

            if (showSceneHeaders)
            {
                _visibleRows.Add(new VisibleRow
                {
                    IsSceneHeader = true,
                    Scene = scene,
                    SceneTitle = sceneTitle
                });
            }

            if (showSceneHeaders && _collapsedSceneSet.Contains(sceneKey))
            {
                continue;
            }

            _rootObjectsBuffer.Clear();
            scene.GetRootGameObjects(_rootObjectsBuffer);
            int baseDepth = showSceneHeaders ? 1 : 0;
            for (int index = 0; index < _rootObjectsBuffer.Count; index++)
            {
                CollectRecursive(_rootObjectsBuffer[index], baseDepth);
            }
        }

        if (Application.isPlaying)
        {
            CollectDontDestroyOnLoad(showSceneHeaders ? 1 : 0);
        }

        RecalculateIssuesCount();
    }

    private void RecalculateIssuesCount()
    {
        _totalIssuesCount = 0;
        for (int index = 0; index < _visibleRows.Count; index++)
        {
            GameObject gameObject = _visibleRows[index].Go;
            if (gameObject != null)
            {
                RowMeta meta = GetRowMeta(gameObject);
                if (meta.MissingScripts > 0)
                {
                    _totalIssuesCount += meta.MissingScripts;
                }
            }
        }
    }

    private void CollectDontDestroyOnLoad(int baseDepth)
    {
        if (!_cachedDdolScene.IsValid())
        {
            GameObject probe = null;
            _suppressHierarchyChanged = true;
            try
            {
                probe = new GameObject("__DDOL_Probe");
                probe.hideFlags = HideFlags.HideAndDontSave;
                DontDestroyOnLoad(probe);
                _cachedDdolScene = probe.scene;
            }
            finally
            {
                if (probe != null)
                {
                    DestroyImmediate(probe);
                }

                _suppressHierarchyChanged = false;
            }
        }

        if (!_cachedDdolScene.IsValid())
        {
            return;
        }

        _rootObjectsBuffer.Clear();
        _cachedDdolScene.GetRootGameObjects(_rootObjectsBuffer);
        if (_rootObjectsBuffer.Count == 0)
        {
            return;
        }

        _visibleRows.Add(new VisibleRow
        {
            IsSceneHeader = true,
            Scene = _cachedDdolScene,
            SceneTitle = "DontDestroyOnLoad",
            IsDontDestroyOnLoad = true
        });

        if (_collapsedSceneSet.Contains("DontDestroyOnLoad"))
        {
            return;
        }

        for (int index = 0; index < _rootObjectsBuffer.Count; index++)
        {
            GameObject rootObject = _rootObjectsBuffer[index];
            if (rootObject != null)
            {
                CollectRecursive(rootObject, baseDepth);
            }
        }
    }

    private bool CollectRecursive(GameObject go, int depth)
    {
        bool filtering = !string.IsNullOrEmpty(_search) || _onlyActive || _selectedCategory != ObjectCategory.All || _onlyIssues;
        bool matchesSelf = MatchesFilters(go);

        if (!filtering)
        {
            _visibleRows.Add(new VisibleRow { Go = go, Depth = depth });
            if (!_collapsedPathSet.Contains(GetStablePath(go)))
            {
                Transform t = go.transform;
                for (int i = 0; i < t.childCount; i++)
                {
                    CollectRecursive(t.GetChild(i).gameObject, depth + 1);
                }
            }
            return true;
        }

        int insertIndex = _visibleRows.Count;
        bool anyChildMatch = false;
        Transform tr = go.transform;
        for (int i = 0; i < tr.childCount; i++)
        {
            if (CollectRecursive(tr.GetChild(i).gameObject, depth + 1))
            {
                anyChildMatch = true;
            }
        }

        if (matchesSelf || anyChildMatch)
        {
            _visibleRows.Insert(insertIndex, new VisibleRow { Go = go, Depth = depth });
            return true;
        }
        return false;
    }

    private bool MatchesFilters(GameObject go)
    {
        if (_onlyActive && !go.activeInHierarchy)
        {
            return false;
        }
        if (_selectedCategory != ObjectCategory.All && GetRowMeta(go).Category != _selectedCategory)
        {
            return false;
        }
        if (_onlyIssues && GetRowMeta(go).MissingScripts == 0)
        {
            return false;
        }
        if (!string.IsNullOrEmpty(_search))
        {
            if (_search.StartsWith("t:", StringComparison.OrdinalIgnoreCase))
            {
                string typeQuery = _search.Substring(2).Trim();
                if (string.IsNullOrEmpty(typeQuery)) return true;
                _componentBuffer.Clear();
                go.GetComponents(_componentBuffer);
                bool matchedType = false;
                for (int i = 0; i < _componentBuffer.Count; i++)
                {
                    Component c = _componentBuffer[i];
                    if (c != null && c.GetType().Name.IndexOf(typeQuery, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        matchedType = true;
                        break;
                    }
                }
                if (!matchedType) return false;
            }
            else if (_search.StartsWith("l:", StringComparison.OrdinalIgnoreCase))
            {
                string layerQuery = _search.Substring(2).Trim();
                if (string.IsNullOrEmpty(layerQuery)) return true;
                string layerName = LayerNames[go.layer] ?? string.Empty;
                if (layerName.IndexOf(layerQuery, StringComparison.OrdinalIgnoreCase) < 0) return false;
            }
            else if (_search.StartsWith("tag:", StringComparison.OrdinalIgnoreCase))
            {
                string tagQuery = _search.Substring(4).Trim();
                if (string.IsNullOrEmpty(tagQuery)) return true;
                if (go.tag.IndexOf(tagQuery, StringComparison.OrdinalIgnoreCase) < 0) return false;
            }
            else if (go.name.IndexOf(_search, StringComparison.OrdinalIgnoreCase) < 0)
            {
                return false;
            }
        }
        return true;
    }

    private void DrawSceneHeaderRow(int index, VisibleRow vr, float width)
    {
        float rowH = CurrentRowHeight;
        Rect row = new Rect(0f, index * rowH, width, rowH);
        string sceneKey = vr.IsDontDestroyOnLoad
            ? "DontDestroyOnLoad"
            : (string.IsNullOrEmpty(vr.Scene.path) ? vr.Scene.name : vr.Scene.path);
        bool collapsed = _collapsedSceneSet.Contains(sceneKey);

        if (Event.current.type == EventType.Repaint)
        {
            EnhancedInspectorStyles.DrawRect(row, EnhancedInspectorStyles.SurfaceHeader);
            EnhancedInspectorStyles.DrawHorizontalLine(new Rect(row.x, row.yMax - 1f, row.width, 1f), EnhancedInspectorStyles.Border);
        }

        Rect arrowRect = new Rect(6f, row.y, 12f, row.height);
        GUI.Label(arrowRect, collapsed ? "▸" : "▾", EnhancedInspectorStyles.Meta);

        if (_sceneIcon != null && _sceneIcon.image != null && Event.current.type == EventType.Repaint)
        {
            GUI.DrawTexture(new Rect(20f, row.y + 2f, 14f, 14f), _sceneIcon.image, ScaleMode.ScaleToFit);
        }

        GUI.Label(new Rect(38f, row.y, width - 46f, row.height), vr.SceneTitle, _sceneHeaderLabel);

        Event e = Event.current;
        if (e.type == EventType.MouseDown && e.button == 0 && row.Contains(e.mousePosition))
        {
            if (collapsed) _collapsedSceneSet.Remove(sceneKey);
            else _collapsedSceneSet.Add(sceneKey);
            _rowsDirty = true;
            e.Use();
        }
        else if (e.type == EventType.ContextClick && row.Contains(e.mousePosition) && !vr.IsDontDestroyOnLoad)
        {
            GenericMenu menu = new GenericMenu();
            Scene targetScene = vr.Scene;
            menu.AddItem(new GUIContent("Save Scene"), false, () => EditorSceneManager.SaveScene(targetScene));
            menu.AddItem(new GUIContent("Set Active Scene"), false, () => SceneManager.SetActiveScene(targetScene));
            menu.AddSeparator(string.Empty);
            menu.AddItem(new GUIContent(collapsed ? "Expand Scene" : "Collapse Scene"), false, () =>
            {
                if (collapsed) _collapsedSceneSet.Remove(sceneKey);
                else _collapsedSceneSet.Add(sceneKey);
                _rowsDirty = true;
            });
            menu.ShowAsContext();
            e.Use();
        }
    }

    private void DrawRow(int index, GameObject go, int depth, float width, bool isFocused)
    {
        float rowH = CurrentRowHeight;
        Rect row = new Rect(0f, index * rowH, width, rowH);
        RowMeta meta = GetRowMeta(go);
        bool isSelected = Selection.Contains(go);
        bool isHovered = row.Contains(Event.current.mousePosition);
        Event e = Event.current;

        if (e.type == EventType.Repaint)
        {
            if (isSelected)
            {
                EnhancedInspectorStyles.DrawRect(row, isFocused ? EnhancedInspectorStyles.SelectionFill : EnhancedInspectorStyles.SelectionUnfocused);
            }
            else if (meta.IsFolder)
            {
                EnhancedInspectorStyles.DrawRect(row, EnhancedInspectorStyles.FolderFill);
                EnhancedInspectorStyles.DrawHorizontalLine(new Rect(row.x, row.yMax - 1f, row.width, 1f), EnhancedInspectorStyles.Border);
            }
            else if ((index & 1) == 1)
            {
                EnhancedInspectorStyles.DrawRect(row, EnhancedInspectorStyles.RowAlt);
            }

            if (!isSelected && isHovered)
            {
                EnhancedInspectorStyles.DrawRect(row, EnhancedInspectorStyles.SurfaceHover);
            }

            if (meta.Category != ObjectCategory.Other)
            {
                EnhancedInspectorStyles.DrawRect(new Rect(row.x, row.y + 2f, 2f, row.height - 4f), meta.CategoryColor);
            }

            if (_dropRowIndex == index)
            {
                if (_dropPosition == DropPosition.Before)
                {
                    EnhancedInspectorStyles.DrawRect(new Rect(row.x, row.y, row.width, 2f), EnhancedInspectorStyles.Accent);
                }
                else if (_dropPosition == DropPosition.After)
                {
                    EnhancedInspectorStyles.DrawRect(new Rect(row.x, row.yMax - 2f, row.width, 2f), EnhancedInspectorStyles.Accent);
                }
                else if (_dropPosition == DropPosition.Inside)
                {
                    EnhancedInspectorStyles.DrawBorderedBox(row, new Color(0f, 0f, 0f, 0f), EnhancedInspectorStyles.Accent);
                }
            }
        }

        float x = 8f + depth * IndentWidth;
        if (depth > 0 && e.type == EventType.Repaint)
        {
            for (int d = 0; d < depth; d++)
            {
                float gx = 8f + d * IndentWidth + 5f;
                EnhancedInspectorStyles.DrawRect(new Rect(gx, row.y, 1f, row.height), new Color(1f, 1f, 1f, 0.06f));
            }
        }

        if (go.transform.childCount > 0)
        {
            Rect arrowRect = new Rect(x, row.y, 12f, row.height);
            string path = GetStablePath(go);
            bool isCollapsed = _collapsedPathSet.Contains(path);
            GUI.Label(arrowRect, isCollapsed ? "▸" : "▾", EnhancedInspectorStyles.Meta);
            if (e.type == EventType.MouseDown && e.button == 0 && arrowRect.Contains(e.mousePosition))
            {
                if (e.alt)
                {
                    SetSubtreeCollapsed(go, !isCollapsed);
                }
                else
                {
                    if (isCollapsed) _collapsedPathSet.Remove(path);
                    else _collapsedPathSet.Add(path);
                }
                _rowsDirty = true;
                e.Use();
                return;
            }
        }
        x += 13f;

        if (meta.Icon != null && meta.Icon.image != null && e.type == EventType.Repaint)
        {
            Color prev = GUI.color;
            GUI.color = go.activeInHierarchy ? Color.white : new Color(1f, 1f, 1f, 0.35f);
            GUI.DrawTexture(new Rect(x, row.y + 2f, 14f, 14f), meta.Icon.image, ScaleMode.ScaleToFit);
            GUI.color = prev;
        }
        x += 17f;

        float rightControlsW = meta.IsPrefabRoot ? 76f : 60f;
        Rect nameRect = new Rect(x, row.y, Mathf.Max(36f, row.width - x - rightControlsW - 4f), row.height);
        if (_renamingTarget == go)
        {
            GUI.SetNextControlName("EnhancedRenameField");
            _renameBuffer = EditorGUI.TextField(new Rect(nameRect.x, row.y + 1f, nameRect.width, 16f), _renameBuffer, EnhancedInspectorStyles.SearchField);
            if (_focusRename)
            {
                EditorGUI.FocusTextInControl("EnhancedRenameField");
                _focusRename = false;
            }
            if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter))
            {
                CommitRename();
                e.Use();
            }
            else if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
            {
                _renamingTarget = null;
                e.Use();
            }
        }
        else
        {
            GUIStyle labelStyle = !go.activeInHierarchy
                ? _rowLabelMuted
                : (meta.IsPrefab ? _rowLabelPrefab : _rowLabel);
            GUI.Label(nameRect, meta.DisplayName, labelStyle);
        }

        // Right-side controls: [Missing!] [Layer/Count] [Prefab >] [Lock] [Eye] [Active]
        float rx = row.xMax - 18f;

        // Active toggle
        Rect toggleRect = new Rect(rx, row.y, 16f, row.height);
        if (e.type == EventType.Repaint)
        {
            Rect dotRect = new Rect(toggleRect.x + 5f, toggleRect.y + (toggleRect.height - 6f) * 0.5f, 6f, 6f);
            EnhancedInspectorStyles.DrawRoundedBox(dotRect, go.activeSelf ? EnhancedInspectorStyles.StatusOk : EnhancedInspectorStyles.Border, new Color(0f, 0f, 0f, 0f), 3);
        }
        if (GUI.Button(toggleRect, GUIContent.none, GUIStyle.none))
        {
            GameObject[] targets = Selection.Contains(go) ? Selection.gameObjects : new[] { go };
            bool nextActive = !go.activeSelf;
            Undo.RecordObjects(targets, nextActive ? "Enable GameObjects" : "Disable GameObjects");
            for (int i = 0; i < targets.Length; i++)
            {
                targets[i].SetActive(nextActive);
            }
            EditorApplication.RepaintHierarchyWindow();
        }
        rx -= 18f;

        // Visibility (Eye) toggle
        bool isHidden = SceneVisibilityManager.instance.IsHidden(go);
        Rect viewRect = new Rect(rx, row.y, 16f, row.height);
        if ((isHidden || isHovered) && _eyeIcon != null && _eyeIcon.image != null && e.type == EventType.Repaint)
        {
            Color prevEye = GUI.color;
            GUI.color = isHidden ? new Color(1f, 1f, 1f, 0.25f) : new Color(1f, 1f, 1f, 0.7f);
            GUI.DrawTexture(new Rect(viewRect.x + 1f, viewRect.y + 2f, 14f, 14f), _eyeIcon.image, ScaleMode.ScaleToFit);
            GUI.color = prevEye;
        }
        if (GUI.Button(viewRect, GUIContent.none, GUIStyle.none))
        {
            bool includeChildren = !e.alt;
            if (isHidden) SceneVisibilityManager.instance.Show(go, includeChildren);
            else SceneVisibilityManager.instance.Hide(go, includeChildren);
            SceneView.RepaintAll();
            Repaint();
        }
        rx -= 18f;

        // Picking Lock toggle
        bool isPickingLocked = SceneVisibilityManager.instance.IsPickingDisabled(go);
        Rect lockRect = new Rect(rx, row.y, 16f, row.height);
        if ((isPickingLocked || isHovered) && _lockIcon != null && _lockIcon.image != null && e.type == EventType.Repaint)
        {
            Color prevLock = GUI.color;
            GUI.color = isPickingLocked ? EnhancedInspectorStyles.Accent : new Color(1f, 1f, 1f, 0.35f);
            GUI.DrawTexture(new Rect(lockRect.x + 2f, lockRect.y + 3f, 12f, 12f), _lockIcon.image, ScaleMode.ScaleToFit);
            GUI.color = prevLock;
        }
        if (GUI.Button(lockRect, GUIContent.none, GUIStyle.none))
        {
            bool includeChildren = !e.alt;
            if (isPickingLocked) SceneVisibilityManager.instance.EnablePicking(go, includeChildren);
            else SceneVisibilityManager.instance.DisablePicking(go, includeChildren);
            SceneView.RepaintAll();
            Repaint();
        }

        // Prefab open button
        if (meta.IsPrefabRoot)
        {
            rx -= 16f;
            Rect prefabBtnRect = new Rect(rx, row.y, 14f, row.height);
            if (GUI.Button(prefabBtnRect, ">", EnhancedInspectorStyles.Meta))
            {
                string assetPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
                if (!string.IsNullOrEmpty(assetPath))
                {
                    PrefabStageUtility.OpenPrefab(assetPath);
                }
            }
        }

        // Missing script warning
        if (meta.MissingScripts > 0 && _warnIcon != null && _warnIcon.image != null && e.type == EventType.Repaint)
        {
            rx -= 16f;
            GUI.DrawTexture(new Rect(rx, row.y + 2f, 14f, 14f), _warnIcon.image, ScaleMode.ScaleToFit);
        }

        // Component mini-icons strip
        if (_showComponentIcons && meta.MiniIcons != null && meta.MiniIcons.Length > 0 && e.type == EventType.Repaint && row.width > 210f)
        {
            for (int m = meta.MiniIcons.Length - 1; m >= 0; m--)
            {
                Texture2D iconTex = meta.MiniIcons[m];
                if (iconTex == null) continue;
                rx -= 14f;
                if (rx < nameRect.x + 24f) break;
                GUI.DrawTexture(new Rect(rx, row.y + (row.height - 12f) * 0.5f, 12f, 12f), iconTex, ScaleMode.ScaleToFit);
            }
        }

        HandleRowEvents(row, index, go);
    }

    private void HandleRowEvents(Rect row, int index, GameObject go)
    {
        Event e = Event.current;
        if (!row.Contains(e.mousePosition))
        {
            return;
        }

        if (e.type == EventType.MouseDown && e.button == 0)
        {
            if (e.clickCount == 2)
            {
                BeginRename(go);
            }
            else if (e.shift && _lastSelectedAnchor != null)
            {
                int a = _visibleRows.FindIndex(r => r.Go == _lastSelectedAnchor);
                int b = index;
                if (a >= 0 && b >= 0)
                {
                    int min = Mathf.Min(a, b);
                    int max = Mathf.Max(a, b);
                    List<UnityEngine.Object> range = new List<UnityEngine.Object>(max - min + 1);
                    for (int i = min; i <= max; i++)
                    {
                        if (_visibleRows[i].Go != null) range.Add(_visibleRows[i].Go);
                    }
                    Selection.objects = range.ToArray();
                }
                else
                {
                    Selection.activeGameObject = go;
                    _lastSelectedAnchor = go;
                }
            }
            else if (e.control || e.command)
            {
                List<UnityEngine.Object> sel = new List<UnityEngine.Object>(Selection.objects);
                if (sel.Contains(go)) sel.Remove(go);
                else sel.Add(go);
                Selection.objects = sel.ToArray();
                _lastSelectedAnchor = go;
            }
            else
            {
                Selection.activeGameObject = go;
                _lastSelectedAnchor = go;
            }
            _dragSource = go;
            e.Use();
        }
        else if (e.type == EventType.MouseDrag && _dragSource != null)
        {
            DragAndDrop.PrepareStartDrag();
            GameObject[] selected = Selection.Contains(_dragSource) ? Selection.gameObjects : new[] { _dragSource };
            UnityEngine.Object[] refs = new UnityEngine.Object[selected.Length];
            for (int i = 0; i < selected.Length; i++) refs[i] = selected[i];
            DragAndDrop.objectReferences = refs;
            DragAndDrop.StartDrag(selected.Length == 1 ? _dragSource.name : $"{selected.Length} objects");
            _dragSource = null;
            e.Use();
        }
        else if (e.type == EventType.DragUpdated || e.type == EventType.DragPerform)
        {
            bool hasValid = false;
            UnityEngine.Object[] refs = DragAndDrop.objectReferences;
            for (int i = 0; i < refs.Length; i++)
            {
                if (refs[i] is GameObject d)
                {
                    bool isSceneObj = d.scene.IsValid();
                    if (!isSceneObj || (d != go && !go.transform.IsChildOf(d.transform)))
                    {
                        hasValid = true;
                        break;
                    }
                }
            }

            if (hasValid)
            {
                float relY = (e.mousePosition.y - row.y) / row.height;
                _dropRowIndex = index;
                _dropPosition = relY < 0.25f ? DropPosition.Before : (relY > 0.75f ? DropPosition.After : DropPosition.Inside);
                DragAndDrop.visualMode = DragAndDropVisualMode.Move;

                if (e.type == EventType.DragPerform)
                {
                    DragAndDrop.AcceptDrag();
                    PerformDrop(refs, go, _dropPosition);
                    _dropRowIndex = -1;
                    _dropPosition = DropPosition.None;
                }
                e.Use();
            }
        }
        else if (e.type == EventType.ContextClick)
        {
            if (!Selection.Contains(go))
            {
                Selection.activeGameObject = go;
                _lastSelectedAnchor = go;
            }
            ShowContextMenu(go);
            e.Use();
        }
    }

    private void PerformDrop(UnityEngine.Object[] refs, GameObject targetGo, DropPosition pos)
    {
        for (int i = 0; i < refs.Length; i++)
        {
            if (!(refs[i] is GameObject d)) continue;

            GameObject obj = d;
            if (!d.scene.IsValid())
            {
                obj = PrefabUtility.InstantiatePrefab(d) as GameObject;
                if (obj == null) continue;
                Undo.RegisterCreatedObjectUndo(obj, "Instantiate Prefab");
            }
            else if (obj == targetGo || targetGo.transform.IsChildOf(obj.transform))
            {
                continue;
            }

            if (pos == DropPosition.Inside)
            {
                Undo.SetTransformParent(obj.transform, targetGo.transform, "Reparent GameObjects");
                _collapsedPathSet.Remove(GetStablePath(targetGo));
            }
            else
            {
                Transform newParent = targetGo.transform.parent;
                if (obj.transform.parent != newParent)
                {
                    Undo.SetTransformParent(obj.transform, newParent, "Reorder GameObjects");
                }
                int targetSibling = targetGo.transform.GetSiblingIndex();
                int desiredIndex = pos == DropPosition.Before ? targetSibling : targetSibling + 1;
                obj.transform.SetSiblingIndex(desiredIndex);
            }
        }
        _rowsDirty = true;
    }

    private void HandleEmptyAreaDrop(Rect rect)
    {
        Event e = Event.current;
        if (!rect.Contains(e.mousePosition))
        {
            return;
        }

        if (e.type == EventType.DragUpdated || e.type == EventType.DragPerform)
        {
            bool anyValid = false;
            for (int i = 0; i < DragAndDrop.objectReferences.Length; i++)
            {
                if (DragAndDrop.objectReferences[i] is GameObject)
                {
                    anyValid = true;
                    break;
                }
            }
            if (anyValid)
            {
                _dropRowIndex = -1;
                _dropPosition = DropPosition.None;
                DragAndDrop.visualMode = DragAndDropVisualMode.Move;
                if (e.type == EventType.DragPerform)
                {
                    DragAndDrop.AcceptDrag();
                    for (int i = 0; i < DragAndDrop.objectReferences.Length; i++)
                    {
                        if (DragAndDrop.objectReferences[i] is GameObject d)
                        {
                            if (!d.scene.IsValid())
                            {
                                GameObject inst = PrefabUtility.InstantiatePrefab(d) as GameObject;
                                if (inst != null) Undo.RegisterCreatedObjectUndo(inst, "Instantiate Prefab");
                            }
                            else
                            {
                                Undo.SetTransformParent(d.transform, null, "Unparent GameObjects");
                            }
                        }
                    }
                    _rowsDirty = true;
                }
                e.Use();
            }
        }
        else if (e.type == EventType.ContextClick)
        {
            ShowContextMenu(null);
            e.Use();
        }
    }

    private static string[] GetStandardCreateMenuPaths()
    {
        if (_cachedCreateMenuPaths != null)
        {
            return _cachedCreateMenuPaths;
        }

        List<string> result = new List<string>(96);
        try
        {
            MethodInfo mi = typeof(Unsupported).GetMethod("GetSubmenus", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (mi != null && mi.Invoke(null, new object[] { "GameObject" }) is string[] raw)
            {
                for (int i = 0; i < raw.Length; i++)
                {
                    string path = raw[i];
                    if (string.IsNullOrEmpty(path) || ExcludedGameObjectMenus.Contains(path))
                    {
                        continue;
                    }
                    result.Add(path);
                }
            }
        }
        catch
        {
            // Fallback below
        }

        _cachedCreateMenuPaths = result.Count > 0 ? result.ToArray() : FallbackCreateMenuPaths;
        return _cachedCreateMenuPaths;
    }

    private void AddStandardCreateItems(GenericMenu menu, GameObject targetGo)
    {
        menu.AddItem(new GUIContent("Create Folder"), false, () => CreateFolder(targetGo));

        string[] paths = GetStandardCreateMenuPaths();
        for (int i = 0; i < paths.Length; i++)
        {
            string fullPath = paths[i];
            string displayPath = fullPath.StartsWith("GameObject/", StringComparison.Ordinal)
                ? fullPath.Substring("GameObject/".Length)
                : fullPath;

            menu.AddItem(new GUIContent(displayPath), false, () =>
            {
                Selection.activeGameObject = targetGo;
                EditorApplication.ExecuteMenuItem(fullPath);
                if (targetGo != null)
                {
                    _collapsedPathSet.Remove(GetStablePath(targetGo));
                }
                _rowsDirty = true;
                Repaint();
            });
        }
    }

    private void ShowCreateOnlyMenu(GameObject targetGo)
    {
        GenericMenu menu = new GenericMenu();
        AddStandardCreateItems(menu, targetGo);
        menu.ShowAsContext();
    }

    private void ShowContextMenu(GameObject targetGo)
    {
        GenericMenu menu = new GenericMenu();
        if (targetGo != null)
        {
            menu.AddItem(new GUIContent("Cut"), false, () =>
            {
                Unsupported.CopyGameObjectsToPasteboard();
                DeleteSelected();
            });
            menu.AddItem(new GUIContent("Copy"), false, () => Unsupported.CopyGameObjectsToPasteboard());
            menu.AddItem(new GUIContent("Paste"), false, () =>
            {
                Unsupported.PasteGameObjectsFromPasteboard();
                _rowsDirty = true;
            });
            menu.AddItem(new GUIContent("Paste As Child"), false, () =>
            {
                Selection.activeGameObject = targetGo;
                Unsupported.PasteGameObjectsFromPasteboard();
                _collapsedPathSet.Remove(GetStablePath(targetGo));
                _rowsDirty = true;
            });

            menu.AddSeparator(string.Empty);
            menu.AddItem(new GUIContent("Rename"), false, () => BeginRename(targetGo));
            menu.AddItem(new GUIContent("Duplicate"), false, DuplicateSelected);
            menu.AddItem(new GUIContent("Delete"), false, DeleteSelected);

            menu.AddSeparator(string.Empty);
            string stablePath = GetStablePath(targetGo);
            bool isBookmarked = _bookmarkPathSet.Contains(stablePath);
            menu.AddItem(new GUIContent(isBookmarked ? "Remove Bookmark" : "Bookmark Object"), false, () => ToggleBookmark(targetGo));

            bool isIsolated = SceneVisibilityManager.instance.IsCurrentStageIsolated();
            menu.AddItem(new GUIContent("Isolate Selected"), false, () =>
            {
                SceneVisibilityManager.instance.Isolate(Selection.gameObjects, true);
                SceneView.RepaintAll();
            });
            if (isIsolated)
            {
                menu.AddItem(new GUIContent("Exit Isolation"), false, () =>
                {
                    SceneVisibilityManager.instance.ExitIsolation();
                    SceneView.RepaintAll();
                });
            }

            menu.AddItem(new GUIContent("Select/Children"), false, () =>
            {
                Transform t = targetGo.transform;
                UnityEngine.Object[] children = new UnityEngine.Object[t.childCount];
                for (int i = 0; i < t.childCount; i++) children[i] = t.GetChild(i).gameObject;
                Selection.objects = children;
            });
            menu.AddItem(new GUIContent("Select/Same Layer"), false, () => SelectByPredicate(g => g.layer == targetGo.layer));
            menu.AddItem(new GUIContent("Select/Same Tag"), false, () => SelectByPredicate(g => g.CompareTag(targetGo.tag)));
            ObjectCategory targetCat = GetRowMeta(targetGo).Category;
            menu.AddItem(new GUIContent("Select/Same Category"), false, () => SelectByPredicate(g => GetRowMeta(g).Category == targetCat));

            menu.AddItem(new GUIContent("Transform/Reset Position"), false, () => ApplyTransformOp(0));
            menu.AddItem(new GUIContent("Transform/Reset Rotation"), false, () => ApplyTransformOp(1));
            menu.AddItem(new GUIContent("Transform/Reset Scale"), false, () => ApplyTransformOp(2));
            menu.AddItem(new GUIContent("Transform/Reset All"), false, () => ApplyTransformOp(3));
            menu.AddItem(new GUIContent("Transform/Copy World Position"), false, () => { _copiedWorldPos = targetGo.transform.position; _hasCopiedWorldPos = true; });
            if (_hasCopiedWorldPos)
            {
                menu.AddItem(new GUIContent("Transform/Paste World Position"), false, () =>
                {
                    Undo.RecordObjects(Selection.transforms, "Paste World Position");
                    foreach (Transform tr in Selection.transforms) tr.position = _copiedWorldPos;
                });
            }
            menu.AddItem(new GUIContent("Transform/Move To Scene View Center"), false, () =>
            {
                if (SceneView.lastActiveSceneView != null)
                {
                    Undo.RecordObjects(Selection.transforms, "Move To Scene View Center");
                    Vector3 pivot = SceneView.lastActiveSceneView.pivot;
                    foreach (Transform tr in Selection.transforms) tr.position = pivot;
                }
            });

            menu.AddItem(new GUIContent("Tree/Expand Subtree"), false, () => { SetSubtreeCollapsed(targetGo, false); _rowsDirty = true; });
            menu.AddItem(new GUIContent("Tree/Collapse Subtree"), false, () => { SetSubtreeCollapsed(targetGo, true); _rowsDirty = true; });
            menu.AddItem(new GUIContent("Tree/Group Under New Parent"), false, () => EditorApplication.ExecuteMenuItem("GameObject/Create Empty Parent"));
            menu.AddItem(new GUIContent("Tree/Unparent to Root"), false, () =>
            {
                foreach (GameObject g in Selection.gameObjects) Undo.SetTransformParent(g.transform, null, "Unparent to Root");
                _rowsDirty = true;
            });
            menu.AddItem(new GUIContent("Tree/Copy Hierarchy Path"), false, () => EditorGUIUtility.systemCopyBuffer = stablePath);

            for (int l = 0; l < 32; l++)
            {
                string lname = LayerNames[l];
                if (string.IsNullOrEmpty(lname)) continue;
                int layerIdx = l;
                menu.AddItem(new GUIContent("Layer/" + lname), targetGo.layer == layerIdx, () =>
                {
                    GameObject[] sel = Selection.gameObjects;
                    Undo.RecordObjects(sel, "Change Layer");
                    for (int i = 0; i < sel.Length; i++) sel[i].layer = layerIdx;
                });
            }

            menu.AddItem(new GUIContent("Focus in Scene View"), false, () =>
            {
                if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.FrameSelected();
            });
            menu.AddItem(new GUIContent(targetGo.activeSelf ? "Disable" : "Enable"), false, () =>
            {
                Undo.RecordObject(targetGo, "Toggle Active");
                targetGo.SetActive(!targetGo.activeSelf);
            });
            bool locked = SceneVisibilityManager.instance.IsPickingDisabled(targetGo);
            menu.AddItem(new GUIContent(locked ? "Unlock Picking" : "Lock Picking"), false, () =>
            {
                if (locked) SceneVisibilityManager.instance.EnablePicking(targetGo, true);
                else SceneVisibilityManager.instance.DisablePicking(targetGo, true);
            });

            if (PrefabUtility.IsPartOfAnyPrefab(targetGo))
            {
                menu.AddItem(new GUIContent("Prefab/Open Prefab Asset"), false, () =>
                {
                    string assetPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(targetGo);
                    if (!string.IsNullOrEmpty(assetPath)) PrefabStageUtility.OpenPrefab(assetPath);
                });
                menu.AddItem(new GUIContent("Prefab/Select Prefab Asset"), false, () =>
                {
                    UnityEngine.Object asset = PrefabUtility.GetCorrespondingObjectFromOriginalSource(targetGo);
                    if (asset != null) EditorGUIUtility.PingObject(asset);
                });
                if (PrefabUtility.IsAnyPrefabInstanceRoot(targetGo))
                {
                    menu.AddItem(new GUIContent("Prefab/Unpack"), false, () =>
                    {
                        PrefabUtility.UnpackPrefabInstance(targetGo, PrefabUnpackMode.OutermostRoot, InteractionMode.UserAction);
                        _rowsDirty = true;
                    });
                    menu.AddItem(new GUIContent("Prefab/Unpack Completely"), false, () =>
                    {
                        PrefabUtility.UnpackPrefabInstance(targetGo, PrefabUnpackMode.Completely, InteractionMode.UserAction);
                        _rowsDirty = true;
                    });
                }
            }

            menu.AddItem(new GUIContent("Folder/Create Folder From Selection"), false, () => EditorApplication.ExecuteMenuItem("GameObject/Create Folder From Selection"));
            if (targetGo.transform.childCount > 1)
            {
                menu.AddItem(new GUIContent("Folder/Sort Children Alphabetically"), false, () => EditorApplication.ExecuteMenuItem("GameObject/Sort Children Alphabetically"));
            }

            menu.AddSeparator(string.Empty);
        }

        AddStandardCreateItems(menu, targetGo);
        menu.ShowAsContext();
    }

    private void HandleKeyboard()
    {
        Event e = Event.current;
        if (e.type != EventType.KeyDown)
        {
            return;
        }

        if ((e.control || e.command) && e.keyCode == KeyCode.F)
        {
            EditorGUI.FocusTextInControl("EnhancedHierarchySearch");
            e.Use();
            return;
        }

        if (e.keyCode == KeyCode.Escape && !string.IsNullOrEmpty(_search))
        {
            _search = string.Empty;
            _rowsDirty = true;
            GUI.FocusControl(null);
            e.Use();
            return;
        }

        if (_renamingTarget != null || GUI.GetNameOfFocusedControl() != string.Empty)
        {
            return;
        }

        if (e.keyCode == KeyCode.F2 && Selection.activeGameObject != null)
        {
            BeginRename(Selection.activeGameObject);
            e.Use();
        }
        else if ((e.keyCode == KeyCode.Delete || e.keyCode == KeyCode.Backspace) && Selection.gameObjects.Length > 0)
        {
            DeleteSelected();
            e.Use();
        }
        else if ((e.control || e.command) && e.keyCode == KeyCode.D && Selection.gameObjects.Length > 0)
        {
            DuplicateSelected();
            e.Use();
        }
        else if (e.keyCode == KeyCode.F && Selection.activeGameObject != null)
        {
            if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.FrameSelected();
            e.Use();
        }
        else if (e.keyCode == KeyCode.B && Selection.activeGameObject != null)
        {
            ToggleBookmark(Selection.activeGameObject);
            e.Use();
        }
        else if (e.shift && e.keyCode == KeyCode.I && Selection.gameObjects.Length > 0)
        {
            if (SceneVisibilityManager.instance.IsCurrentStageIsolated()) SceneVisibilityManager.instance.ExitIsolation();
            else SceneVisibilityManager.instance.Isolate(Selection.gameObjects, true);
            SceneView.RepaintAll();
            e.Use();
        }
        else if (e.alt && (e.keyCode == KeyCode.LeftArrow || e.keyCode == KeyCode.RightArrow))
        {
            NavigateHistory(e.keyCode == KeyCode.LeftArrow ? -1 : 1);
            e.Use();
        }
        else if (e.keyCode == KeyCode.UpArrow || e.keyCode == KeyCode.DownArrow)
        {
            MoveSelection(e.keyCode == KeyCode.UpArrow ? -1 : 1);
            e.Use();
        }
        else if ((e.keyCode == KeyCode.LeftArrow || e.keyCode == KeyCode.RightArrow) && Selection.activeGameObject != null)
        {
            GameObject sel = Selection.activeGameObject;
            string path = GetStablePath(sel);
            if (e.keyCode == KeyCode.LeftArrow)
            {
                if (sel.transform.childCount > 0 && !_collapsedPathSet.Contains(path))
                {
                    _collapsedPathSet.Add(path);
                    _rowsDirty = true;
                }
                else if (sel.transform.parent != null)
                {
                    Selection.activeGameObject = sel.transform.parent.gameObject;
                }
            }
            else if (sel.transform.childCount > 0 && _collapsedPathSet.Contains(path))
            {
                _collapsedPathSet.Remove(path);
                _rowsDirty = true;
            }
            e.Use();
        }
    }

    private void MoveSelection(int delta)
    {
        if (_visibleRows.Count == 0) return;
        int cur = _visibleRows.FindIndex(r => r.Go == Selection.activeGameObject);
        int next = cur < 0 ? 0 : Mathf.Clamp(cur + delta, 0, _visibleRows.Count - 1);
        while (next >= 0 && next < _visibleRows.Count && _visibleRows[next].Go == null)
        {
            next += delta;
        }
        if (next >= 0 && next < _visibleRows.Count && _visibleRows[next].Go != null)
        {
            Selection.activeGameObject = _visibleRows[next].Go;
            _lastSelectedAnchor = _visibleRows[next].Go;
        }
    }

    private static void DuplicateSelected()
    {
        if (Selection.gameObjects == null || Selection.gameObjects.Length == 0)
        {
            return;
        }

        Unsupported.DuplicateGameObjectsUsingPasteboard();
    }

    private static void DeleteSelected()
    {
        GameObject[] objs = Selection.gameObjects;
        for (int i = 0; i < objs.Length; i++)
        {
            if (objs[i] != null) Undo.DestroyObjectImmediate(objs[i]);
        }
    }

    private void BeginRename(GameObject go)
    {
        _renamingTarget = go;
        _renameBuffer = go.name;
        _focusRename = true;
        Repaint();
    }

    private void CommitRename()
    {
        if (_renamingTarget != null && !string.IsNullOrEmpty(_renameBuffer))
        {
            Undo.RecordObject(_renamingTarget, "Rename GameObject");
            _renamingTarget.name = _renameBuffer;
            EditorUtility.SetDirty(_renamingTarget);
            _rowMetaCache.Remove(_renamingTarget.GetEntityId());
        }
        _renamingTarget = null;
        GUI.FocusControl(null);
    }

    private void CreateFolder(GameObject parent = null)
    {
        GameObject folder = new GameObject("[New Folder]");
        Undo.RegisterCreatedObjectUndo(folder, "Create Folder");
        if (parent == null)
        {
            parent = Selection.activeGameObject;
        }

        if (parent != null)
        {
            folder.transform.SetParent(parent.transform, false);
        }

        Selection.activeGameObject = folder;
        _rowsDirty = true;
        BeginRename(folder);
    }

    private void CollapseAllFolders()
    {
        for (int s = 0; s < SceneManager.sceneCount; s++)
        {
            Scene scene = SceneManager.GetSceneAt(s);
            if (!scene.IsValid() || !scene.isLoaded) continue;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (IsFolder(roots[i].name))
                {
                    _collapsedPathSet.Add(GetStablePath(roots[i]));
                }
            }
        }
    }

    private void SetSubtreeCollapsed(GameObject root, bool collapsed)
    {
        string path = GetStablePath(root);
        if (collapsed) _collapsedPathSet.Add(path);
        else _collapsedPathSet.Remove(path);

        Transform t = root.transform;
        for (int i = 0; i < t.childCount; i++)
        {
            if (t.GetChild(i).childCount > 0)
            {
                SetSubtreeCollapsed(t.GetChild(i).gameObject, collapsed);
            }
        }
    }

    private void RevealAndScrollTo(GameObject go)
    {
        Transform p = go.transform.parent;
        bool changed = false;
        while (p != null)
        {
            if (_collapsedPathSet.Remove(GetStablePath(p.gameObject)))
            {
                changed = true;
            }
            p = p.parent;
        }
        if (changed)
        {
            _rowsDirty = true;
            BuildVisibleRows();
        }

        int idx = _visibleRows.FindIndex(r => r.Go == go);
        if (idx >= 0)
        {
            float rowH = CurrentRowHeight;
            float targetY = idx * rowH;
            float viewH = Mathf.Max(20f, position.height - 70f);
            if (targetY < _scroll.y || targetY + rowH > _scroll.y + viewH)
            {
                _scroll.y = Mathf.Max(0f, targetY - viewH * 0.5f);
            }
        }
    }

    private string GetStablePath(GameObject go)
    {
        if (go == null) return string.Empty;
        _pathBuilder.Clear();
        _pathBuilder.Append(go.scene.name).Append(':');
        AppendTransformPath(go.transform);
        return _pathBuilder.ToString();
    }

    private void AppendTransformPath(Transform t)
    {
        if (t.parent != null)
        {
            AppendTransformPath(t.parent);
            _pathBuilder.Append('/');
        }
        _pathBuilder.Append(t.name);
    }

    private RowMeta GetRowMeta(GameObject go)
    {
        EntityId id = go.GetEntityId();
        if (_rowMetaCache.TryGetValue(id, out RowMeta cached))
        {
            return cached;
        }

        bool isFolder = IsFolder(go.name);
        bool isPrefab = PrefabUtility.IsPartOfAnyPrefab(go);
        bool isPrefabRoot = PrefabUtility.IsAnyPrefabInstanceRoot(go);

        int missingCount = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
        if (missingCount > 0) _totalIssuesCount += missingCount;

        RowMeta meta = new RowMeta
        {
            IsFolder = isFolder,
            IsPrefab = isPrefab,
            IsPrefabRoot = isPrefabRoot,
            DisplayName = isFolder ? CleanFolderName(go.name) : go.name,
            Icon = ResolveIconAndCategory(go, isFolder, isPrefab, out ObjectCategory category, out Color categoryColor),
            Category = category,
            CategoryColor = categoryColor,
            MissingScripts = missingCount,
            MiniIcons = ResolveMiniIcons(go, isFolder)
        };
        _rowMetaCache[id] = meta;
        return meta;
    }

    private Texture2D[] ResolveMiniIcons(GameObject go, bool isFolder)
    {
        if (isFolder) return null;
        _componentBuffer.Clear();
        go.GetComponents(_componentBuffer);
        List<Texture2D> list = null;
        for (int i = 0; i < _componentBuffer.Count; i++)
        {
            Component c = _componentBuffer[i];
            if (c == null || c is Transform) continue;
            Type t = c.GetType();
            if (!MiniTypeThumbCache.TryGetValue(t, out Texture2D tex))
            {
                tex = AssetPreview.GetMiniTypeThumbnail(t);
                MiniTypeThumbCache[t] = tex;
            }
            if (tex != null)
            {
                if (list == null) list = new List<Texture2D>(3);
                if (!list.Contains(tex))
                {
                    list.Add(tex);
                    if (list.Count >= 3) break;
                }
            }
        }
        return list != null ? list.ToArray() : null;
    }

    private void DrawBookmarksBar(float y)
    {
        Rect bar = new Rect(0f, y, position.width, 22f);
        EnhancedInspectorStyles.DrawBorderedBox(bar, EnhancedInspectorStyles.SurfaceHeader, EnhancedInspectorStyles.Border);
        float x = 6f;
        string toRemove = null;
        foreach (string path in _bookmarkPathSet)
        {
            int slash = path.LastIndexOf('/');
            int colon = path.IndexOf(':');
            string shortName = slash >= 0 ? path.Substring(slash + 1) : (colon >= 0 ? path.Substring(colon + 1) : path);
            float w = Mathf.Clamp(shortName.Length * 6.5f + 16f, 44f, 110f);
            if (x + w > bar.width - 6f) break;
            Rect chip = new Rect(x, y + 2f, w, 18f);
            if (EnhancedInspectorStyles.DrawFlatButton(chip, shortName, Selection.activeGameObject != null && GetStablePath(Selection.activeGameObject) == path))
            {
                if (Event.current.button == 2)
                {
                    toRemove = path;
                }
                else
                {
                    GameObject found = FindByStablePath(path);
                    if (found != null)
                    {
                        Selection.activeGameObject = found;
                        RevealAndScrollTo(found);
                    }
                    else
                    {
                        toRemove = path;
                    }
                }
            }
            x += w + 4f;
        }
        if (toRemove != null)
        {
            _bookmarkPathSet.Remove(toRemove);
        }
    }

    private void DrawIsolationBanner(float y)
    {
        Rect bar = new Rect(0f, y, position.width, 22f);
        EnhancedInspectorStyles.DrawBorderedBox(bar, EnhancedInspectorStyles.AccentFaint, EnhancedInspectorStyles.Accent);
        GUI.Label(new Rect(8f, y, bar.width - 96f, 22f), "Isolated View Active", EnhancedInspectorStyles.BoldSmall);
        if (EnhancedInspectorStyles.DrawFlatButton(new Rect(bar.width - 84f, y + 2f, 78f, 18f), "Exit Isolate"))
        {
            SceneVisibilityManager.instance.ExitIsolation();
            SceneView.RepaintAll();
        }
    }

    private void ShowOptionsMenu()
    {
        GenericMenu menu = new GenericMenu();
        menu.AddItem(new GUIContent("Component Mini-Icons"), _showComponentIcons, () =>
        {
            _showComponentIcons = !_showComponentIcons;
            SessionState.SetBool(SessionCompIconsKey, _showComponentIcons);
            Repaint();
        });
        menu.AddItem(new GUIContent("Hover Preview"), _showHoverPreview, () =>
        {
            _showHoverPreview = !_showHoverPreview;
            SessionState.SetBool(SessionPreviewKey, _showHoverPreview);
            if (!_showHoverPreview) _hoverPreview.Clear();
        });
        menu.AddItem(new GUIContent("Compact Rows"), _compactRows, () =>
        {
            _compactRows = !_compactRows;
            SessionState.SetBool(SessionCompactRowsKey, _compactRows);
            Repaint();
        });
        menu.AddSeparator(string.Empty);
        menu.AddItem(new GUIContent("Expand All"), false, () => { _collapsedPathSet.Clear(); _collapsedSceneSet.Clear(); _rowsDirty = true; });
        menu.AddItem(new GUIContent("Collapse All Folders"), false, () => { CollapseAllFolders(); _rowsDirty = true; });
        if (_bookmarkPathSet.Count > 0)
        {
            menu.AddItem(new GUIContent("Clear Bookmarks"), false, () => _bookmarkPathSet.Clear());
        }
        menu.ShowAsContext();
    }

    private void NavigateHistory(int delta)
    {
        int next = _historyIndex + delta;
        while (next >= 0 && next < _selectionHistory.Count && _selectionHistory[next] == null)
        {
            next += delta;
        }
        if (next >= 0 && next < _selectionHistory.Count && _selectionHistory[next] != null)
        {
            _historyIndex = next;
            _navigatingHistory = true;
            Selection.activeGameObject = _selectionHistory[next];
            _navigatingHistory = false;
            RevealAndScrollTo(_selectionHistory[next]);
        }
    }

    private void ToggleBookmark(GameObject go)
    {
        string path = GetStablePath(go);
        if (!_bookmarkPathSet.Remove(path))
        {
            _bookmarkPathSet.Add(path);
        }
        Repaint();
    }

    private GameObject FindByStablePath(string stablePath)
    {
        int colon = stablePath.IndexOf(':');
        if (colon < 0) return null;
        string sceneName = stablePath.Substring(0, colon);
        string objPath = stablePath.Substring(colon + 1);
        for (int s = 0; s < SceneManager.sceneCount; s++)
        {
            Scene scene = SceneManager.GetSceneAt(s);
            if (!scene.IsValid() || !scene.isLoaded || scene.name != sceneName) continue;
            string[] parts = objPath.Split('/');
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i].name != parts[0]) continue;
                Transform cur = roots[i].transform;
                for (int p = 1; p < parts.Length && cur != null; p++)
                {
                    cur = cur.Find(parts[p]);
                }
                if (cur != null) return cur.gameObject;
            }
        }
        return null;
    }

    private static void SelectByPredicate(Func<GameObject, bool> predicate)
    {
        List<UnityEngine.Object> matches = new List<UnityEngine.Object>(32);
        for (int s = 0; s < SceneManager.sceneCount; s++)
        {
            Scene scene = SceneManager.GetSceneAt(s);
            if (!scene.IsValid() || !scene.isLoaded) continue;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++) CollectPredicateRecursive(roots[i], predicate, matches);
        }
        Selection.objects = matches.ToArray();
    }

    private static void CollectPredicateRecursive(GameObject go, Func<GameObject, bool> predicate, List<UnityEngine.Object> matches)
    {
        if (predicate(go)) matches.Add(go);
        Transform t = go.transform;
        for (int i = 0; i < t.childCount; i++) CollectPredicateRecursive(t.GetChild(i).gameObject, predicate, matches);
    }

    private static void ApplyTransformOp(int op)
    {
        Transform[] trs = Selection.transforms;
        if (trs == null || trs.Length == 0) return;
        Undo.RecordObjects(trs, "Transform Operation");
        for (int i = 0; i < trs.Length; i++)
        {
            if (op == 0 || op == 3) trs[i].localPosition = Vector3.zero;
            if (op == 1 || op == 3) trs[i].localRotation = Quaternion.identity;
            if (op == 2 || op == 3) trs[i].localScale = Vector3.one;
        }
    }

    private GUIContent ResolveIconAndCategory(GameObject go, bool isFolder, bool isPrefab, out ObjectCategory category, out Color categoryColor)
    {
        if (isFolder)
        {
            category = ObjectCategory.Folders;
            categoryColor = EnhancedInspectorStyles.Accent;
            return _folderIcon;
        }

        _componentBuffer.Clear();
        go.GetComponents(_componentBuffer);

        bool hasAudio = false;
        bool hasUI = false;
        bool hasPhysics = false;
        bool hasVisual = false;
        bool hasScript = false;

        for (int index = 0; index < _componentBuffer.Count; index++)
        {
            Component component = _componentBuffer[index];
            if (component == null)
            {
                continue;
            }

            if (component is Camera)
            {
                category = ObjectCategory.Cameras;
                categoryColor = EnhancedInspectorStyles.StatusOk;
                return _cameraIcon;
            }

            if (component is Light)
            {
                category = ObjectCategory.Lights;
                categoryColor = EnhancedInspectorStyles.WarnDot;
                return _lightIcon;
            }

            if (component is ParticleSystem)
            {
                category = ObjectCategory.VFX;
                categoryColor = new Color32(235, 130, 88, 255);
                return _worldIcon;
            }

            if (component is AudioSource || component is AudioListener)
            {
                hasAudio = true;
            }
            else if (component is Canvas || component is CanvasRenderer)
            {
                hasUI = true;
            }
            else if (component is Rigidbody2D || component is Rigidbody || component is Collider2D || component is Collider)
            {
                hasPhysics = true;
            }
            else if (component is SpriteRenderer || component is MeshRenderer || component is SkinnedMeshRenderer)
            {
                hasVisual = true;
            }
            else if (component is MonoBehaviour)
            {
                hasScript = true;
            }
        }

        if (hasScript)
        {
            category = ObjectCategory.Scripts;
            categoryColor = EnhancedInspectorStyles.Accent;
            return _charIcon;
        }

        if (hasPhysics)
        {
            category = ObjectCategory.Physics;
            categoryColor = new Color32(150, 118, 214, 255);
            return _physicsIcon;
        }
        if (hasVisual)
        {
            category = ObjectCategory.Visuals;
            categoryColor = EnhancedInspectorStyles.Info;
            return isPrefab ? (PrefabUtility.IsPartOfVariantPrefab(go) ? _prefabVariantIcon : _prefabIcon) : _objectIcon;
        }
        if (hasAudio)
        {
            category = ObjectCategory.Audio;
            categoryColor = EnhancedInspectorStyles.WarnDot;
            return _objectIcon;
        }
        if (hasUI)
        {
            category = ObjectCategory.UI;
            categoryColor = EnhancedInspectorStyles.StatusOk;
            return _objectIcon;
        }

        category = ObjectCategory.Other;
        categoryColor = EnhancedInspectorStyles.TextMuted;
        if (isPrefab)
        {
            return PrefabUtility.IsPartOfVariantPrefab(go) ? _prefabVariantIcon : _prefabIcon;
        }
        return _objectIcon;
    }

    private void ShowCategoryMenu()
    {
        Dictionary<ObjectCategory, int> counts = new Dictionary<ObjectCategory, int>(12);
        int total = 0;
        for (int s = 0; s < SceneManager.sceneCount; s++)
        {
            Scene scene = SceneManager.GetSceneAt(s);
            if (!scene.IsValid() || !scene.isLoaded) continue;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                CountCategoriesRecursive(roots[i], counts, ref total);
            }
        }

        GenericMenu menu = new GenericMenu();
        menu.AddItem(new GUIContent($"All ({total})"), _selectedCategory == ObjectCategory.All, () =>
        {
            _selectedCategory = ObjectCategory.All;
            _rowsDirty = true;
        });
        menu.AddSeparator(string.Empty);

        Array values = Enum.GetValues(typeof(ObjectCategory));
        for (int i = 0; i < values.Length; i++)
        {
            ObjectCategory cat = (ObjectCategory)values.GetValue(i);
            if (cat == ObjectCategory.All) continue;
            counts.TryGetValue(cat, out int count);
            menu.AddItem(new GUIContent($"{cat} ({count})"), _selectedCategory == cat, () =>
            {
                _selectedCategory = cat;
                _rowsDirty = true;
            });
        }
        menu.ShowAsContext();
    }

    private void CountCategoriesRecursive(GameObject go, Dictionary<ObjectCategory, int> counts, ref int total)
    {
        total++;
        ObjectCategory cat = GetRowMeta(go).Category;
        counts.TryGetValue(cat, out int c);
        counts[cat] = c + 1;

        Transform t = go.transform;
        for (int i = 0; i < t.childCount; i++)
        {
            CountCategoriesRecursive(t.GetChild(i).gameObject, counts, ref total);
        }
    }

    private void BuildCategoryGroupedRows()
    {
        Dictionary<ObjectCategory, List<GameObject>> buckets = new Dictionary<ObjectCategory, List<GameObject>>(12);
        for (int s = 0; s < SceneManager.sceneCount; s++)
        {
            Scene scene = SceneManager.GetSceneAt(s);
            if (!scene.IsValid() || !scene.isLoaded) continue;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                CollectForCategoryBuckets(roots[i], buckets);
            }
        }

        Array values = Enum.GetValues(typeof(ObjectCategory));
        for (int i = 0; i < values.Length; i++)
        {
            ObjectCategory cat = (ObjectCategory)values.GetValue(i);
            if (cat == ObjectCategory.All) continue;
            if (!buckets.TryGetValue(cat, out List<GameObject> list) || list.Count == 0) continue;

            _visibleRows.Add(new VisibleRow
            {
                IsCategoryHeader = true,
                Category = cat,
                CategoryCount = list.Count
            });

            if (!_collapsedCategories.Contains(cat))
            {
                for (int j = 0; j < list.Count; j++)
                {
                    _visibleRows.Add(new VisibleRow { Go = list[j], Depth = 1 });
                }
            }
        }
    }

    private void CollectForCategoryBuckets(GameObject go, Dictionary<ObjectCategory, List<GameObject>> buckets)
    {
        if (MatchesFilters(go))
        {
            ObjectCategory cat = GetRowMeta(go).Category;
            if (!buckets.TryGetValue(cat, out List<GameObject> list))
            {
                list = new List<GameObject>(16);
                buckets[cat] = list;
            }
            list.Add(go);
        }

        Transform t = go.transform;
        for (int i = 0; i < t.childCount; i++)
        {
            CollectForCategoryBuckets(t.GetChild(i).gameObject, buckets);
        }
    }

    private void DrawCategoryHeaderRow(int index, VisibleRow vr, float width)
    {
        float rowH = CurrentRowHeight;
        Rect row = new Rect(0f, index * rowH, width, rowH);
        bool collapsed = _collapsedCategories.Contains(vr.Category);

        if (Event.current.type == EventType.Repaint)
        {
            EnhancedInspectorStyles.DrawRect(row, EnhancedInspectorStyles.SurfaceHeader);
            EnhancedInspectorStyles.DrawHorizontalLine(new Rect(row.x, row.yMax - 1f, row.width, 1f), EnhancedInspectorStyles.Border);
            EnhancedInspectorStyles.DrawRect(new Rect(row.x, row.y + 2f, 2f, row.height - 4f), GetCategoryColor(vr.Category));
        }

        GUI.Label(new Rect(6f, row.y, 12f, row.height), collapsed ? "▸" : "▾", EnhancedInspectorStyles.Meta);
        GUI.Label(new Rect(20f, row.y, width - 64f, row.height), vr.Category.ToString(), _sceneHeaderLabel);
        EnhancedInspectorStyles.DrawPill(new Rect(row.xMax - 36f, row.y + 2f, 28f, row.height - 4f), vr.CategoryCount.ToString(), GetCategoryColor(vr.Category));

        Event e = Event.current;
        if (e.type == EventType.MouseDown && e.button == 0 && row.Contains(e.mousePosition))
        {
            if (collapsed) _collapsedCategories.Remove(vr.Category);
            else _collapsedCategories.Add(vr.Category);
            _rowsDirty = true;
            e.Use();
        }
        else if (e.type == EventType.ContextClick && row.Contains(e.mousePosition))
        {
            GenericMenu menu = new GenericMenu();
            ObjectCategory cat = vr.Category;
            menu.AddItem(new GUIContent("Select All in Category"), false, () =>
            {
                List<UnityEngine.Object> sel = new List<UnityEngine.Object>();
                for (int i = 0; i < _visibleRows.Count; i++)
                {
                    if (_visibleRows[i].Go != null && GetRowMeta(_visibleRows[i].Go).Category == cat)
                    {
                        sel.Add(_visibleRows[i].Go);
                    }
                }
                Selection.objects = sel.ToArray();
            });
            menu.AddItem(new GUIContent("Expand All Categories"), false, () =>
            {
                _collapsedCategories.Clear();
                _rowsDirty = true;
            });
            menu.AddItem(new GUIContent("Collapse All Categories"), false, () =>
            {
                Array vals = Enum.GetValues(typeof(ObjectCategory));
                for (int i = 0; i < vals.Length; i++) _collapsedCategories.Add((ObjectCategory)vals.GetValue(i));
                _rowsDirty = true;
            });
            menu.ShowAsContext();
            e.Use();
        }
    }

    private static Color GetCategoryColor(ObjectCategory cat)
    {
        switch (cat)
        {
            case ObjectCategory.Folders:
            case ObjectCategory.Scripts: return EnhancedInspectorStyles.Accent;
            case ObjectCategory.VFX: return new Color32(235, 130, 88, 255);
            case ObjectCategory.Visuals: return EnhancedInspectorStyles.Info;
            case ObjectCategory.Lights:
            case ObjectCategory.Audio: return EnhancedInspectorStyles.WarnDot;
            case ObjectCategory.Cameras:
            case ObjectCategory.UI: return EnhancedInspectorStyles.StatusOk;
            case ObjectCategory.Physics: return new Color32(150, 118, 214, 255);
            default: return EnhancedInspectorStyles.TextMuted;
        }
    }

    private static bool IsFolder(string name)
    {
        return !string.IsNullOrEmpty(name) && ((name.StartsWith("[") && name.EndsWith("]")) || name.StartsWith("---"));
    }

    private static string CleanFolderName(string name)
    {
        if (name.StartsWith("[") && name.EndsWith("]") && name.Length > 2)
        {
            return name.Substring(1, name.Length - 2).Trim();
        }
        if (name.StartsWith("---"))
        {
            return name.Trim('-', ' ');
        }
        return name;
    }
}
}
