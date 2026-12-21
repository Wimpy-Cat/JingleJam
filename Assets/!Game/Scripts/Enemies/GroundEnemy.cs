using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class GroundEnemy : EnemyBase
{
    [Header("Ground Navigation")]
    [SerializeField] private NavMeshAgent _navMeshAgent;
    [SerializeField] private EnemyJumpController _jumpController;
    [SerializeField] private EnemyRagdollController _ragdollController;

    private float _pathUpdateTimer;

    protected override void OnEnable()
    {
        base.OnEnable();

        _navMeshAgent.enabled = true;
        _navMeshAgent.isStopped = false;
        _navMeshAgent.autoBraking = true;
        _navMeshAgent.stoppingDistance = _config.StoppingDistance;
        ApplyMovementStats();
        _jumpController.ResetState();

        if (_ragdollController != null)
        {
            _ragdollController.ResetImmediate();
        }

        _pathUpdateTimer = Random.Range(0f, _config.PathUpdateInterval);
    }

    public override void HandleSpawned(Vector3 position)
    {
        base.HandleSpawned(position);

        if (_navMeshAgent.enabled)
        {
            _navMeshAgent.Warp(position);
        }
    }

    public override bool IsNavigationStuck()
    {
        if (_jumpController.IsJumping || IsStaggered)
        {
            return false;
        }

        if (!_navMeshAgent.enabled || !_navMeshAgent.isOnNavMesh)
        {
            return true;
        }

        if (_navMeshAgent.pathStatus == NavMeshPathStatus.PathPartial || _navMeshAgent.pathStatus == NavMeshPathStatus.PathInvalid)
        {
            return true;
        }

        if (Target == null)
        {
            return false;
        }

        Vector3 toTarget = Target.position - transform.position;
        float horizDist = new Vector2(toTarget.x, toTarget.z).magnitude;
        return horizDist > _config.StoppingDistance + 1.5f && _navMeshAgent.velocity.sqrMagnitude < 0.09f;
    }

    public override void Relocate(Vector3 position)
    {
        _jumpController.ResetState();

        if (!_navMeshAgent.enabled)
        {
            _navMeshAgent.enabled = true;
        }

        _navMeshAgent.Warp(position);
        _navMeshAgent.ResetPath();
        _navMeshAgent.isStopped = false;
        _pathUpdateTimer = 0f;
    }

    protected override void TickMovement(Vector3 toTarget, float deltaTime)
    {
        if (_jumpController.TickJump(toTarget, EffectiveMoveSpeedMultiplier, deltaTime))
        {
            return;
        }

        if (!_navMeshAgent.enabled || !_navMeshAgent.isOnNavMesh)
        {
            return;
        }

        if (KnockbackVelocity.sqrMagnitude > 0.01f)
        {
            _navMeshAgent.Move(KnockbackVelocity * deltaTime);
        }

        _pathUpdateTimer -= deltaTime;
        if (_pathUpdateTimer <= 0f)
        {
            _pathUpdateTimer = _config.PathUpdateInterval;
            _navMeshAgent.SetDestination(Target.position);
        }

        bool isOnDifferentHeight = Mathf.Abs(toTarget.y) >= _config.MinVerticalDiff;
        bool shouldApproachEdge = isOnDifferentHeight || _navMeshAgent.pathStatus == NavMeshPathStatus.PathPartial;
        _navMeshAgent.stoppingDistance = shouldApproachEdge ? 0f : _config.StoppingDistance;

        Vector3 horizontalToTarget = new Vector3(toTarget.x, 0f, toTarget.z);
        float stopDistSqr = _config.StoppingDistance * _config.StoppingDistance;
        if (!shouldApproachEdge && horizontalToTarget.sqrMagnitude <= stopDistSqr)
        {
            _navMeshAgent.velocity = Vector3.MoveTowards(
                _navMeshAgent.velocity,
                Vector3.zero,
                _config.BrakingDeceleration * EffectiveMoveSpeedMultiplier * deltaTime);

            if (horizontalToTarget.sqrMagnitude > 0.01f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(horizontalToTarget);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, _config.RotationSpeed * deltaTime);
            }
        }
    }

    protected override void OnEnraged()
    {
        if (_navMeshAgent.enabled)
        {
            ApplyMovementStats();
        }
    }

    protected override void OnMoveSpeedChanged()
    {
        if (_navMeshAgent.enabled)
        {
            ApplyMovementStats();
        }
    }

    protected override void OnStaggered()
    {
        if (_navMeshAgent.enabled && _navMeshAgent.isOnNavMesh)
        {
            _navMeshAgent.isStopped = true;
            _navMeshAgent.velocity = Vector3.zero;
        }
    }

    protected override void OnStaggerEnded()
    {
        if (_navMeshAgent.enabled && _navMeshAgent.isOnNavMesh)
        {
            _navMeshAgent.isStopped = false;
        }
    }

    protected override void TickStaggered(float deltaTime)
    {
        if (_jumpController.IsJumping)
        {
            _jumpController.TickJump(Vector3.zero, EffectiveMoveSpeedMultiplier, deltaTime);
            return;
        }

        if (_navMeshAgent.enabled && _navMeshAgent.isOnNavMesh && KnockbackVelocity.sqrMagnitude > 0.01f)
        {
            _navMeshAgent.Move(KnockbackVelocity * deltaTime);
        }
    }

    protected override void OnKnockedDown(Vector3 impulse)
    {
        _jumpController.ResetState();

        if (_navMeshAgent.enabled && _navMeshAgent.isOnNavMesh)
        {
            _navMeshAgent.ResetPath();
        }

        _navMeshAgent.enabled = false;

        if (_ragdollController != null)
        {
            _ragdollController.Activate(impulse);
        }
    }

    protected override void OnKnockdownEnded()
    {
        Vector3 recoverPosition = transform.position;
        if (_ragdollController != null)
        {
            _ragdollController.Deactivate(out recoverPosition);
        }

        if (NavMesh.SamplePosition(recoverPosition, out NavMeshHit navHit, 2.5f, NavMesh.AllAreas)
            || NavMesh.SamplePosition(recoverPosition, out navHit, 10f, NavMesh.AllAreas))
        {
            recoverPosition = navHit.position;
        }

        transform.position = recoverPosition;
        _navMeshAgent.enabled = true;
        _navMeshAgent.Warp(recoverPosition);

        if (_navMeshAgent.isOnNavMesh)
        {
            _navMeshAgent.isStopped = IsStandingUp;
        }
        _pathUpdateTimer = 0f;
    }

    protected override void OnStandUpEnded()
    {
        if (_navMeshAgent.enabled && _navMeshAgent.isOnNavMesh && !IsStaggered && !IsKnockedDown)
        {
            _navMeshAgent.isStopped = false;
        }
    }

    protected override bool TryStartDeathLaunch(Vector3 launchImpulse)
    {
        if (_ragdollController == null)
        {
            return false;
        }

        _jumpController.ResetState();
        if (_navMeshAgent.enabled && _navMeshAgent.isOnNavMesh)
        {
            _navMeshAgent.ResetPath();
        }

        _navMeshAgent.enabled = false;
        _ragdollController.ActivateDeathLaunch(launchImpulse, _config.DeathFlightMaxDuration, FinishDeathWithBurst);
        return true;
    }

    protected override void OnEnemyDied()
    {
        _jumpController.ResetState();

        if (_ragdollController != null)
        {
            _ragdollController.ResetImmediate();
        }

        if (_navMeshAgent.enabled && _navMeshAgent.isOnNavMesh)
        {
            _navMeshAgent.ResetPath();
        }

        _navMeshAgent.enabled = false;
        base.OnEnemyDied();
    }

    private void ApplyMovementStats()
    {
        float speedMult = EffectiveMoveSpeedMultiplier;
        _navMeshAgent.speed = _config.MoveSpeed * speedMult;
        _navMeshAgent.acceleration = _config.Acceleration * speedMult;
        _navMeshAgent.angularSpeed = _config.RotationSpeed * 90f;
    }
}
