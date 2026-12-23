using System;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;

[Flags]
public enum CellExitMask
{
    None = 0,
    North = 1 << 0,
    East = 1 << 1,
    South = 1 << 2,
    West = 1 << 3
}

public class LoopDungeonGenerator : MonoBehaviour
{
    private static readonly Vector2Int[] CardinalDirs =
    {
        Vector2Int.up,
        Vector2Int.right,
        Vector2Int.down,
        Vector2Int.left
    };

    [Header("Config & Scene References")]
    [SerializeField] private DungeonModeConfig _config;
    [SerializeField] private NavMeshSurface _navMeshSurface;
    [SerializeField] private NavMeshJumpLinkBuilder _jumpLinkBuilder;
    [SerializeField] private WaveController _waveController;
    [SerializeField] private Transform _levelRoot;

    private readonly HashSet<Vector2Int> _occupiedCells = new HashSet<Vector2Int>();
    private readonly List<RoomModule> _spawnedModules = new List<RoomModule>();
    private readonly List<RoomConnector> _branchEndConnectors = new List<RoomConnector>();
    private readonly Dictionary<Vector2Int, CellExitMask> _passageMasks = new Dictionary<Vector2Int, CellExitMask>();

    private System.Random _rng;

    private void Awake()
    {
        _waveController.SetPaused(true);
        GenerateLevel();
    }

    public void GenerateLevel()
    {
        ClearPreviousLevel();

        int seed = _config.Seed != 0 ? _config.Seed : UnityEngine.Random.Range(int.MinValue, int.MaxValue);
        _rng = new System.Random(seed);

        RoomModule hub = SpawnModule(_config.HubPrefab, Vector2Int.zero, 0);
        RegisterOccupiedCells(hub, Vector2Int.zero, 0);

        for (int i = 0; i < hub.Connectors.Length; i++)
        {
            RoomConnector branchEnd = BuildBranch(hub.Connectors[i]);
            if (branchEnd != null)
            {
                _branchEndConnectors.Add(branchEnd);
            }
        }

        ConnectBranchesInLoop();
        SpawnPassageCells();

        for (int i = 0; i < _spawnedModules.Count; i++)
        {
            _spawnedModules[i].SealUnusedConnectors();
        }

        Physics.SyncTransforms();
        _navMeshSurface.BuildNavMesh();
        if (_jumpLinkBuilder != null)
        {
            _jumpLinkBuilder.RebuildLinks();
        }

        _waveController.SetPaused(false);
    }

    private RoomConnector BuildBranch(RoomConnector startConnector)
    {
        RoomConnector currentExit = startConnector;

        for (int step = 0; step < _config.RoomsPerBranch; step++)
        {
            if (!TryPlaceRandomRoomFromPool(currentExit, out RoomModule placedRoom, out RoomConnector nextExit))
            {
                break;
            }

            currentExit = nextExit;
        }

        return currentExit;
    }

    private bool TryPlaceRandomRoomFromPool(
        RoomConnector targetExit,
        out RoomModule placedRoom,
        out RoomConnector nextExit)
    {
        placedRoom = null;
        nextExit = null;

        RoomModule[] pool = _config.RoomPool;
        int startIndex = _rng.Next(0, pool.Length);

        for (int offset = 0; offset < pool.Length; offset++)
        {
            RoomModule prefab = pool[(startIndex + offset) % pool.Length];
            if (!TryFitRoom(prefab, targetExit, out Vector2Int originCell, out int rotationSteps, out int entryIndex))
            {
                continue;
            }

            placedRoom = SpawnModule(prefab, originCell, rotationSteps);
            RegisterOccupiedCells(placedRoom, originCell, rotationSteps);

            RoomConnector entry = placedRoom.Connectors[entryIndex];
            targetExit.MarkConnected();
            entry.MarkConnected();

            nextExit = PickNextExitConnector(placedRoom, entryIndex);
            return true;
        }

        return false;
    }

    private bool TryFitRoom(
        RoomModule prefab,
        RoomConnector targetExit,
        out Vector2Int originCell,
        out int rotationSteps,
        out int entryIndex)
    {
        originCell = Vector2Int.zero;
        rotationSteps = 0;
        entryIndex = -1;

        Vector2Int exitDir = DirectionToGrid(targetExit.transform.forward);
        Vector2Int requiredCell = WorldToGrid(targetExit.transform.position + targetExit.transform.forward * (_config.CellSize * 0.5f));
        Vector2Int requiredEntryDir = -exitDir;

        for (int c = 0; c < prefab.Connectors.Length; c++)
        {
            Transform connTransform = prefab.Connectors[c].transform;
            Vector2Int localEntryDir = DirectionToGrid(connTransform.forward);
            int rot = GetRotationSteps(localEntryDir, requiredEntryDir);
            Vector2Int localEntryCell = WorldToGrid(connTransform.localPosition - connTransform.forward * (_config.CellSize * 0.5f));
            Vector2Int rotatedEntryCell = RotateCell(localEntryCell, rot);
            Vector2Int candidateOrigin = requiredCell - rotatedEntryCell;

            if (CanOccupy(prefab, candidateOrigin, rot))
            {
                originCell = candidateOrigin;
                rotationSteps = rot;
                entryIndex = c;
                return true;
            }
        }

        return false;
    }

