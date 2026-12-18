using UnityEngine;
using UnityEngine.AI;

public class ArenaSpawnLocator : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private WaveSystemConfig _config;
    [SerializeField] private Transform _playerTransform;
    [SerializeField] private Collider _hubExclusionZone;

    public bool TryFindSpawnPoint(out Vector3 result)
    {
        Vector3 center = _playerTransform.position;

        for (int i = 0; i < _config.MaxSpawnAttempts; i++)
        {
            float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float radius = UnityEngine.Random.Range(_config.MinSpawnRadius, _config.MaxSpawnRadius);
            Vector3 candidate = center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);

            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, _config.NavMeshSampleDistance, NavMesh.AllAreas))
            {
                if (!IsInsideHub(hit.position))
                {
                    result = hit.position;
                    return true;
                }
            }
        }

        result = Vector3.zero;
        return false;
    }

    private bool IsInsideHub(Vector3 worldPosition)
    {
        if (_hubExclusionZone == null)
        {
            return false;
        }

        Vector3 closest = _hubExclusionZone.ClosestPoint(worldPosition);
        return (closest - worldPosition).sqrMagnitude < 0.0001f;
    }
}
