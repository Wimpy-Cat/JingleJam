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

    [Header("Gift Spawn Validation")]
    [SerializeField] private float _maxGiftStepHeight = 1.8f;
    [SerializeField] private float _playerClearanceRadius = 0.55f;
    [SerializeField] private float _playerClearanceHeight = 1.9f;

    private readonly Vector3[] _cornerBuffer = new Vector3[64];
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

    public bool TryFindSpawnPoint(Vector3 viewerForward, out Vector3 result)
    {
        return TryFindReachablePoint(
            _config.MinSpawnRadius,
            _config.MaxSpawnRadius,
            _config.MaxSpawnAttempts,
            true,
            viewerForward,
            out result);
    }

    public bool TryFindGiftSpawnPoint(out Vector3 result)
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

        for (int i = 0; i < _config.MaxSpawnAttempts; i++)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float radius = Random.Range(_config.MinSpawnRadius, _config.MaxSpawnRadius);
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

            if (!IsPlayerReachablePath(_pathBuffer))
            {
                continue;
            }

            if (!TryGetClearWalkablePoint(hit.position, out Vector3 walkablePoint))
            {
                continue;
            }

            result = walkablePoint;
            return true;
        }

        return false;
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

    private bool IsPlayerReachablePath(NavMeshPath path)
    {
        int cornerCount = path.GetCornersNonAlloc(_cornerBuffer);
        for (int i = 1; i < cornerCount; i++)
        {
            float stepRise = _cornerBuffer[i].y - _cornerBuffer[i - 1].y;
            if (stepRise > _maxGiftStepHeight)
            {
                return false;
            }
        }

        return cornerCount > 0;
    }

    private bool TryGetClearWalkablePoint(Vector3 navPoint, out Vector3 floorPoint)
    {
        floorPoint = navPoint;

        Vector3 rayOrigin = navPoint + Vector3.up * 0.6f;
        if (!Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 2.2f, VisibilityBlockingMask, QueryTriggerInteraction.Ignore))
        {
            return false;
        }

        if (hit.normal.y < 0.7f)
        {
            return false;
        }

        Vector3 bottom = hit.point + Vector3.up * (_playerClearanceRadius + 0.05f);
        Vector3 top = hit.point + Vector3.up * Mathf.Max(_playerClearanceRadius + 0.1f, _playerClearanceHeight - _playerClearanceRadius);
        if (Physics.CheckCapsule(bottom, top, _playerClearanceRadius, VisibilityBlockingMask, QueryTriggerInteraction.Ignore))
        {
            return false;
        }

        floorPoint = hit.point;
        return true;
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
