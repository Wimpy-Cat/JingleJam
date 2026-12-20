using UnityEngine;
using UnityEngine.AI;

public class ArenaSpawnLocator : MonoBehaviour
{
    private const int VisibilityBlockingMask = 51;

    [Header("References")]
    [SerializeField] private WaveSystemConfig _config;
    [SerializeField] private Transform _playerTransform;
    [SerializeField] private Collider _hubExclusionZone;

    [Header("Reachability & Relocation")]
    [SerializeField] private float _playerNavSampleRadius = 3.0f;
    [SerializeField] private float _relocateMinRadius = 8.0f;
    [SerializeField] private float _relocateMaxRadius = 15.0f;
    [SerializeField] private int _relocateMaxAttempts = 18;
    [SerializeField] private float _hiddenViewDotThreshold = 0.35f;

    private NavMeshPath _pathBuffer;

    public bool TryFindSpawnPoint(out Vector3 result)
    {
        return TryFindReachablePoint(
            _config.MinSpawnRadius,
            _config.MaxSpawnRadius,
            _config.MaxSpawnAttempts,
            false,
            Vector3.forward,
            out result);
    }

    public bool TryFindRelocationPoint(Vector3 viewerForward, out Vector3 result)
    {
        return TryFindReachablePoint(
            _relocateMinRadius,
            _relocateMaxRadius,
            _relocateMaxAttempts,
            true,
            viewerForward,
            out result);
    }

    private bool TryFindReachablePoint(
        float minRadius,
        float maxRadius,
        int maxAttempts,
        bool preferHiddenFromView,
        Vector3 viewerForward,
        out Vector3 result)
    {
        result = Vector3.zero;

        if (_pathBuffer == null)
        {
            _pathBuffer = new NavMeshPath();
        }

        Vector3 center = _playerTransform.position;
        if (!NavMesh.SamplePosition(center, out NavMeshHit playerNavHit, _playerNavSampleRadius, NavMesh.AllAreas))
        {
            return false;
        }

        Vector3 flatForward = new Vector3(viewerForward.x, 0f, viewerForward.z);
        if (flatForward.sqrMagnitude > 0.001f)
        {
            flatForward.Normalize();
        }
        else
        {
            flatForward = _playerTransform.forward;
        }

        Vector3 fallbackPoint = Vector3.zero;
        bool hasFallback = false;

        for (int i = 0; i < maxAttempts; i++)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float radius = Random.Range(minRadius, maxRadius);
            Vector3 candidate = center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);

            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, _config.NavMeshSampleDistance, NavMesh.AllAreas))
            {
                continue;
            }

            if (IsInsideHub(hit.position))
            {
                continue;
            }

            if (!IsReachableFrom(playerNavHit.position, hit.position))
            {
                continue;
            }

            if (!preferHiddenFromView || IsHiddenFromViewer(center, flatForward, hit.position))
            {
                result = hit.position;
                return true;
            }

            if (!hasFallback)
            {
                fallbackPoint = hit.position;
                hasFallback = true;
            }
        }

        if (hasFallback)
        {
            result = fallbackPoint;
            return true;
        }

        return false;
    }

    private bool IsReachableFrom(Vector3 start, Vector3 end)
    {
        bool calculated = NavMesh.CalculatePath(start, end, NavMesh.AllAreas, _pathBuffer);
        return calculated && _pathBuffer.status == NavMeshPathStatus.PathComplete;
    }

    private bool IsHiddenFromViewer(Vector3 viewerPos, Vector3 flatForward, Vector3 point)
    {
        Vector3 toPoint = point - viewerPos;
        Vector3 flatToPoint = new Vector3(toPoint.x, 0f, toPoint.z);
        if (flatToPoint.sqrMagnitude > 0.01f)
        {
            float dot = Vector3.Dot(flatForward, flatToPoint.normalized);
            if (dot <= _hiddenViewDotThreshold)
            {
                return true;
            }
        }

        Vector3 eyePos = viewerPos + Vector3.up * 1.4f;
        Vector3 targetPos = point + Vector3.up * 1.0f;
        return Physics.Linecast(eyePos, targetPos, VisibilityBlockingMask, QueryTriggerInteraction.Ignore);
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
