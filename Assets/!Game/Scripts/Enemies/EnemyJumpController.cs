using System;
using UnityEngine;
using UnityEngine.AI;

public class EnemyJumpController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private EnemyConfig _config;
    [SerializeField] private NavMeshAgent _navMeshAgent;

    [Header("Surface Detection")]
    [SerializeField] private LayerMask _surfaceMask = ~0;
    [SerializeField] private float _navSampleRadius = 1.25f;
    [SerializeField] private float _ledgeInset = 0.35f;

    private static readonly float[] SearchAngles = { 0f, 30f, -30f, 60f, -60f };

    public static event Action<Vector3, Vector3> AnyJumped;
    public static event Action<Vector3, Vector3> AnyLanded;

    public event Action JumpUpStarted;
    public event Action JumpDownStarted;
    public event Action Landed;

    private readonly RaycastHit[] _hitBuffer = new RaycastHit[4];

    private bool _isJumping;
    private bool _isOffMeshLinkJump;
    private Vector3 _jumpStartPos;
    private Vector3 _jumpEndPos;
    private float _jumpElapsed;
    private float _jumpDuration;
    private float _jumpArcHeight;
    private float _checkTimer;
    private float _cooldownTimer;

    public bool IsJumping => _isJumping;

    public void ResetState()
    {
        _isJumping = false;
        _isOffMeshLinkJump = false;
        _jumpElapsed = 0f;
        _jumpDuration = 0f;
        _cooldownTimer = 0f;
        _checkTimer = UnityEngine.Random.Range(0f, _config.JumpCheckInterval);
        _navMeshAgent.autoTraverseOffMeshLink = false;
    }

    public bool TickJump(Vector3 toTarget, float speedMultiplier, float deltaTime)
    {
        if (_cooldownTimer > 0f)
        {
            _cooldownTimer -= deltaTime;
        }

        if (_isJumping)
        {
            AdvanceJump(deltaTime);
            return true;
        }

        if (!_navMeshAgent.enabled || !_navMeshAgent.isOnNavMesh)
        {
            return false;
        }

        if (_navMeshAgent.isOnOffMeshLink)
        {
            OffMeshLinkData data = _navMeshAgent.currentOffMeshLinkData;
            BeginJump(data.endPos, data.endPos.y > transform.position.y, speedMultiplier, true);
            return true;
        }

        if (_cooldownTimer > 0f)
        {
            return false;
        }

        _checkTimer -= deltaTime;
        if (_checkTimer > 0f)
        {
            return false;
        }

        _checkTimer = _config.JumpCheckInterval;

        if (TryFindDynamicJump(toTarget, out Vector3 landingPoint, out bool isJumpUp))
        {
            BeginJump(landingPoint, isJumpUp, speedMultiplier, false);
            return true;
        }

        return false;
    }

    private bool TryFindDynamicJump(Vector3 toTarget, out Vector3 landingPoint, out bool isJumpUp)
    {
        landingPoint = Vector3.zero;
        isJumpUp = false;

        Vector3 flatToTarget = new Vector3(toTarget.x, 0f, toTarget.z);
        if (flatToTarget.sqrMagnitude < 0.04f)
        {
            return false;
        }

        Vector3 flatDir = flatToTarget.normalized;
        float heightDiff = toTarget.y;
        bool hasPartialPath = _navMeshAgent.pathStatus == NavMeshPathStatus.PathPartial;

        if (heightDiff >= _config.MinVerticalDiff || hasPartialPath)
        {
            for (int i = 0; i < SearchAngles.Length; i++)
            {
                Vector3 probeDir = Quaternion.Euler(0f, SearchAngles[i], 0f) * flatDir;
                if (TryFindJumpUpPoint(probeDir, out landingPoint))
                {
                    isJumpUp = true;
                    return true;
                }
            }
        }

        if (heightDiff <= -_config.MinVerticalDiff)
        {
            for (int i = 0; i < SearchAngles.Length; i++)
            {
                Vector3 probeDir = Quaternion.Euler(0f, SearchAngles[i], 0f) * flatDir;
                if (TryFindDropDownPoint(probeDir, out landingPoint))
                {
                    isJumpUp = false;
                    return true;
                }
            }
        }

        return false;
    }

    private bool TryFindJumpUpPoint(Vector3 flatDir, out Vector3 landingPoint)
    {
        landingPoint = Vector3.zero;

        float maxProbeDist = Mathf.Max(_ledgeInset, _config.JumpProbeDistance);
        const float probeStep = 0.45f;
        float topOriginY = transform.position.y + _config.MaxJumpUpHeight + 0.5f;
        float topRayLength = _config.MaxJumpUpHeight + 1f;

        for (float dist = _ledgeInset; dist <= maxProbeDist + 0.01f; dist += probeStep)
        {
            float clampedDist = Mathf.Min(dist, maxProbeDist);
            Vector3 topProbeOrigin = new Vector3(
                transform.position.x + flatDir.x * clampedDist,
                topOriginY,
                transform.position.z + flatDir.z * clampedDist);

            if (!TryRaycastClosest(topProbeOrigin, Vector3.down, topRayLength, out RaycastHit topHit))
            {
                if (TryFindNavMeshLedgePoint(topProbeOrigin, out landingPoint))
                {
                    return true;
                }

                continue;
            }

            if (topHit.normal.y < 0.7f)
            {
                continue;
            }

            float rise = topHit.point.y - transform.position.y;
            if (rise < _config.MinVerticalDiff || rise > _config.MaxJumpUpHeight)
            {
                continue;
            }

            if (!TrySampleWalkablePoint(topHit.point, out Vector3 candidate))
            {
                continue;
            }

            if (candidate.y - transform.position.y < _config.MinVerticalDiff)
            {
                continue;
            }

            if (HasObstacleAboveEdge(candidate))
            {
                continue;
            }

            landingPoint = candidate;
            return true;
        }

        return false;
    }

    private bool TryFindNavMeshLedgePoint(Vector3 probeOrigin, out Vector3 landingPoint)
    {
        landingPoint = Vector3.zero;
        Vector3 sampleOrigin = new Vector3(probeOrigin.x, transform.position.y + _config.MaxJumpUpHeight * 0.5f, probeOrigin.z);
        if (!NavMesh.SamplePosition(sampleOrigin, out NavMeshHit navHit, _navSampleRadius, NavMesh.AllAreas))
        {
            return false;
        }

        float rise = navHit.position.y - transform.position.y;
        if (rise < _config.MinVerticalDiff || rise > _config.MaxJumpUpHeight)
        {
            return false;
        }

        if (HasObstacleAboveEdge(navHit.position))
        {
            return false;
        }

        landingPoint = navHit.position;
        return true;
    }

    private bool HasObstacleAboveEdge(Vector3 landingPoint)
    {
        float clearanceY = landingPoint.y + 0.35f;
        Vector3 start = new Vector3(transform.position.x, clearanceY, transform.position.z);
        Vector3 end = new Vector3(landingPoint.x, clearanceY, landingPoint.z);
        Vector3 toEnd = end - start;
        float distance = toEnd.magnitude;

        if (distance < 0.05f)
        {
            return false;
        }

        return TryRaycastClosest(start, toEnd / distance, distance, out RaycastHit _);
    }

    private bool TryFindDropDownPoint(Vector3 flatDir, out Vector3 landingPoint)
    {
        landingPoint = Vector3.zero;

        Vector3 clearanceOrigin = transform.position + Vector3.up * 0.8f;
        float baseProbe = _config.JumpProbeDistance;
        float maxProbe = baseProbe + 1.0f;

        if (TryRaycastClosest(clearanceOrigin, flatDir, baseProbe, out RaycastHit _))
        {
            return false;
        }

        for (float dist = baseProbe; dist <= maxProbe + 0.01f; dist += 0.5f)
        {
            if (dist > baseProbe && TryRaycastClosest(clearanceOrigin, flatDir, dist, out RaycastHit _))
            {
                break;
            }

            Vector3 dropOrigin = transform.position + flatDir * dist + Vector3.up * 0.6f;
            if (!TryRaycastClosest(dropOrigin, Vector3.down, _config.MaxDropDownHeight + 1.5f, out RaycastHit dropHit))
            {
                continue;
            }

            if (dropHit.normal.y < 0.7f)
            {
                continue;
            }

            float drop = transform.position.y - dropHit.point.y;
            if (drop < _config.MinVerticalDiff || drop > _config.MaxDropDownHeight)
            {
                continue;
            }

            if (TrySampleWalkablePoint(dropHit.point, out Vector3 candidate))
            {
                if (transform.position.y - candidate.y >= _config.MinVerticalDiff)
                {
                    landingPoint = candidate;
                    return true;
                }
            }
        }

        return false;
    }

    private bool TrySampleWalkablePoint(Vector3 rawPoint, out Vector3 sampledPoint)
    {
        if (NavMesh.SamplePosition(rawPoint, out NavMeshHit navHit, _navSampleRadius, NavMesh.AllAreas))
        {
            if (Mathf.Abs(navHit.position.y - rawPoint.y) <= 1.15f)
            {
                sampledPoint = navHit.position;
                return true;
            }
        }

        sampledPoint = Vector3.zero;
        return false;
    }

    private bool TryRaycastClosest(Vector3 origin, Vector3 direction, float distance, out RaycastHit closestHit)
    {
        int hitCount = Physics.RaycastNonAlloc(
            origin,
            direction,
            _hitBuffer,
            distance,
            _surfaceMask,
            QueryTriggerInteraction.Ignore);

        closestHit = default;
        float closestDistance = float.MaxValue;
        bool found = false;

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit candidate = _hitBuffer[i];
            if (candidate.collider.transform.root == transform.root)
            {
                continue;
            }

            if (candidate.distance < closestDistance)
            {
                closestDistance = candidate.distance;
                closestHit = candidate;
                found = true;
            }
        }

        return found;
    }

    private void BeginJump(Vector3 targetPosition, bool isJumpUp, float speedMultiplier, bool isOffMeshLink)
    {
        _isJumping = true;
        _isOffMeshLinkJump = isOffMeshLink;
        _jumpStartPos = transform.position;
        _jumpEndPos = targetPosition;
        _jumpElapsed = 0f;

        float totalDistance = Vector3.Distance(_jumpStartPos, _jumpEndPos);
        float effectiveSpeed = Mathf.Max(0.5f, _config.JumpSpeed * speedMultiplier);
        _jumpDuration = Mathf.Max(_config.MinJumpDuration, totalDistance / effectiveSpeed);
        bool isFlatVault = Mathf.Abs(_jumpEndPos.y - _jumpStartPos.y) < _config.MinVerticalDiff;
        _jumpArcHeight = (isJumpUp || isFlatVault) ? _config.JumpUpArcHeight : _config.DropDownArcHeight;

        if (!isOffMeshLink)
        {
            _navMeshAgent.enabled = false;
        }

        Vector3 lookDir = new Vector3(_jumpEndPos.x - _jumpStartPos.x, 0f, _jumpEndPos.z - _jumpStartPos.z);
        if (lookDir.sqrMagnitude > 0.01f)
        {
            transform.rotation = Quaternion.LookRotation(lookDir.normalized);
        }

        if (isJumpUp)
        {
            JumpUpStarted?.Invoke();
        }
        else
        {
            JumpDownStarted?.Invoke();
        }

        AnyJumped?.Invoke(_jumpStartPos, transform.forward);
    }

    private void AdvanceJump(float deltaTime)
    {
        _jumpElapsed += deltaTime;
        float t = Mathf.Clamp01(_jumpElapsed / _jumpDuration);

        Vector3 position = Vector3.Lerp(_jumpStartPos, _jumpEndPos, t);
        float heightDelta = _jumpEndPos.y - _jumpStartPos.y;

        float yProgress;
        if (heightDelta > _config.MinVerticalDiff)
        {
            yProgress = 1f - (1f - t) * (1f - t);
        }
        else if (heightDelta < -_config.MinVerticalDiff)
        {
            yProgress = t * t;
        }
        else
        {
            yProgress = t;
        }

        position.y = Mathf.Lerp(_jumpStartPos.y, _jumpEndPos.y, yProgress) + Mathf.Sin(t * Mathf.PI) * _jumpArcHeight;
        transform.position = position;

        if (t >= 1f)
        {
            CompleteJump();
        }
    }

    private void CompleteJump()
    {
        _isJumping = false;
        _cooldownTimer = _config.JumpCooldown;

        if (_isOffMeshLinkJump)
        {
            _navMeshAgent.CompleteOffMeshLink();
            _isOffMeshLinkJump = false;
        }
        else
        {
            _navMeshAgent.enabled = true;
            Vector3 warpTarget = _jumpEndPos;
            if (NavMesh.SamplePosition(_jumpEndPos, out NavMeshHit hit, 1.5f, NavMesh.AllAreas))
            {
                warpTarget = hit.position;
            }

            _navMeshAgent.Warp(warpTarget);
        }

        Landed?.Invoke();
        AnyLanded?.Invoke(_jumpEndPos, transform.forward);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticEvents()
    {
        AnyJumped = null;
        AnyLanded = null;
    }
}
