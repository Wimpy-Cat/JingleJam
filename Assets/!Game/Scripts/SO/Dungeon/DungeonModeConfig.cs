using UnityEngine;

[CreateAssetMenu(fileName = "data_dungeon_mode_config", menuName = "Data/Modes/Dungeon Mode Config")]
public class DungeonModeConfig : ScriptableObject
{
    [Header("Grid")]
    [SerializeField] private float _cellSize = 15f;
    [SerializeField] private int _roomsPerBranch = 3;
    [SerializeField] private int _seed;

    [Header("Prefabs")]
    [SerializeField] private RoomModule _hubPrefab;
    [SerializeField] private RoomModule[] _roomPool;
    [SerializeField] private RoomModule _passageStraightPrefab;
    [SerializeField] private RoomModule _passageCornerPrefab;
    [SerializeField] private RoomModule _passageTJunctionPrefab;
    [SerializeField] private RoomModule _passageCrossPrefab;

    public float CellSize => _cellSize;
    public int RoomsPerBranch => _roomsPerBranch;
    public int Seed => _seed;
    public RoomModule HubPrefab => _hubPrefab;
    public RoomModule[] RoomPool => _roomPool;
    public RoomModule PassageStraightPrefab => _passageStraightPrefab;
    public RoomModule PassageCornerPrefab => _passageCornerPrefab;
    public RoomModule PassageTJunctionPrefab => _passageTJunctionPrefab;
    public RoomModule PassageCrossPrefab => _passageCrossPrefab;
}
