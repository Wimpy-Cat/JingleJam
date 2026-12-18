using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class Projectile : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Rigidbody _rigidbody;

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

        if (_remainingBounces > 0 && !(hitDamageable && _config.ExplodeOnDirectHit))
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
        _rigidbody.angularVelocity = Vector3.zero;
    }

    private void Explode(Vector3 hitPoint, Vector3 hitNormal, Collider directCollider)
    {
        _isActive = false;

        if (_config.ExplosionRadius > 0f)
        {
            ApplyAreaDamage(hitPoint);
        }
        else if (directCollider != null)
        {
            ApplyDirectDamage(directCollider, hitPoint, hitNormal);
        }

        _rigidbody.linearVelocity = Vector3.zero;
        _rigidbody.angularVelocity = Vector3.zero;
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
                    _config.Damage * falloff,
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
                _config.Damage,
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
}
