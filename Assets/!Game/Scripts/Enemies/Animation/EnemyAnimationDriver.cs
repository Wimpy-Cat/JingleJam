using UnityEngine;
using UnityEngine.AI;

public abstract class EnemyAnimationDriver : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private EnemyBase _enemy;
    [SerializeField] private EnemyConfig _config;
    [SerializeField] private NavMeshAgent _navMeshAgent;
    [SerializeField] private EnemyJumpController _jumpController;

    private Vector3 _previousPosition;
    private float _currentSpeed;
    private bool _isJumping;
    private bool _isJumpUp;
    private bool _isStaggered;
    private bool _isEnraged;

    protected EnemyConfig Config => _config;
    protected float CurrentSpeed => _currentSpeed;
    protected float NormalizedSpeed => _config.MoveSpeed > 0.01f ? Mathf.Clamp01(_currentSpeed / _config.MoveSpeed) : 0f;
    protected bool IsJumping => _isJumping;
    protected bool IsJumpUp => _isJumpUp;
    protected bool IsStaggered => _isStaggered;
    protected bool IsEnraged => _isEnraged;

    protected virtual void OnEnable()
    {
        _previousPosition = transform.position;
        _currentSpeed = 0f;
        _isJumping = false;
        _isJumpUp = false;
        _isStaggered = false;
        _isEnraged = false;

        _enemy.Attacked += HandleAttacked;
        _enemy.Staggered += HandleStaggered;
        _enemy.StaggerEnded += HandleStaggerEnded;
        _enemy.RecoveredFromKnockdown += HandleRecoveredFromKnockdown;
        _enemy.Defeated += HandleDefeated;
        _enemy.Enraged += HandleEnraged;

        if (_jumpController != null)
        {
            _jumpController.JumpUpStarted += HandleJumpUpStarted;
            _jumpController.JumpDownStarted += HandleJumpDownStarted;
            _jumpController.Landed += HandleLanded;
        }

        OnResetState();
    }

    protected virtual void Update()
    {
        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0f)
        {
            return;
        }

        _currentSpeed = CalculateHorizontalSpeed(deltaTime);
        OnLocomotionUpdated(_currentSpeed, NormalizedSpeed, deltaTime);
    }

    protected virtual void OnDisable()
    {
        _enemy.Attacked -= HandleAttacked;
        _enemy.Staggered -= HandleStaggered;
        _enemy.StaggerEnded -= HandleStaggerEnded;
        _enemy.RecoveredFromKnockdown -= HandleRecoveredFromKnockdown;
        _enemy.Defeated -= HandleDefeated;
        _enemy.Enraged -= HandleEnraged;

        if (_jumpController != null)
        {
            _jumpController.JumpUpStarted -= HandleJumpUpStarted;
            _jumpController.JumpDownStarted -= HandleJumpDownStarted;
            _jumpController.Landed -= HandleLanded;
        }
    }

    protected abstract void OnResetState();

    protected abstract void OnLocomotionUpdated(float speed, float normalizedSpeed, float deltaTime);

    protected virtual void OnAttackStarted()
    {
    }

    protected virtual void OnJumpUpStarted()
    {
    }

    protected virtual void OnJumpDownStarted()
    {
    }

    protected virtual void OnLanded()
    {
    }

    protected virtual void OnStaggerStarted(float duration)
    {
    }

    protected virtual void OnStaggerEnded()
    {
    }

    protected virtual void OnRecoveredFromKnockdown()
    {
    }

    protected virtual void OnDefeated()
    {
    }

    protected virtual void OnEnraged()
    {
    }

    private float CalculateHorizontalSpeed(float deltaTime)
    {
        Vector3 velocity;
        if (_navMeshAgent != null && _navMeshAgent.enabled)
        {
            velocity = _navMeshAgent.velocity;
        }
        else
        {
            velocity = (transform.position - _previousPosition) / deltaTime;
        }

        _previousPosition = transform.position;
        return new Vector2(velocity.x, velocity.z).magnitude;
    }

    private void HandleAttacked()
    {
        OnAttackStarted();
    }

    private void HandleJumpUpStarted()
    {
        _isJumping = true;
        _isJumpUp = true;
        OnJumpUpStarted();
    }

    private void HandleJumpDownStarted()
    {
        _isJumping = true;
        _isJumpUp = false;
        OnJumpDownStarted();
    }

    private void HandleLanded()
    {
        _isJumping = false;
        _isJumpUp = false;
        OnLanded();
    }

    private void HandleStaggered(float duration)
    {
        _isStaggered = true;
        OnStaggerStarted(duration);
    }

    private void HandleStaggerEnded()
    {
        _isStaggered = false;
        OnStaggerEnded();
    }

    private void HandleRecoveredFromKnockdown()
    {
        OnRecoveredFromKnockdown();
    }

    private void HandleDefeated(EnemyBase enemy)
    {
        OnDefeated();
    }

    private void HandleEnraged()
    {
        _isEnraged = true;
        OnEnraged();
    }
}
