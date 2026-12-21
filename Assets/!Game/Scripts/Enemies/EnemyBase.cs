using System;
using UnityEngine;

public abstract class EnemyBase : MonoBehaviour
{
    [Header("References")]
    [SerializeField] protected EnemyConfig _config;
    [SerializeField] protected Health _health;
    [SerializeField] private Collider _mainCollider;
    [SerializeField] private Transform _target;

    public static event Action<EnemyConfig, GameObject, float> AnyEnemyKilled;
    public static event Action<Vector3> AnySpawned;

    public event Action Attacked;
    public event Action<EnemyBase> Defeated;
    public event Action<float> Staggered;
    public event Action StaggerEnded;
    public event Action KnockedDown;
    public event Action RecoveredFromKnockdown;
    public event Action<Vector3> DeathImpactBurst;
    public event Action Enraged;

    protected Vector3 KnockbackVelocity;
    private IDamageable _targetDamageable;
    private GameObject _lastDamageInstigator;
    private Vector3 _lastDamageHitNormal = Vector3.back;
    private float _lastDamageKillHealMultiplier = 1f;
    private EnemyPool _pool;
    private EnemyBase _poolPrefab;
    private float _attackCooldownTimer;
    private float _healthMultiplier = 1f;
    private float _speedMultiplier = 1f;
    private float _damageMultiplier = 1f;
    private float _enrageSpeedMultiplier = 1f;
    private float _enrageDamageMultiplier = 1f;
    private float _slowTimer;
    private float _slowSpeedMultiplier = 1f;
    private float _staggerTimer;
    private float _knockdownTimer;
    private float _standUpTimer;
    private bool _isDying;
    private bool _isEnraged;

    protected Transform Target => _target;
    protected bool IsStaggered => _staggerTimer > 0f;
    protected bool IsKnockedDown => _knockdownTimer > 0f;
    protected bool IsStandingUp => _standUpTimer > 0f;
    protected float EffectiveMoveSpeedMultiplier => _speedMultiplier * (_isEnraged ? _enrageSpeedMultiplier : 1f) * (_slowTimer > 0f ? _slowSpeedMultiplier : 1f);
    public bool IsEnraged => _isEnraged;

    protected virtual void OnEnable()
    {
        _health.ResetHealth(_config.MaxHealth * _healthMultiplier);
        _health.Damaged += HandleDamaged;
        _health.Died += HandleDied;

        KnockbackVelocity = Vector3.zero;
        _lastDamageInstigator = null;
        _lastDamageKillHealMultiplier = 1f;
        _attackCooldownTimer = 0f;
        _slowTimer = 0f;
        _slowSpeedMultiplier = 1f;
        _staggerTimer = 0f;
        _knockdownTimer = 0f;
        _standUpTimer = 0f;
        _isDying = false;
        _mainCollider.enabled = true;

        CacheTargetDamageable();
    }

    protected virtual void Start()
    {
        CacheTargetDamageable();
    }

    protected virtual void Update()
    {
        if (_health.IsDead || _isDying || _target == null)
        {
            return;
        }

        float deltaTime = Time.deltaTime;
        UpdateKnockbackDecay(deltaTime);

        if (IsKnockedDown)
        {
            _knockdownTimer -= deltaTime;
            if (_knockdownTimer <= 0f)
            {
                _knockdownTimer = 0f;
                _standUpTimer = Mathf.Max(0f, _config.StandUpDuration);
                _mainCollider.enabled = true;
                OnKnockdownEnded();
                RecoveredFromKnockdown?.Invoke();
            }

            return;
        }

        if (IsStandingUp)
        {
            _standUpTimer -= deltaTime;
            if (_standUpTimer <= 0f)
            {
                _standUpTimer = 0f;
                OnStandUpEnded();
            }

            return;
        }

        UpdateHitReactionTimers(deltaTime);

        if (IsStaggered)
        {
            TickStaggered(deltaTime);
            return;
        }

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

        _healthMultiplier = 1f;
        _speedMultiplier = 1f;
        _damageMultiplier = 1f;
        _enrageSpeedMultiplier = 1f;
        _enrageDamageMultiplier = 1f;
        _slowTimer = 0f;
        _slowSpeedMultiplier = 1f;
        _staggerTimer = 0f;
        _knockdownTimer = 0f;
        _standUpTimer = 0f;
        _isEnraged = false;
    }

    public void AssignPool(EnemyPool pool, EnemyBase poolPrefab)
    {
        _pool = pool;
        _poolPrefab = poolPrefab;
    }

    public void PrepareForSpawn(Transform target, float healthMultiplier, float speedMultiplier, float damageMultiplier)
    {
        _target = target;
        _healthMultiplier = healthMultiplier;
        _speedMultiplier = speedMultiplier;
        _damageMultiplier = damageMultiplier;
        _enrageSpeedMultiplier = 1f;
        _enrageDamageMultiplier = 1f;
        _slowTimer = 0f;
        _slowSpeedMultiplier = 1f;
        _staggerTimer = 0f;
        _isEnraged = false;
    }

    public virtual void HandleSpawned(Vector3 position)
    {
        AnySpawned?.Invoke(position);
    }

    public virtual bool IsNavigationStuck()
    {
        return false;
    }

    public virtual void Relocate(Vector3 position)
    {
        transform.position = position;
    }