    private void ConnectBranchesInLoop()
    {
        int count = _branchEndConnectors.Count;
        if (count < 2)
        {
            return;
        }

        for (int i = 0; i < count; i++)
        {
            RoomConnector from = _branchEndConnectors[i];
            RoomConnector to = _branchEndConnectors[(i + 1) % count];
            TryBuildPassagePath(from, to);
        }
    }

    private void TryBuildPassagePath(RoomConnector from, RoomConnector to)
    {
        Vector2Int startCell = WorldToGrid(from.transform.position + from.transform.forward * (_config.CellSize * 0.5f));
        Vector2Int endCell = WorldToGrid(to.transform.position + to.transform.forward * (_config.CellSize * 0.5f));

        if (!TryFindGridPath(startCell, endCell, out List<Vector2Int> path))
        {
            return;
        }

        from.MarkConnected();
        to.MarkConnected();

        Vector2Int fromDir = DirectionToGrid(from.transform.forward);
        Vector2Int toDir = DirectionToGrid(to.transform.forward);
        AddPassageExit(startCell, -fromDir);
        AddPassageExit(endCell, -toDir);

        for (int i = 0; i < path.Count - 1; i++)
        {
            Vector2Int stepDir = path[i + 1] - path[i];
            AddPassageExit(path[i], stepDir);
            AddPassageExit(path[i + 1], -stepDir);
        }
    }

    private bool TryFindGridPath(Vector2Int start, Vector2Int goal, out List<Vector2Int> path)
    {
        path = null;
        if (_occupiedCells.Contains(start) || _occupiedCells.Contains(goal))
        {
            return false;
        }

        Queue<Vector2Int> queue = new Queue<Vector2Int>();
        Dictionary<Vector2Int, Vector2Int> cameFrom = new Dictionary<Vector2Int, Vector2Int>();
        queue.Enqueue(start);
        cameFrom[start] = start;

        const int maxSearchRadius = 24;
        while (queue.Count > 0)
        {
            Vector2Int current = queue.Dequeue();
            if (current == goal)
            {
                path = ReconstructPath(cameFrom, start, goal);
                return true;
            }

            for (int i = 0; i < CardinalDirs.Length; i++)
            {
                Vector2Int next = current + CardinalDirs[i];
                if (cameFrom.ContainsKey(next) || _occupiedCells.Contains(next))
                {
                    continue;
                }

                if (Mathf.Abs(next.x) > maxSearchRadius || Mathf.Abs(next.y) > maxSearchRadius)
                {
                    continue;
                }

                cameFrom[next] = current;
                queue.Enqueue(next);
            }
        }

        return false;
    }

    private void SpawnPassageCells()
    {
        foreach (KeyValuePair<Vector2Int, CellExitMask> pair in _passageMasks)
        {
            if (TryResolvePassagePrefab(pair.Value, out RoomModule prefab, out int rotSteps))
            {
                RoomModule passage = SpawnModule(prefab, pair.Key, rotSteps);
                for (int i = 0; i < passage.Connectors.Length; i++)
                {
                    passage.Connectors[i].MarkConnected();
                }
            }
        }
    }

    private bool TryResolvePassagePrefab(CellExitMask mask, out RoomModule prefab, out int rotSteps)
    {
        prefab = null;
        rotSteps = 0;

        int exitCount = ((mask & CellExitMask.North) != 0 ? 1 : 0)
            + ((mask & CellExitMask.East) != 0 ? 1 : 0)
            + ((mask & CellExitMask.South) != 0 ? 1 : 0)
            + ((mask & CellExitMask.West) != 0 ? 1 : 0);

        if (exitCount == 4)
        {
            prefab = _config.PassageCrossPrefab;
            return true;
        }

        if (exitCount == 3)
        {
            prefab = _config.PassageTJunctionPrefab;
            for (int r = 0; r < 4; r++)
            {
                CellExitMask missingExit = (CellExitMask)(1 << r);
                if ((mask & missingExit) == 0)
                {
                    rotSteps = (r + 2) % 4;
                    return true;
                }
            }
        }

        if (exitCount == 2)
        {
            if (mask == (CellExitMask.North | CellExitMask.South) || mask == (CellExitMask.East | CellExitMask.West))
            {
                prefab = _config.PassageStraightPrefab;
                rotSteps = mask == (CellExitMask.North | CellExitMask.South) ? 0 : 1;
                return true;
            }

            prefab = _config.PassageCornerPrefab;
            for (int r = 0; r < 4; r++)
            {
                CellExitMask exitA = (CellExitMask)(1 << r);
                CellExitMask exitB = (CellExitMask)(1 << ((r + 1) % 4));
                if ((mask & (exitA | exitB)) == (exitA | exitB))
                {
                    rotSteps = r;
                    return true;
                }
            }
        }

        return false;
    }

