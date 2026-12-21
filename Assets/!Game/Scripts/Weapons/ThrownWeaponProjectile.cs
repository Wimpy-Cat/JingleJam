using UnityEngine;

public class ThrownWeaponProjectile : MonoBehaviour
{
    private readonly RaycastHit[] _hitBuffer = new RaycastHit[8];

    private Vector3 _velocity;
    private Vector3 _spinAnglesPerSecond;
    private float _gravity;
    private float _hitRadius;
    private float _damage;
    private float _knockbackImpulse;
    private float _killHealMultiplier;
    private float _lifetimeRemaining;
    private LayerMask _hitMask;
    private GameObject _instigator;
    private Transform _visualRoot;

    private void Update()
    {
        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0f)
        {
            return;
        }

        _lifetimeRemaining -= deltaTime;
        if (_lifetimeRemaining <= 0f)
        {
            Destroy(gameObject);
            return;
        }

        if (_visualRoot != null)
        {
            _visualRoot.Rotate(_spinAnglesPerSecond * deltaTime, Space.Self);
        }

        Vector3 currentPos = transform.position;
        _velocity.y -= _gravity * deltaTime;
        Vector3 step = _velocity * deltaTime;
        float distance = step.magnitude;

        if (distance > 0.0001f)
        {
            Vector3 direction = step / distance;
            int hitCount = Physics.SphereCastNonAlloc(
                currentPos,
                _hitRadius,
                direction,
                _hitBuffer,
                distance,
                _hitMask,
                QueryTriggerInteraction.Ignore);

            if (TryFindClosestHit(hitCount, out RaycastHit hit))
            {
                HandleHit(hit, direction);
                return;
            }
        }

        transform.position = currentPos + step;
    }

    public void Initialize(
        WeaponConfig weapon,
        Material skinMaterial,
        Vector3 direction,
        float throwSpeed,
        float upwardBoost,
        float gravity,
        float hitRadius,
        float minDamage,
        float maxDamage,
        float minKnockback,
        float maxKnockback,
        LayerMask hitMask,
        GameObject instigator,
        Vector3 spinAnglesPerSecond,
        float lifetime)
    {
        _velocity = direction.normalized * throwSpeed + Vector3.up * upwardBoost;
        _spinAnglesPerSecond = spinAnglesPerSecond;
        _gravity = gravity;
        _hitRadius = hitRadius;
        _damage = Mathf.Lerp(minDamage, maxDamage, weapon.Weight);
        _knockbackImpulse = Mathf.Lerp(minKnockback, maxKnockback, weapon.Weight);
        _killHealMultiplier = weapon.KillHealMultiplier;
        _hitMask = hitMask;
        _instigator = instigator;
        _lifetimeRemaining = lifetime;

        if (weapon.WorldModelPrefab != null)
        {
            GameObject visual = Instantiate(weapon.WorldModelPrefab, transform);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            _visualRoot = visual.transform;

            PlayerWeaponViewModel.DisableColliders(visual);
            if (skinMaterial != null)
            {
                PlayerWeaponViewModel.ApplySkin(visual, skinMaterial);
            }
        }
    }

    private bool TryFindClosestHit(int hitCount, out RaycastHit closestHit)
    {
        closestHit = default;
        float bestDistance = float.MaxValue;
        bool found = false;

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit candidate = _hitBuffer[i];
            if (_instigator != null && candidate.collider.transform.IsChildOf(_instigator.transform))
            {
                continue;
            }

            if (candidate.distance < bestDistance)
            {
                bestDistance = candidate.distance;
                closestHit = candidate;
                found = true;
            }
        }

        return found;
    }

    private void HandleHit(RaycastHit hit, Vector3 direction)
    {
        if (hit.collider.TryGetComponent(out IDamageable damageable))
        {
            DamageInfo info = new DamageInfo(
                _damage,
                hit.point,
                hit.normal,
                direction * _knockbackImpulse,
                _instigator,
                _killHealMultiplier,
                EnemyHitReaction.Stagger,
                0.35f,
                1f);

            damageable.TakeDamage(info);
        }

        Destroy(gameObject);
    }
}
