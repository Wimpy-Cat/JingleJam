using System;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class Projectile : MonoBehaviour
{
    public static event Action<Vector3, Vector3, float, bool> AnyExploded;
    public static event Action<Vector3, Vector3, bool> AnySnowSplashed;
    public event Action<float> Launched;

    [Header("References")]
    [SerializeField] private Rigidbody _rigidbody;

    [Header("VFX")]
    [SerializeField] private TrailRenderer _trailRenderer;
    [SerializeField] private ParticleSystem _flightParticles;
    [SerializeField] private bool _spawnExplosionVfx;
    [SerializeField] private bool _spawnSnowSplashVfx;

    [Header("Flight Spin")]
    [SerializeField] private Vector3 _launchAngularVelocity;
    [SerializeField] private float _angularRandomness = 0.25f;
    [SerializeField] private bool _useLocalSpinAxis = true;

    private readonly Collider[] _overlapBuffer = new Collider[32];

    private ProjectilePool _pool;
    private Projectile _sourcePrefab;
    private WeaponConfig _config;
    private GameObject _instigator;

    private float _lifeTimer;
    private int _remainingBounces;
    private bool _isActive;

    private void FixedUpdate()
    {
        if (!_isActive)
        {
            return;
        }

        if (_config.ProjectileGravityScale > 0f)
        {
            _rigidbody.AddForce(Physics.gravity * _config.ProjectileGravityScale, ForceMode.Acceleration);
        }
    }

    private void Update()
    {
        if (!_isActive)
        {
            return;
        }

        _lifeTimer -= Time.deltaTime;
        if (_lifeTimer <= 0f)
        {
            Explode(transform.position, Vector3.up, null);
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!_isActive)
        {
            return;
        }

        if (collision.gameObject == _instigator)
        {
            return;
        }

        ContactPoint contact = collision.GetContact(0);
        bool hitDamageable = collision.collider.TryGetComponent(out IDamageable _);

        if (hitDamageable && _config.ExplodeOnDirectHit)
        {
            Explode(contact.point, contact.normal, collision.collider);
            return;
        }

        if (_config.MaxBounces < 0)
        {
            return;
        }

        if (_remainingBounces > 0)
        {
            _remainingBounces--;
            return;
        }

        Explode(contact.point, contact.normal, collision.collider);
    }

    public void InitializePool(ProjectilePool pool, Projectile sourcePrefab)
    {
        _pool = pool;
        _sourcePrefab = sourcePrefab;
    }

    public void Launch(WeaponConfig config, Vector3 direction, GameObject instigator)
    {
        _config = config;
        _instigator = instigator;
        _lifeTimer = config.ProjectileLifetime;
        _remainingBounces = config.MaxBounces;
        _isActive = true;

        _rigidbody.useGravity = false;
        _rigidbody.linearVelocity = direction * config.ProjectileSpeed;
        ApplyLaunchSpin();

        if (_trailRenderer != null)
        {
            _trailRenderer.Clear();
            _trailRenderer.emitting = true;
        }

        if (_flightParticles != null)
        {
            _flightParticles.Clear(true);
            _flightParticles.Play(true);
        }

        Launched?.Invoke(config.ProjectileLifetime);
    }

    private void Explode(Vector3 hitPoint, Vector3 hitNormal, Collider directCollider)
    {
        _isActive = false;

        bool hitStaticSurface = directCollider != null && !directCollider.TryGetComponent(out IDamageable _);

        if (_config.ExplosionRadius > 0f)
        {
            ApplyAreaDamage(hitPoint);
        }
        else if (directCollider != null)
        {
            ApplyDirectDamage(directCollider, hitPoint, hitNormal);
        }

        if (_spawnExplosionVfx)
        {
            AnyExploded?.Invoke(hitPoint, hitNormal, _config.ExplosionRadius, hitStaticSurface);
        }

        if (_spawnSnowSplashVfx)
        {
            AnySnowSplashed?.Invoke(hitPoint, hitNormal, hitStaticSurface);
        }

        _rigidbody.linearVelocity = Vector3.zero;
        _rigidbody.angularVelocity = Vector3.zero;

        if (_trailRenderer != null)
        {
            _trailRenderer.emitting = false;
        }

        if (_flightParticles != null)
        {
            _flightParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        _pool.Return(_sourcePrefab, this);
    }

    private void ApplyAreaDamage(Vector3 center)
    {
        int hitCount = Physics.OverlapSphereNonAlloc(
            center,
            _config.ExplosionRadius,
            _overlapBuffer,
            _config.HitMask,
            QueryTriggerInteraction.Ignore);

        for (int i = 0; i < hitCount; i++)
        {
            Collider targetCollider = _overlapBuffer[i];
            if (targetCollider.gameObject == _instigator)
            {
                continue;
            }

            if (targetCollider.TryGetComponent(out IDamageable damageable))
            {
                Vector3 toTarget = targetCollider.bounds.center - center;
                float distance = toTarget.magnitude;
                Vector3 dir = distance > 0.001f ? toTarget / distance : Vector3.up;
                float falloff = 1f - Mathf.Clamp01(distance / _config.ExplosionRadius) * 0.5f;

                DamageInfo info = new DamageInfo(
                    _config.Damage * MetaProgression.DamageMultiplier * falloff,
                    center,
                    -dir,
                    dir * (_config.KnockbackImpulse * falloff),
                    _instigator,
                    _config.KillHealMultiplier,
                    _config.HitReaction,
                    _config.HitReactionDuration,
                    _config.SlowSpeedMultiplier);

                damageable.TakeDamage(info);
            }
        }
    }

    private void ApplyDirectDamage(Collider targetCollider, Vector3 hitPoint, Vector3 hitNormal)
    {
        if (targetCollider.TryGetComponent(out IDamageable damageable))
        {
            Vector3 dir = (hitPoint - transform.position).sqrMagnitude > 0.001f
                ? (hitPoint - transform.position).normalized
                : transform.forward;

            DamageInfo info = new DamageInfo(
                _config.Damage * MetaProgression.DamageMultiplier,
                hitPoint,
                hitNormal,
                dir * _config.KnockbackImpulse,
                _instigator,
                _config.KillHealMultiplier,
                _config.HitReaction,
                _config.HitReactionDuration,
                _config.SlowSpeedMultiplier);

            damageable.TakeDamage(info);
        }
    }

    private void ApplyLaunchSpin()
    {
        if (_launchAngularVelocity.sqrMagnitude <= 0.001f)
        {
            _rigidbody.angularVelocity = Vector3.zero;
            return;
        }

        Vector3 spin = _useLocalSpinAxis
            ? transform.TransformDirection(_launchAngularVelocity)
            : _launchAngularVelocity;

        if (_angularRandomness > 0f)
        {
            spin += UnityEngine.Random.insideUnitSphere * (_launchAngularVelocity.magnitude * _angularRandomness);
        }

        _rigidbody.maxAngularVelocity = Mathf.Max(_rigidbody.maxAngularVelocity, spin.magnitude * 1.5f);
        _rigidbody.angularVelocity = spin;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticEvents()
    {
        AnyExploded = null;
        AnySnowSplashed = null;
    }
}
