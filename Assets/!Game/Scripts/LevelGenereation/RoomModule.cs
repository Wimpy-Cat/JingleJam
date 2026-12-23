using UnityEngine;

public class RoomModule : MonoBehaviour
{
    [SerializeField] private Vector2Int[] _occupiedLocalCells = { Vector2Int.zero };
    [SerializeField] private RoomConnector[] _connectors;

    public Vector2Int[] OccupiedLocalCells => _occupiedLocalCells;
    public RoomConnector[] Connectors => _connectors;

    public void SealUnusedConnectors()
    {
        for (int i = 0; i < _connectors.Length; i++)
        {
            if (!_connectors[i].IsConnected)
            {
                _connectors[i].Seal();
            }
        }
    }
}
