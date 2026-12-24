using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public class RoomPresetBuilderWindow : EditorWindow
{
    private const int GridSize = 7;
    private const float TileSize = 54f;
    private const float TileGap = 4f;

    private static readonly Vector2Int[] SideDirs =
    {
        Vector2Int.up,
        Vector2Int.right,
        Vector2Int.down,
        Vector2Int.left
    };

    private static readonly string[] SideLabels = { "N", "E", "S", "W" };

    private readonly bool[,] _cells = new bool[GridSize, GridSize];
    private readonly bool[,,] _doors = new bool[GridSize, GridSize, 4];

    private RoomModule _targetPrefab;
    private Vector2Int _loadedOriginOffset;

    private string _prefabName = "pf_room_custom_01";
    private string _saveFolder = "Assets/!Game/Prefabs/LevelGen";
    private DungeonModeConfig _config;
    private bool _autoAddToPool = true;

    private float _cellSize = 15f;
    private float _doorWidth = 5f;
    private float _wallHeight = 4f;
    private float _wallThickness = 0.5f;

    private bool _createFloor = true;
    private bool _createRoof;
    private bool _createOuterWalls = true;
    private bool _createHubTrigger;

    private Vector2 _scrollPos;

    [MenuItem("Tools/Loop Mode/Room Preset Builder")]
    public static void OpenWindow()
    {
        RoomPresetBuilderWindow window = GetWindow<RoomPresetBuilderWindow>("Room Preset Builder");
        window.minSize = new Vector2(460f, 740f);
    }

    private void OnEnable()
    {
        if (_config == null)
        {
            _config = AssetDatabase.LoadAssetAtPath<DungeonModeConfig>("Assets/!Game/Data/data_dungeon_mode_config.asset");
            if (_config != null)
            {
                _cellSize = _config.CellSize;
            }
        }

        if (CountActiveCells() == 0)
        {
            ApplyShapePreset_1x1();
        }
    }

    private void OnGUI()
    {
        _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

        DrawExistingPrefabSection();
        EditorGUILayout.Space(6f);
        DrawConfigSection();
        EditorGUILayout.Space(6f);
        DrawShapePresets();
        EditorGUILayout.Space(6f);
        DrawGridEditor();
        EditorGUILayout.Space(8f);
        DrawValidationAndBuild();

        EditorGUILayout.EndScrollView();
    }

    private void DrawExistingPrefabSection()
    {
        EditorGUILayout.LabelField("Edit Existing Prefab (Optional)", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        EditorGUI.BeginChangeCheck();
        _targetPrefab = (RoomModule)EditorGUILayout.ObjectField("Existing Prefab", _targetPrefab, typeof(RoomModule), false);
        bool changed = EditorGUI.EndChangeCheck();

        if (changed && _targetPrefab != null)
        {
            LoadFromPrefab(_targetPrefab);
        }

        using (new EditorGUI.DisabledScope(_targetPrefab == null))
        {
            if (GUILayout.Button("Reload", GUILayout.Width(64f)))
            {
                LoadFromPrefab(_targetPrefab);
            }

            if (GUILayout.Button("Clear", GUILayout.Width(54f)))
            {
                _targetPrefab = null;
                _loadedOriginOffset = Vector2Int.zero;
            }
        }

        EditorGUILayout.EndHorizontal();

        if (_targetPrefab != null)
        {
            EditorGUILayout.HelpBox(
                "Editing existing prefab: updating preserves your custom props/lights/cover inside the prefab and only rebuilds floor, walls, doors, and RoomModule data.",
                MessageType.None);
        }
    }

    private void DrawConfigSection()
    {
        EditorGUILayout.LabelField("Prefab & Dimensions", EditorStyles.boldLabel);
        _prefabName = EditorGUILayout.TextField("Prefab Name", _prefabName);
        _saveFolder = EditorGUILayout.TextField("Save Folder", _saveFolder);

        EditorGUI.BeginChangeCheck();
        _config = (DungeonModeConfig)EditorGUILayout.ObjectField("Dungeon Config", _config, typeof(DungeonModeConfig), false);
        if (EditorGUI.EndChangeCheck() && _config != null)
        {
            _cellSize = _config.CellSize;
        }

        _autoAddToPool = EditorGUILayout.Toggle("Add to Config Room Pool", _autoAddToPool);

        EditorGUILayout.Space(4f);
        _cellSize = Mathf.Max(2f, EditorGUILayout.FloatField("Cell Size (m)", _cellSize));
        _doorWidth = Mathf.Clamp(EditorGUILayout.FloatField("Door Width (m)", _doorWidth), 1f, _cellSize - 1f);
        _wallHeight = Mathf.Max(1f, EditorGUILayout.FloatField("Wall Height (m)", _wallHeight));
        _wallThickness = Mathf.Clamp(EditorGUILayout.FloatField("Wall Thickness (m)", _wallThickness), 0.1f, 2f);

        _createFloor = EditorGUILayout.Toggle("Generate Floor", _createFloor);
        _createOuterWalls = EditorGUILayout.Toggle("Generate Outer Walls", _createOuterWalls);
        _createRoof = EditorGUILayout.Toggle("Generate Roof", _createRoof);
        _createHubTrigger = EditorGUILayout.Toggle("Add Hub Exclusion Trigger", _createHubTrigger);
    }

    private void DrawShapePresets()
    {
        EditorGUILayout.LabelField("Quick Shape Presets", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("1x1"))
        {
            ApplyShapePreset_1x1();
        }
        if (GUILayout.Button("2x1"))
        {
            ApplyShapePreset_2x1();
        }
        if (GUILayout.Button("3x1"))
        {
            ApplyShapePreset_3x1();
        }
        if (GUILayout.Button("2x2"))
        {
            ApplyShapePreset_2x2();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("L-Shape"))
        {
            ApplyShapePreset_L();
        }
        if (GUILayout.Button("T-Shape"))
        {
            ApplyShapePreset_T();
        }
        if (GUILayout.Button("U-Shape"))
        {
            ApplyShapePreset_U();
        }
        if (GUILayout.Button("Cross (+)"))
        {
            ApplyShapePreset_Cross();
        }
        EditorGUILayout.EndHorizontal();
    }

    private void DrawGridEditor()
    {
        EditorGUILayout.LabelField("Room Layout (Click cell to toggle, click N/E/S/W edge for Door/Connector)", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Top = +Z (North), Right = +X (East). Cyan edge = Door + RoomConnector. Brown edge = Solid Wall.", MessageType.Info);

        float totalSize = (GridSize * TileSize) + ((GridSize - 1) * TileGap);
        Rect gridRect = GUILayoutUtility.GetRect(totalSize, totalSize, GUILayout.ExpandWidth(false));
        float startX = (EditorGUIUtility.currentViewWidth - totalSize) * 0.5f;
        if (startX > gridRect.x)
        {
            gridRect.x = startX;
        }

        for (int gy = GridSize - 1; gy >= 0; gy--)
        {
            int visualRow = (GridSize - 1) - gy;
            for (int gx = 0; gx < GridSize; gx++)
            {
                Rect cellRect = new Rect(
                    gridRect.x + (gx * (TileSize + TileGap)),
                    gridRect.y + (visualRow * (TileSize + TileGap)),
                    TileSize,
                    TileSize);

                DrawGridCell(gx, gy, cellRect);
            }
        }
    }

    private void DrawGridCell(int gx, int gy, Rect cellRect)
    {
        bool isActive = _cells[gx, gy];
        Color prevBg = GUI.backgroundColor;

        GUI.backgroundColor = isActive ? new Color(0.25f, 0.65f, 0.55f) : new Color(0.24f, 0.24f, 0.24f);
        GUI.Box(cellRect, GUIContent.none);

        Rect centerBtnRect = new Rect(cellRect.x + 13f, cellRect.y + 13f, cellRect.width - 26f, cellRect.height - 26f);
        if (GUI.Button(centerBtnRect, isActive ? "ON" : ""))
        {
            _cells[gx, gy] = !isActive;
            if (!_cells[gx, gy])
            {
                for (int s = 0; s < 4; s++)
                {
                    _doors[gx, gy, s] = false;
                }
            }
        }

        if (isActive)
        {
            for (int side = 0; side < 4; side++)
            {
                Vector2Int neighbor = new Vector2Int(gx, gy) + SideDirs[side];
                if (IsCellActive(neighbor.x, neighbor.y))
                {
                    _doors[gx, gy, side] = false;
                    continue;
                }

                Rect edgeRect = GetEdgeButtonRect(cellRect, side);
                bool hasDoor = _doors[gx, gy, side];
                GUI.backgroundColor = hasDoor ? new Color(0.2f, 0.85f, 0.95f) : new Color(0.55f, 0.45f, 0.35f);
                if (GUI.Button(edgeRect, SideLabels[side]))
                {
                    _doors[gx, gy, side] = !hasDoor;
                }
            }
        }

        GUI.backgroundColor = prevBg;
    }

    private void DrawValidationAndBuild()
    {
        int activeCount = CountActiveCells();
        int doorCount = CountActiveDoors();
        bool isConnected = AreActiveCellsConnected();

        EditorGUILayout.LabelField($"Cells: {activeCount}   |   Connectors (Doors): {doorCount}");

        if (activeCount == 0)
        {
            EditorGUILayout.HelpBox("Select at least 1 cell.", MessageType.Error);
            return;
        }

        if (!isConnected)
        {
            EditorGUILayout.HelpBox("All active cells must form a single connected shape (no isolated islands).", MessageType.Error);
            return;
        }

        if (doorCount < 2)
        {
            EditorGUILayout.HelpBox("Rooms for the pool normally need at least 2 connectors (entry + exit); 1 connector creates a dead-end.", MessageType.Warning);
        }

        if (_targetPrefab != null)
        {
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Update Existing Prefab", GUILayout.Height(36f)))
            {
                UpdateExistingPrefab();
            }

            if (GUILayout.Button("Save As New Prefab", GUILayout.Height(36f), GUILayout.Width(160f)))
            {
                CreateNewRoomPrefab();
            }

            EditorGUILayout.EndHorizontal();
            return;
        }

        if (GUILayout.Button("Create Room Prefab", GUILayout.Height(36f)))
        {
            CreateNewRoomPrefab();
        }
    }

    private void LoadFromPrefab(RoomModule prefab)
    {
        ClearGrid();
        _loadedOriginOffset = Vector2Int.zero;

        string assetPath = AssetDatabase.GetAssetPath(prefab);
        if (!string.IsNullOrEmpty(assetPath))
        {
            _prefabName = prefab.name;
            string dir = Path.GetDirectoryName(assetPath);
            if (!string.IsNullOrEmpty(dir))
            {
                _saveFolder = dir.Replace("\\", "/");
            }
        }

        Vector2Int[] occupied = prefab.OccupiedLocalCells;
        if (occupied == null || occupied.Length == 0)
        {
            occupied = new[] { Vector2Int.zero };
        }

        Vector2Int gridCenter = new Vector2Int(GridSize / 2, GridSize / 2);
        Vector2Int shift = ComputeFitShift(occupied, gridCenter);
        _loadedOriginOffset = gridCenter + shift;

        for (int i = 0; i < occupied.Length; i++)
        {
            Vector2Int g = _loadedOriginOffset + occupied[i];
            if (IsInBounds(g.x, g.y))
            {
                _cells[g.x, g.y] = true;
            }
        }

        RoomConnector[] connectors = prefab.Connectors;
        if (connectors != null)
        {
            for (int i = 0; i < connectors.Length; i++)
            {
                if (connectors[i] == null)
                {
                    continue;
                }

                Transform t = connectors[i].transform;
                Vector3 ownerCenter = t.localPosition - (t.forward * (_cellSize * 0.5f));
                Vector2Int localCell = new Vector2Int(
                    Mathf.RoundToInt(ownerCenter.x / _cellSize),
                    Mathf.RoundToInt(ownerCenter.z / _cellSize));
                int side = DirectionToSide(t.forward);

                Vector2Int g = _loadedOriginOffset + localCell;
                if (IsInBounds(g.x, g.y))
                {
                    _doors[g.x, g.y, side] = true;
                }
            }
        }

        _createHubTrigger = prefab.transform.Find("trg_hub_zone") != null;
        _createRoof = HasGeneratedChildPrefix(prefab.transform, "roof_");
        _createFloor = HasGeneratedChildPrefix(prefab.transform, "floor");
        _createOuterWalls = HasGeneratedChildPrefix(prefab.transform, "wall_");
        if (!_createFloor && !_createOuterWalls)
        {
            _createFloor = true;
            _createOuterWalls = true;
        }
    }

    private void CreateNewRoomPrefab()
    {
        List<Vector2Int> activeCells = CollectActiveCells();
        Vector2Int originCell = PickOriginCell(activeCells);

        string cleanName = string.IsNullOrWhiteSpace(_prefabName) ? "pf_room_custom_01" : _prefabName.Trim();
        EnsureFolders(_saveFolder);

        GameObject root = new GameObject(cleanName);
        RoomModule module = root.AddComponent<RoomModule>();

        BuildRoomGeometryAndData(root, module, activeCells, originCell);

        string assetPath = $"{_saveFolder.TrimEnd('/')}/{cleanName}.prefab";
        string uniquePath = AssetDatabase.GenerateUniqueAssetPath(assetPath);
        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, uniquePath);
        DestroyImmediate(root);

        FinalizeSavedPrefab(savedPrefab, uniquePath);
    }

    private void UpdateExistingPrefab()
    {
        string assetPath = AssetDatabase.GetAssetPath(_targetPrefab);
        if (string.IsNullOrEmpty(assetPath))
        {
            CreateNewRoomPrefab();
            return;
        }

        List<Vector2Int> activeCells = CollectActiveCells();
        Vector2Int gridCenter = new Vector2Int(GridSize / 2, GridSize / 2);
        Vector2Int originCell = _loadedOriginOffset != Vector2Int.zero ? _loadedOriginOffset : gridCenter;

        GameObject contentsRoot = PrefabUtility.LoadPrefabContents(assetPath);
        RoomModule module = contentsRoot.GetComponent<RoomModule>();
        if (module == null)
        {
            module = contentsRoot.AddComponent<RoomModule>();
        }

        RemoveGeneratedChildren(contentsRoot.transform);
        BuildRoomGeometryAndData(contentsRoot, module, activeCells, originCell);

        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(contentsRoot, assetPath);
        PrefabUtility.UnloadPrefabContents(contentsRoot);

        _targetPrefab = savedPrefab.GetComponent<RoomModule>();
        FinalizeSavedPrefab(savedPrefab, assetPath);
    }

    private void FinalizeSavedPrefab(GameObject savedPrefab, string assetPath)
    {
        RoomModule savedModule = savedPrefab.GetComponent<RoomModule>();
        if (_autoAddToPool && _config != null && savedModule != null)
        {
            AddToConfigPool(_config, savedModule);
        }

        AssetDatabase.SaveAssets();
        EditorGUIUtility.PingObject(savedPrefab);
        Selection.activeObject = savedPrefab;
        Debug.Log($"[RoomPresetBuilder] Saved room prefab: {assetPath}");
    }

    private void BuildRoomGeometryAndData(
        GameObject root,
        RoomModule module,
        List<Vector2Int> activeCells,
        Vector2Int originCell)
    {
        List<Vector2Int> localCells = new List<Vector2Int>(activeCells.Count);
        List<RoomConnector> connectors = new List<RoomConnector>();

        for (int i = 0; i < activeCells.Count; i++)
        {
            Vector2Int gridCell = activeCells[i];
            Vector2Int localCell = gridCell - originCell;
            localCells.Add(localCell);

            Vector3 cellCenter = new Vector3(localCell.x * _cellSize, 0f, localCell.y * _cellSize);

            if (_createFloor)
            {
                CreateBox(root.transform, $"floor_{localCell.x}_{localCell.y}", cellCenter + new Vector3(0f, -0.25f, 0f), Quaternion.identity, new Vector3(_cellSize, 0.5f, _cellSize));
            }

            if (_createRoof)
            {
                CreateBox(root.transform, $"roof_{localCell.x}_{localCell.y}", cellCenter + new Vector3(0f, _wallHeight + 0.25f, 0f), Quaternion.identity, new Vector3(_cellSize, 0.5f, _cellSize));
            }

            for (int side = 0; side < 4; side++)
            {
                Vector2Int neighbor = gridCell + SideDirs[side];
                if (IsCellActive(neighbor.x, neighbor.y))
                {
                    continue;
                }

                if (_doors[gridCell.x, gridCell.y, side])
                {
                    RoomConnector connector = BuildDoorSide(root.transform, cellCenter, localCell, side);
                    connectors.Add(connector);
                }
                else if (_createOuterWalls)
                {
                    BuildSolidSide(root.transform, cellCenter, localCell, side);
                }
            }
        }

        if (_createHubTrigger)
        {
            Bounds combined = CalculateLocalBounds(localCells);
            GameObject hubZone = new GameObject("trg_hub_zone");
            hubZone.transform.SetParent(root.transform, false);
            BoxCollider col = hubZone.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.center = new Vector3(combined.center.x, _wallHeight * 0.5f, combined.center.z);
            col.size = new Vector3(Mathf.Max(1f, combined.size.x - 2f), _wallHeight, Mathf.Max(1f, combined.size.z - 2f));
        }

        SerializedObject moduleSo = new SerializedObject(module);
        SerializedProperty cellsProp = moduleSo.FindProperty("_occupiedLocalCells");
        cellsProp.arraySize = localCells.Count;
        for (int i = 0; i < localCells.Count; i++)
        {
            cellsProp.GetArrayElementAtIndex(i).vector2IntValue = localCells[i];
        }

        SerializedProperty connProp = moduleSo.FindProperty("_connectors");
        connProp.arraySize = connectors.Count;
        for (int i = 0; i < connectors.Count; i++)
        {
            connProp.GetArrayElementAtIndex(i).objectReferenceValue = connectors[i];
        }

        moduleSo.ApplyModifiedPropertiesWithoutUndo();
    }

    private void RemoveGeneratedChildren(Transform root)
    {
        for (int i = root.childCount - 1; i >= 0; i--)
        {
            Transform child = root.GetChild(i);
            if (IsGeneratedChildName(child.name))
            {
                DestroyImmediate(child.gameObject);
            }
        }
    }

    private bool IsGeneratedChildName(string childName)
    {
        return childName == "floor"
            || childName == "trg_hub_zone"
            || childName.StartsWith("floor_")
            || childName.StartsWith("roof_")
            || childName.StartsWith("wall_solid_")
            || childName.StartsWith("wall_seg_")
            || childName.StartsWith("wall_plug_")
            || childName.StartsWith("connector_");
    }

    private bool HasGeneratedChildPrefix(Transform root, string prefix)
    {
        for (int i = 0; i < root.childCount; i++)
        {
            if (root.GetChild(i).name.StartsWith(prefix))
            {
                return true;
            }
        }

        return false;
    }

    private RoomConnector BuildDoorSide(Transform parent, Vector3 cellCenter, Vector2Int localCell, int side)
    {
        float halfCell = _cellSize * 0.5f;
        Vector3 dir = SideToVector(side);
        Quaternion rot = Quaternion.Euler(0f, side * 90f, 0f);
        Vector3 right = rot * Vector3.right;
        Vector3 wallBasePos = cellCenter + (dir * (halfCell - (_wallThickness * 0.5f))) + new Vector3(0f, _wallHeight * 0.5f, 0f);

        GameObject plug = null;
        if (_createOuterWalls)
        {
            float segmentWidth = (_cellSize - _doorWidth) * 0.5f;
            float segmentOffset = (_doorWidth * 0.5f) + (segmentWidth * 0.5f);

            for (int s = -1; s <= 1; s += 2)
            {
                CreateBox(
                    parent,
                    $"wall_seg_{localCell.x}_{localCell.y}_{side}_{s}",
                    wallBasePos + (right * segmentOffset * s),
                    rot,
                    new Vector3(segmentWidth, _wallHeight, _wallThickness));
            }

            plug = CreateBox(
                parent,
                $"wall_plug_{localCell.x}_{localCell.y}_{side}",
                wallBasePos,
                rot,
                new Vector3(_doorWidth, _wallHeight, _wallThickness));
            plug.SetActive(false);
        }

        GameObject connObj = new GameObject($"connector_{localCell.x}_{localCell.y}_{side}");
        connObj.transform.SetParent(parent, false);
        connObj.transform.localPosition = cellCenter + (dir * halfCell);
        connObj.transform.localRotation = rot;

        RoomConnector connector = connObj.AddComponent<RoomConnector>();
        if (plug != null)
        {
            SerializedObject connSo = new SerializedObject(connector);
            connSo.FindProperty("_wallPlug").objectReferenceValue = plug;
            connSo.ApplyModifiedPropertiesWithoutUndo();
        }

        return connector;
    }

    private void BuildSolidSide(Transform parent, Vector3 cellCenter, Vector2Int localCell, int side)
    {
        float halfCell = _cellSize * 0.5f;
        Vector3 dir = SideToVector(side);
        Quaternion rot = Quaternion.Euler(0f, side * 90f, 0f);
        Vector3 pos = cellCenter + (dir * (halfCell - (_wallThickness * 0.5f))) + new Vector3(0f, _wallHeight * 0.5f, 0f);

        CreateBox(
            parent,
            $"wall_solid_{localCell.x}_{localCell.y}_{side}",
            pos,
            rot,
            new Vector3(_cellSize, _wallHeight, _wallThickness));
    }

    private GameObject CreateBox(Transform parent, string objectName, Vector3 localPos, Quaternion localRot, Vector3 scale)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = objectName;
        box.transform.SetParent(parent, false);
        box.transform.localPosition = localPos;
        box.transform.localRotation = localRot;
        box.transform.localScale = scale;
        return box;
    }

    private void AddToConfigPool(DungeonModeConfig config, RoomModule module)
    {
        SerializedObject so = new SerializedObject(config);
        SerializedProperty poolProp = so.FindProperty("_roomPool");

        for (int i = 0; i < poolProp.arraySize; i++)
        {
            if (poolProp.GetArrayElementAtIndex(i).objectReferenceValue == module)
            {
                return;
            }
        }

        int newIndex = poolProp.arraySize;
        poolProp.arraySize = newIndex + 1;
        poolProp.GetArrayElementAtIndex(newIndex).objectReferenceValue = module;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(config);
    }

    private Bounds CalculateLocalBounds(List<Vector2Int> localCells)
    {
        Vector3 firstCenter = new Vector3(localCells[0].x * _cellSize, 0f, localCells[0].y * _cellSize);
        Bounds bounds = new Bounds(firstCenter, new Vector3(_cellSize, _wallHeight, _cellSize));

        for (int i = 1; i < localCells.Count; i++)
        {
            Vector3 center = new Vector3(localCells[i].x * _cellSize, 0f, localCells[i].y * _cellSize);
            bounds.Encapsulate(new Bounds(center, new Vector3(_cellSize, _wallHeight, _cellSize)));
        }

        return bounds;
    }

    private Vector2Int ComputeFitShift(Vector2Int[] occupied, Vector2Int gridCenter)
    {
        int minX = int.MaxValue;
        int maxX = int.MinValue;
        int minY = int.MaxValue;
        int maxY = int.MinValue;

        for (int i = 0; i < occupied.Length; i++)
        {
            if (occupied[i].x < minX)
            {
                minX = occupied[i].x;
            }
            if (occupied[i].x > maxX)
            {
                maxX = occupied[i].x;
            }
            if (occupied[i].y < minY)
            {
                minY = occupied[i].y;
            }
            if (occupied[i].y > maxY)
            {
                maxY = occupied[i].y;
            }
        }

        int shiftX = 0;
        if (gridCenter.x + minX < 0)
        {
            shiftX = -(gridCenter.x + minX);
        }
        else if (gridCenter.x + maxX >= GridSize)
        {
            shiftX = (GridSize - 1) - (gridCenter.x + maxX);
        }

        int shiftY = 0;
        if (gridCenter.y + minY < 0)
        {
            shiftY = -(gridCenter.y + minY);
        }
        else if (gridCenter.y + maxY >= GridSize)
        {
            shiftY = (GridSize - 1) - (gridCenter.y + maxY);
        }

        return new Vector2Int(shiftX, shiftY);
    }

    private Vector2Int PickOriginCell(List<Vector2Int> activeCells)
    {
        Vector2Int gridCenter = new Vector2Int(GridSize / 2, GridSize / 2);
        Vector2Int best = activeCells[0];
        int bestDist = int.MaxValue;

        for (int i = 0; i < activeCells.Count; i++)
        {
            Vector2Int delta = activeCells[i] - gridCenter;
            int dist = (delta.x * delta.x) + (delta.y * delta.y);
            if (dist < bestDist)
            {
                bestDist = dist;
                best = activeCells[i];
            }
        }

        return best;
    }

    private List<Vector2Int> CollectActiveCells()
    {
        List<Vector2Int> list = new List<Vector2Int>();
        for (int gx = 0; gx < GridSize; gx++)
        {
            for (int gy = 0; gy < GridSize; gy++)
            {
                if (_cells[gx, gy])
                {
                    list.Add(new Vector2Int(gx, gy));
                }
            }
        }

        return list;
    }

    private bool AreActiveCellsConnected()
    {
        List<Vector2Int> active = CollectActiveCells();
        if (active.Count <= 1)
        {
            return true;
        }

        HashSet<Vector2Int> visited = new HashSet<Vector2Int>();
        Queue<Vector2Int> queue = new Queue<Vector2Int>();
        queue.Enqueue(active[0]);
        visited.Add(active[0]);

        while (queue.Count > 0)
        {
            Vector2Int current = queue.Dequeue();
            for (int i = 0; i < SideDirs.Length; i++)
            {
                Vector2Int next = current + SideDirs[i];
                if (IsCellActive(next.x, next.y) && visited.Add(next))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return visited.Count == active.Count;
    }

    private int CountActiveCells()
    {
        int count = 0;
        for (int gx = 0; gx < GridSize; gx++)
        {
            for (int gy = 0; gy < GridSize; gy++)
            {
                if (_cells[gx, gy])
                {
                    count++;
                }
            }
        }

        return count;
    }

    private int CountActiveDoors()
    {
        int count = 0;
        for (int gx = 0; gx < GridSize; gx++)
        {
            for (int gy = 0; gy < GridSize; gy++)
            {
                if (!_cells[gx, gy])
                {
                    continue;
                }

                for (int s = 0; s < 4; s++)
                {
                    Vector2Int neighbor = new Vector2Int(gx, gy) + SideDirs[s];
                    if (!IsCellActive(neighbor.x, neighbor.y) && _doors[gx, gy, s])
                    {
                        count++;
                    }
                }
            }
        }

        return count;
    }

    private bool IsInBounds(int gx, int gy)
    {
        return gx >= 0 && gx < GridSize && gy >= 0 && gy < GridSize;
    }

    private bool IsCellActive(int gx, int gy)
    {
        if (!IsInBounds(gx, gy))
        {
            return false;
        }

        return _cells[gx, gy];
    }

    private Rect GetEdgeButtonRect(Rect cellRect, int side)
    {
        if (side == 0)
        {
            return new Rect(cellRect.x + 15f, cellRect.y + 1f, cellRect.width - 30f, 12f);
        }

        if (side == 1)
        {
            return new Rect(cellRect.xMax - 13f, cellRect.y + 15f, 12f, cellRect.height - 30f);
        }

        if (side == 2)
        {
            return new Rect(cellRect.x + 15f, cellRect.yMax - 13f, cellRect.width - 30f, 12f);
        }

        return new Rect(cellRect.x + 1f, cellRect.y + 15f, 12f, cellRect.height - 30f);
    }

    private void ClearGrid()
    {
        for (int gx = 0; gx < GridSize; gx++)
        {
            for (int gy = 0; gy < GridSize; gy++)
            {
                _cells[gx, gy] = false;
                for (int s = 0; s < 4; s++)
                {
                    _doors[gx, gy, s] = false;
                }
            }
        }
    }

    private void ApplyShapePreset_1x1()
    {
        ClearGrid();
        _cells[3, 3] = true;
        _doors[3, 3, 0] = true;
        _doors[3, 3, 2] = true;
        _prefabName = "pf_room_1x1_01";
    }

    private void ApplyShapePreset_2x1()
    {
        ClearGrid();
        _cells[3, 3] = true;
        _cells[3, 4] = true;
        _doors[3, 3, 2] = true;
        _doors[3, 4, 0] = true;
        _prefabName = "pf_room_2x1_01";
    }

    private void ApplyShapePreset_3x1()
    {
        ClearGrid();
        _cells[3, 2] = true;
        _cells[3, 3] = true;
        _cells[3, 4] = true;
        _doors[3, 2, 2] = true;
        _doors[3, 4, 0] = true;
        _doors[3, 3, 1] = true;
        _prefabName = "pf_room_3x1_01";
    }

    private void ApplyShapePreset_2x2()
    {
        ClearGrid();
        _cells[3, 3] = true;
        _cells[4, 3] = true;
        _cells[3, 4] = true;
        _cells[4, 4] = true;
        _doors[3, 3, 2] = true;
        _doors[4, 4, 0] = true;
        _doors[4, 3, 1] = true;
        _doors[3, 4, 3] = true;
        _prefabName = "pf_room_2x2_01";
    }

    private void ApplyShapePreset_L()
    {
        ClearGrid();
        _cells[3, 3] = true;
        _cells[3, 4] = true;
        _cells[4, 3] = true;
        _doors[3, 4, 0] = true;
        _doors[4, 3, 1] = true;
        _prefabName = "pf_room_l_01";
    }

    private void ApplyShapePreset_T()
    {
        ClearGrid();
        _cells[2, 3] = true;
        _cells[3, 3] = true;
        _cells[4, 3] = true;
        _cells[3, 4] = true;
        _doors[2, 3, 3] = true;
        _doors[4, 3, 1] = true;
        _doors[3, 4, 0] = true;
        _prefabName = "pf_room_t_01";
    }

    private void ApplyShapePreset_U()
    {
        ClearGrid();
        _cells[2, 3] = true;
        _cells[3, 3] = true;
        _cells[4, 3] = true;
        _cells[2, 4] = true;
        _cells[4, 4] = true;
        _doors[2, 4, 0] = true;
        _doors[4, 4, 0] = true;
        _doors[3, 3, 2] = true;
        _prefabName = "pf_room_u_01";
    }

    private void ApplyShapePreset_Cross()
    {
        ClearGrid();
        _cells[3, 3] = true;
        _cells[3, 4] = true;
        _cells[4, 3] = true;
        _cells[3, 2] = true;
        _cells[2, 3] = true;
        _doors[3, 4, 0] = true;
        _doors[4, 3, 1] = true;
        _doors[3, 2, 2] = true;
        _doors[2, 3, 3] = true;
        _prefabName = "pf_room_cross_01";
    }

    private int DirectionToSide(Vector3 forward)
    {
        if (Mathf.Abs(forward.x) > Mathf.Abs(forward.z))
        {
            return forward.x > 0f ? 1 : 3;
        }

        return forward.z > 0f ? 0 : 2;
    }

    private Vector3 SideToVector(int side)
    {
        if (side == 0)
        {
            return Vector3.forward;
        }

        if (side == 1)
        {
            return Vector3.right;
        }

        if (side == 2)
        {
            return Vector3.back;
        }

        return Vector3.left;
    }

    private void EnsureFolders(string folderPath)
    {
        string normalized = folderPath.Replace("\\", "/").TrimEnd('/');
        if (AssetDatabase.IsValidFolder(normalized))
        {
            return;
        }

        string[] parts = normalized.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = $"{current}/{parts[i]}";
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }

            current = next;
        }
    }
}