    private RoomModule SpawnModule(RoomModule prefab, Vector2Int gridCell, int rotationSteps)
    {
        Vector3 worldPos = new Vector3(gridCell.x * _config.CellSize, 0f, gridCell.y * _config.CellSize);
        Quaternion worldRot = Quaternion.Euler(0f, rotationSteps * 90f, 0f);
        RoomModule instance = Instantiate(prefab, worldPos, worldRot, _levelRoot);
        _spawnedModules.Add(instance);
        return instance;
    }

    private bool CanOccupy(RoomModule prefab, Vector2Int originCell, int rotationSteps)
    {
        Vector2Int[] cells = prefab.OccupiedLocalCells;
        for (int i = 0; i < cells.Length; i++)
        {
            Vector2Int worldCell = originCell + RotateCell(cells[i], rotationSteps);
            if (_occupiedCells.Contains(worldCell))
            {
                return false;
            }
        }

        return true;
    }

    private void RegisterOccupiedCells(RoomModule module, Vector2Int originCell, int rotationSteps)
    {
        Vector2Int[] cells = module.OccupiedLocalCells;
        for (int i = 0; i < cells.Length; i++)
        {
            _occupiedCells.Add(originCell + RotateCell(cells[i], rotationSteps));
        }
    }

    private RoomConnector PickNextExitConnector(RoomModule room, int entryIndex)
    {
        for (int i = 0; i < room.Connectors.Length; i++)
        {
            if (i != entryIndex)
            {
                return room.Connectors[i];
            }
        }

        return null;
    }

    private void AddPassageExit(Vector2Int cell, Vector2Int dir)
    {
        CellExitMask bit = DirectionToExitMask(dir);
        if (_passageMasks.TryGetValue(cell, out CellExitMask existing))
        {
            _passageMasks[cell] = existing | bit;
            return;
        }

        _passageMasks[cell] = bit;
    }

    private List<Vector2Int> ReconstructPath(Dictionary<Vector2Int, Vector2Int> cameFrom, Vector2Int start, Vector2Int goal)
    {
        List<Vector2Int> result = new List<Vector2Int>();
        Vector2Int current = goal;
        while (current != start)
        {
            result.Add(current);
            current = cameFrom[current];
        }

        result.Add(start);
        result.Reverse();
        return result;
    }

    private Vector2Int WorldToGrid(Vector3 pos)
    {
        return new Vector2Int(
            Mathf.RoundToInt(pos.x / _config.CellSize),
            Mathf.RoundToInt(pos.z / _config.CellSize));
    }

    private Vector2Int DirectionToGrid(Vector3 forward)
    {
        if (Mathf.Abs(forward.x) > Mathf.Abs(forward.z))
        {
            return forward.x > 0f ? Vector2Int.right : Vector2Int.left;
        }

        return forward.z > 0f ? Vector2Int.up : Vector2Int.down;
    }

    private CellExitMask DirectionToExitMask(Vector2Int dir)
    {
        if (dir == Vector2Int.up)
        {
            return CellExitMask.North;
        }

        if (dir == Vector2Int.right)
        {
            return CellExitMask.East;
        }

        if (dir == Vector2Int.down)
        {
            return CellExitMask.South;
        }

        return CellExitMask.West;
    }

    private int GetRotationSteps(Vector2Int fromDir, Vector2Int toDir)
    {
        int fromIndex = GetDirIndex(fromDir);
        int toIndex = GetDirIndex(toDir);
        return (toIndex - fromIndex + 4) % 4;
    }

    private int GetDirIndex(Vector2Int dir)
    {
        for (int i = 0; i < CardinalDirs.Length; i++)
        {
            if (CardinalDirs[i] == dir)
            {
                return i;
            }
        }

        return 0;
    }

    private Vector2Int RotateCell(Vector2Int cell, int steps)
    {
        int s = ((steps % 4) + 4) % 4;
        if (s == 1)
        {
            return new Vector2Int(cell.y, -cell.x);
        }

        if (s == 2)
        {
            return new Vector2Int(-cell.x, -cell.y);
        }

        if (s == 3)
        {
            return new Vector2Int(-cell.y, cell.x);
        }

        return cell;
    }

    private void ClearPreviousLevel()
    {
        for (int i = 0; i < _spawnedModules.Count; i++)
        {
            if (_spawnedModules[i] != null)
            {
                Destroy(_spawnedModules[i].gameObject);
            }
        }

        _spawnedModules.Clear();
        _occupiedCells.Clear();
        _branchEndConnectors.Clear();
        _passageMasks.Clear();
    }
}
