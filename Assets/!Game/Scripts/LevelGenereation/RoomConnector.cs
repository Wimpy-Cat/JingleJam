using UnityEngine;

public class RoomConnector : MonoBehaviour
{
    [SerializeField] private GameObject _wallPlug;

    public bool IsConnected { get; private set; }

    private void OnDrawGizmos()
    {
        Gizmos.color = IsConnected ? Color.green : Color.cyan;
        Vector3 start = transform.position + Vector3.up * 0.5f;
        Gizmos.DrawSphere(start, 0.3f);
        Gizmos.DrawRay(start, transform.forward * 1.5f);
    }

    public void MarkConnected()
    {
        IsConnected = true;
        if (_wallPlug != null)
        {
            _wallPlug.SetActive(false);
        }
    }

    public void Seal()
    {
        IsConnected = false;
        if (_wallPlug != null)
        {
            _wallPlug.SetActive(true);
        }
    }
}