    public void SetEnraged(float speedMultiplier, float damageMultiplier)
    {
        if (_isEnraged)
        {
            return;
        }

        _isEnraged = true;
        _enrageSpeedMultiplier = speedMultiplier;
        _enrageDamageMultiplier = damageMultiplier;
        OnEnraged();
        Enraged?.Invoke();
    }

    public void SetTarget(Transform target)
    {
        _target = target;
        CacheTargetDamageable();
    }

    public void ForceKill()
    {
        if (_health.IsDead || _isDying)
        {
            return;
        }

        GameObject instigator = _target != null ? _target.gameObject : null;
        DamageInfo killInfo = new DamageInfo(
            _health.MaxHealth + 1f,
            transform.position,
            Vector3.up,
            Vector3.zero,
            instigator);

        _health.TakeDamage(killInfo);
    }

    public bool ApplyKnockdown(Vector3 impulse, float duration)
    {
        if (_health.IsDead || !_config.CanBeKnockedDown || IsKnockedDown)
        {
            return false;
        }

        float resolvedDuration = _config.KnockdownDurationOverride >= 0f ? _config.KnockdownDurationOverride : duration;
        if (resolvedDuration <= 0f)
        {
            return false;
        }

        _knockdownTimer = resolvedDuration;
        _staggerTimer = 0f;
        _standUpTimer = 0f;
        _mainCollider.enabled = false;
        OnKnockedDown(impulse);
        KnockedDown?.Invoke();
        return true;
    }

    protected abstract void TickMovement(Vector3 toTarget, float deltaTime);

    protected virtual void OnEnraged()
    {
    }

    protected virtual void OnMoveSpeedChanged()
    {
    }

    protected virtual void OnStaggered()
    {
    }

    protected virtual void OnStaggerEnded()
    {
    }

    protected virtual void TickStaggered(float deltaTime)
    {
    }

    protected virtual void OnKnockedDown(Vector3 impulse)
    {
    }

    protected virtual void OnKnockdownEnded()
    {
    }

    protected virtual void OnStandUpEnded()
    {
    }

    protected virtual bool TryStartDeathLaunch(Vector3 launchImpulse)
    {
        return false;
    }

    protected void FinishDeathWithBurst(Vector3 impactPoint)
    {
        _isDying = false;
        DeathImpactBurst?.Invoke(impactPoint);
        OnEnemyDied();
    }

    protected virtual void OnEnemyDied()
    {
        _mainCollider.enabled = false;
        Defeated?.Invoke(this);

        if (_pool != null)
        {
            _pool.Return(_poolPrefab, this);
            return;
        }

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

    private void UpdateHitReactionTimers(float deltaTime)
    {
        if (_slowTimer > 0f)
        {
            _slowTimer -= deltaTime;
            if (_slowTimer <= 0f)
            {
                _slowTimer = 0f;
                _slowSpeedMultiplier = 1f;
                OnMoveSpeedChanged();
            }
        }

        if (_staggerTimer > 0f)
        {
            _staggerTimer -= deltaTime;
            if (_staggerTimer <= 0f)
            {
                _staggerTimer = 0f;
                OnStaggerEnded();
                StaggerEnded?.Invoke();
            }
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
            float damage = _config.AttackDamage * _damageMultiplier * (_isEnraged ? _enrageDamageMultiplier : 1f);
            DamageInfo info = new DamageInfo(
                damage,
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
        _lastDamageHitNormal = damageInfo.HitNormal;
        _lastDamageKillHealMultiplier = damageInfo.KillHealMultiplier;

        if (damageInfo.HitReaction == EnemyHitReaction.Slow && damageInfo.HitReactionDuration > 0f)
        {
            _slowTimer = Mathf.Max(_slowTimer, damageInfo.HitReactionDuration);
            _slowSpeedMultiplier = Mathf.Min(_slowSpeedMultiplier, Mathf.Clamp(damageInfo.SlowSpeedMultiplier, 0.05f, 1f));
            OnMoveSpeedChanged();
        }
        else if (damageInfo.HitReaction == EnemyHitReaction.Stagger && damageInfo.HitReactionDuration > 0f)
        {
            _staggerTimer = Mathf.Max(_staggerTimer, damageInfo.HitReactionDuration);
            OnStaggered();
            Staggered?.Invoke(_staggerTimer);
        }

        float knockbackScale = 1f - _config.KnockbackResistance;
        if (knockbackScale <= 0f)
        {
            return;
        }

        KnockbackVelocity += damageInfo.Impulse * knockbackScale;
    }

    private void HandleDied()
    {
        AnyEnemyKilled?.Invoke(_config, _lastDamageInstigator, _lastDamageKillHealMultiplier);
        _mainCollider.enabled = false;

        Vector3 launchDir = _lastDamageHitNormal.sqrMagnitude > 0.01f ? -_lastDamageHitNormal : -transform.forward;
        launchDir.y = 0f;
        if (launchDir.sqrMagnitude < 0.01f)
        {
            launchDir = -transform.forward;
        }

        launchDir.Normalize();
        Vector3 launchImpulse = launchDir * _config.DeathLaunchSpeed + Vector3.up * _config.DeathLaunchUpSpeed;

        if (TryStartDeathLaunch(launchImpulse))
        {
            _isDying = true;
            return;
        }

        DeathImpactBurst?.Invoke(transform.position + Vector3.up * 0.9f);
        OnEnemyDied();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticEvents()
    {
        AnyEnemyKilled = null;
        AnySpawned = null;
    }
}
