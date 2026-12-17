using UnityEngine;

public class SnowfallFollower : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform _target;

    [Header("Offset")]
    [SerializeField] private Vector3 _worldOffset = new Vector3(0f, 12f, 0f);

    private void LateUpdate()
    {
        transform.position = _target.position + _worldOffset;
    }
}
