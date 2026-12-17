using System;
using UnityEngine;

public abstract class EnemyBase : MonoBehaviour
{
    [Header("References")]
    [SerializeField] protected EnemyConfig _config;
    [SerializeField] protected Health _health;
    [SerializeField] private Collider _mainCollider;
    [SerializeField] private Transform _target;

    public static event Action<EnemyConfig, GameObject> AnyEnemyKilled;

    public event Action Attacked;

    protected Vector3 KnockbackVelocity;
    private IDamageable _targetDamageable;
    private GameObject _lastDamageInstigator;
    private float _attackCooldownTimer;

    protected Transform Target => _target;

    protected virtual void OnEnable()
    {
        _health.ResetHealth(_config.MaxHealth);
        _health.Damaged += HandleDamaged;
        _health.Died += HandleDied;

        KnockbackVelocity = Vector3.zero;
        _lastDamageInstigator = null;
        _attackCooldownTimer = 0f;
        _mainCollider.enabled = true;

        CacheTargetDamageable();
    }

    protected virtual void Start()
    {
        CacheTargetDamageable();
    }

    protected virtual void Update()
    {
        if (_health.IsDead || _target == null)
        {
            return;
        }

        float deltaTime = Time.deltaTime;
        UpdateKnockbackDecay(deltaTime);

        if (_attackCooldownTimer > 0f)
        {
            _attackCooldownTimer -= deltaTime;
        }

        Vector3 toTarget = _target.position - transform.position;
        float sqrDistance = toTarget.sqrMagnitude;
        float attackRangeSqr = _config.AttackRange * _config.AttackRange;

        if (sqrDistance <= attackRangeSqr && _attackCooldownTimer <= 0f)
        {
            ExecuteAttack(toTarget);
        }

        TickMovement(toTarget, deltaTime);
    }

    protected virtual void OnDisable()
    {
        _health.Damaged -= HandleDamaged;
        _health.Died -= HandleDied;
    }

    public void SetTarget(Transform target)
    {
        _target = target;
        CacheTargetDamageable();
    }

    protected abstract void TickMovement(Vector3 toTarget, float deltaTime);

    protected virtual void OnEnemyDied()
    {
        _mainCollider.enabled = false;
        gameObject.SetActive(false);
    }

    private void CacheTargetDamageable()
    {
        if (_target != null)
        {
            _target.TryGetComponent(out _targetDamageable);
        }
        else
        {
            _targetDamageable = null;
        }
    }

    private void UpdateKnockbackDecay(float deltaTime)
    {
        if (KnockbackVelocity.sqrMagnitude < 0.001f)
        {
            KnockbackVelocity = Vector3.zero;
            return;
        }

        KnockbackVelocity = Vector3.Lerp(KnockbackVelocity, Vector3.zero, _config.KnockbackDamping * deltaTime);
    }

    private void ExecuteAttack(Vector3 toTarget)
    {
        _attackCooldownTimer = _config.AttackCooldown;

        if (_targetDamageable != null)
        {
            Vector3 direction = toTarget.sqrMagnitude > 0.001f ? toTarget.normalized : transform.forward;
            DamageInfo info = new DamageInfo(
                _config.AttackDamage,
                _target.position,
                -direction,
                direction * 4f,
                gameObject);

            _targetDamageable.TakeDamage(info);
        }

        Attacked?.Invoke();
    }

    private void HandleDamaged(DamageInfo damageInfo)
    {
        _lastDamageInstigator = damageInfo.Instigator;

        float knockbackScale = 1f - _config.KnockbackResistance;
        if (knockbackScale <= 0f)
        {
            return;
        }

        KnockbackVelocity += damageInfo.Impulse * knockbackScale;
    }

    private void HandleDied()
    {
        AnyEnemyKilled?.Invoke(_config, _lastDamageInstigator);
        OnEnemyDied();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticEvents()
    {
        AnyEnemyKilled = null;
    }
}
