using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class GroundEnemy : EnemyBase
{
    [Header("Ground Navigation")]
    [SerializeField] private NavMeshAgent _navMeshAgent;

    private float _pathUpdateTimer;

    protected override void OnEnable()
    {
        base.OnEnable();

        _navMeshAgent.enabled = true;
        _navMeshAgent.speed = _config.MoveSpeed * EffectiveMoveSpeedMultiplier;
        _navMeshAgent.stoppingDistance = _config.StoppingDistance;
        _navMeshAgent.angularSpeed = _config.RotationSpeed * 60f;

        _pathUpdateTimer = Random.Range(0f, _config.PathUpdateInterval);
    }

    public override void HandleSpawned(Vector3 position)
    {
        if (_navMeshAgent.enabled)
        {
            _navMeshAgent.Warp(position);
        }
    }

    protected override void TickMovement(Vector3 toTarget, float deltaTime)
    {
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
    }

    protected override void OnEnraged()
    {
        if (_navMeshAgent.enabled)
        {
            _navMeshAgent.speed = _config.MoveSpeed * EffectiveMoveSpeedMultiplier;
        }
    }

    protected override void OnEnemyDied()
    {
        if (_navMeshAgent.enabled && _navMeshAgent.isOnNavMesh)
        {
            _navMeshAgent.ResetPath();
        }

        _navMeshAgent.enabled = false;
        base.OnEnemyDied();
    }
}
