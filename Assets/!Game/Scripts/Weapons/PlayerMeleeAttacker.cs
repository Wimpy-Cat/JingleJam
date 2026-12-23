using System;
using UnityEngine;

public class PlayerMeleeAttacker : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerInputReader _inputReader;
    [SerializeField] private PlayerWeaponController _weaponController;
    [SerializeField] private WeaponConfig _meleeWeapon;
    [SerializeField] private Transform _cameraTransform;
    [SerializeField] private GameObject _instigatorRoot;

    [Header("Timings")]
    [SerializeField] private float _meleeCooldown = 0.45f;
    [SerializeField] private float _fireLockAfterMelee;

    public event Action<WeaponConfig> MeleeAttacked;
    public event Action<Vector3, Vector3, bool> MeleeTargetHit;

    private readonly RaycastHit[] _hitBuffer = new RaycastHit[8];

    private float _cooldownTimer;
    private bool _isUiBlocked;

    private void OnEnable()
    {
        _inputReader.MeleePressed += HandleMeleePressed;
    }

    private void Update()
    {
        if (_cooldownTimer > 0f)
        {
            _cooldownTimer -= Time.deltaTime;
        }
    }

    private void OnDisable()
    {
        _inputReader.MeleePressed -= HandleMeleePressed;
    }

    public void SetUiBlocked(bool isBlocked)
    {
        _isUiBlocked = isBlocked;
    }

    private void HandleMeleePressed()
    {
        if (_isUiBlocked || Cursor.lockState != CursorLockMode.Locked || _cooldownTimer > 0f)
        {
            return;
        }

        ExecuteMeleeAttack();
    }

    private void ExecuteMeleeAttack()
    {
        _cooldownTimer = _meleeCooldown;

        if (_fireLockAfterMelee > 0f)
        {
            _weaponController.ApplyFireLock(_fireLockAfterMelee);
        }

        Vector3 origin = _cameraTransform.position;
        Vector3 direction = _cameraTransform.forward;

        int hitCount = Physics.SphereCastNonAlloc(
            origin,
            _meleeWeapon.HitRadius,
            direction,
            _hitBuffer,
            _meleeWeapon.Range,
            _meleeWeapon.HitMask,
            QueryTriggerInteraction.Ignore);

        if (TryFindClosestValidHit(hitCount, out RaycastHit hit))
        {
            bool isDamageableHit = false;
            if (hit.collider.TryGetComponent(out IDamageable damageable))
            {
                isDamageableHit = true;
                DamageInfo info = new DamageInfo(
                    _meleeWeapon.Damage * MetaProgression.DamageMultiplier,
                    hit.point,
                    hit.normal,
                    direction * _meleeWeapon.KnockbackImpulse,
                    _instigatorRoot,
                    _meleeWeapon.KillHealMultiplier,
                    _meleeWeapon.HitReaction,
                    _meleeWeapon.HitReactionDuration,
                    _meleeWeapon.SlowSpeedMultiplier);

                damageable.TakeDamage(info);
            }

            MeleeTargetHit?.Invoke(hit.point, hit.normal, isDamageableHit);
        }

        MeleeAttacked?.Invoke(_meleeWeapon);
    }

    private bool TryFindClosestValidHit(int hitCount, out RaycastHit closestHit)
    {
        closestHit = default;
        float closestDistance = float.MaxValue;
        bool found = false;

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit candidate = _hitBuffer[i];
            if (candidate.collider.gameObject == _instigatorRoot)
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
}
