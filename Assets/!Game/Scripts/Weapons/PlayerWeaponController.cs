using System;
using UnityEngine;

public class PlayerWeaponController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerInputReader _inputReader;
    [SerializeField] private Transform _cameraTransform;
    [SerializeField] private Transform _muzzleTransform;
    [SerializeField] private ProjectilePool _projectilePool;
    [SerializeField] private GameObject _instigatorRoot;

    [Header("Loadout")]
    [SerializeField] private WeaponConfig _starterWeapon;
    [SerializeField] private float _emptyDiscardDelay = 0.35f;

    public event Action<WeaponConfig> WeaponEquipped;
    public event Action<int, int> AmmoChanged;
    public event Action<WeaponConfig> Fired;
    public event Action<WeaponConfig> DryFired;
    public event Action<WeaponConfig> WeaponDiscarded;
    public event Action<Vector3, Vector3, bool> HitscanPelletFired;
    public event Action<float> OnSpinningUp;

    private readonly RaycastHit[] _raycastBuffer = new RaycastHit[8];

    private WeaponConfig _currentWeapon;
    private int _currentAmmo;
    private float _fireCooldownTimer;
    private float _spinUpTimer;
    private bool _semiAutoFireQueued;
    private bool _isWaitingEmptyDiscard;
    private int _equipVersion;

    public WeaponConfig CurrentWeapon => _currentWeapon;
    public int CurrentAmmo => _currentAmmo;

    private void OnEnable()
    {
        _inputReader.AttackPressed += HandleAttackPressed;
    }

    private void Start()
    {
        EquipWeapon(_starterWeapon);
    }

    private void Update()
    {
        float deltaTime = Time.deltaTime;

        if (_fireCooldownTimer > 0f)
        {
            _fireCooldownTimer -= deltaTime;
        }

        if (Cursor.lockState != CursorLockMode.Locked)
        {
            ResetSpin();
            _semiAutoFireQueued = false;
            return;
        }

        ProcessTrigger(deltaTime);
    }

    private void OnDisable()
    {
        _inputReader.AttackPressed -= HandleAttackPressed;
    }

    public void EquipWeapon(WeaponConfig newWeapon)
    {
        _equipVersion++;
        _isWaitingEmptyDiscard = false;
        _currentWeapon = newWeapon;
        _currentAmmo = newWeapon.InfiniteAmmo ? -1 : newWeapon.MaxAmmo;
        _fireCooldownTimer = 0f;
        _spinUpTimer = 0f;
        _semiAutoFireQueued = false;

        WeaponEquipped?.Invoke(_currentWeapon);
        AmmoChanged?.Invoke(_currentAmmo, _currentWeapon.MaxAmmo);
    }

    private void HandleAttackPressed()
    {
        if (Cursor.lockState != CursorLockMode.Locked || _isWaitingEmptyDiscard)
        {
            return;
        }

        if (_currentWeapon.FireMode == WeaponFireMode.SemiAuto)
        {
            _semiAutoFireQueued = true;
        }
    }

    private void ProcessTrigger(float deltaTime)
    {
        if (_isWaitingEmptyDiscard)
        {
            return;
        }

        if (_currentWeapon.FireMode == WeaponFireMode.SemiAuto)
        {
            if (_semiAutoFireQueued && _fireCooldownTimer <= 0f)
            {
                _semiAutoFireQueued = false;
                TryFireOrDryFire();
            }

            return;
        }

        if (!_inputReader.IsAttackHeld)
        {
            ResetSpin();
            return;
        }

        if (!_currentWeapon.InfiniteAmmo && _currentAmmo <= 0)
        {
            if (_fireCooldownTimer <= 0f)
            {
                TriggerEmptyShot();
            }

            return;
        }

        if (_currentWeapon.SpinUpTime > 0f && _spinUpTimer < _currentWeapon.SpinUpTime)
        {
            _spinUpTimer = Mathf.Min(_spinUpTimer + deltaTime, _currentWeapon.SpinUpTime);
            OnSpinningUp?.Invoke(_spinUpTimer / _currentWeapon.SpinUpTime);
            return;
        }

        if (_fireCooldownTimer <= 0f)
        {
            ExecuteShot();
        }
    }

    private void ResetSpin()
    {
        if (_spinUpTimer <= 0f)
        {
            return;
        }

        _spinUpTimer = 0f;
        OnSpinningUp?.Invoke(0f);
    }

    private void TryFireOrDryFire()
    {
        if (!_currentWeapon.InfiniteAmmo && _currentAmmo <= 0)
        {
            TriggerEmptyShot();
            return;
        }

        ExecuteShot();
    }

    private void TriggerEmptyShot()
    {
        _isWaitingEmptyDiscard = true;
        ResetSpin();
        DryFired?.Invoke(_currentWeapon);
        DiscardEmptyWeaponAsync(_equipVersion);
    }

    private async void DiscardEmptyWeaponAsync(int equipVersion)
    {
        if (_emptyDiscardDelay > 0f)
        {
            try
            {
                await Awaitable.WaitForSecondsAsync(_emptyDiscardDelay, destroyCancellationToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }

        if (equipVersion != _equipVersion)
        {
            return;
        }

        WeaponDiscarded?.Invoke(_currentWeapon);
        EquipWeapon(_starterWeapon);
    }

    private void ExecuteShot()
    {
        _fireCooldownTimer = _currentWeapon.FireInterval;

        if (_currentWeapon.DeliveryType == WeaponDeliveryType.Hitscan)
        {
            FireHitscan();
        }
        else
        {
            FireProjectile();
        }

        Fired?.Invoke(_currentWeapon);
        ConsumeAmmo();
    }

    private void FireHitscan()
    {
        Vector3 origin = _cameraTransform.position;
        Vector3 baseDirection = _cameraTransform.forward;

        for (int i = 0; i < _currentWeapon.PelletsPerShot; i++)
        {
            Vector3 shotDirection = ApplySpread(baseDirection, _currentWeapon.SpreadAngle);
            int hitCount;

            if (_currentWeapon.HitRadius > 0f)
            {
                hitCount = Physics.SphereCastNonAlloc(
                    origin,
                    _currentWeapon.HitRadius,
                    shotDirection,
                    _raycastBuffer,
                    _currentWeapon.Range,
                    _currentWeapon.HitMask,
                    QueryTriggerInteraction.Ignore);
            }
            else
            {
                hitCount = Physics.RaycastNonAlloc(
                    origin,
                    shotDirection,
                    _raycastBuffer,
                    _currentWeapon.Range,
                    _currentWeapon.HitMask,
                    QueryTriggerInteraction.Ignore);
            }

            if (TryFindClosestValidHit(hitCount, out RaycastHit closestHit))
            {
                HitscanPelletFired?.Invoke(closestHit.point, closestHit.normal, true);

                if (closestHit.collider.TryGetComponent(out IDamageable damageable))
                {
                    DamageInfo info = new DamageInfo(
                        _currentWeapon.Damage,
                        closestHit.point,
                        closestHit.normal,
                        shotDirection * _currentWeapon.KnockbackImpulse,
                        _instigatorRoot);

                    damageable.TakeDamage(info);
                }
            }
            else
            {
                Vector3 missPoint = origin + shotDirection * _currentWeapon.Range;
                HitscanPelletFired?.Invoke(missPoint, -shotDirection, false);
            }
        }
    }

    private bool TryFindClosestValidHit(int hitCount, out RaycastHit closestHit)
    {
        closestHit = default;
        float closestDistance = float.MaxValue;
        bool found = false;

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit candidate = _raycastBuffer[i];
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

    private void FireProjectile()
    {
        Vector3 aimPoint = CalculateAimPoint();
        Vector3 spawnPos = _muzzleTransform.position;
        Vector3 toAim = aimPoint - spawnPos;
        Vector3 baseDirection = toAim.sqrMagnitude > 0.01f ? toAim.normalized : _cameraTransform.forward;

        for (int i = 0; i < _currentWeapon.PelletsPerShot; i++)
        {
            Vector3 shotDirection = ApplySpread(baseDirection, _currentWeapon.SpreadAngle);
            Quaternion rotation = Quaternion.LookRotation(shotDirection);

            Projectile projectile = _projectilePool.Get(_currentWeapon.ProjectilePrefab, spawnPos, rotation);
            projectile.Launch(_currentWeapon, shotDirection, _instigatorRoot);
        }
    }

    private Vector3 CalculateAimPoint()
    {
        Vector3 camPos = _cameraTransform.position;
        Vector3 camForward = _cameraTransform.forward;

        int hitCount = Physics.RaycastNonAlloc(
            camPos,
            camForward,
            _raycastBuffer,
            _currentWeapon.Range,
            _currentWeapon.HitMask,
            QueryTriggerInteraction.Ignore);

        if (TryFindClosestValidHit(hitCount, out RaycastHit aimHit) && aimHit.distance > 1.5f)
        {
            return aimHit.point;
        }

        return camPos + camForward * _currentWeapon.Range;
    }

    private Vector3 ApplySpread(Vector3 direction, float spreadAngle)
    {
        if (spreadAngle <= 0f)
        {
            return direction;
        }

        float yaw = UnityEngine.Random.Range(-spreadAngle, spreadAngle);
        float pitch = UnityEngine.Random.Range(-spreadAngle, spreadAngle);
        return Quaternion.Euler(pitch, yaw, 0f) * direction;
    }

    private void ConsumeAmmo()
    {
        if (_currentWeapon.InfiniteAmmo)
        {
            return;
        }

        _currentAmmo--;
        AmmoChanged?.Invoke(_currentAmmo, _currentWeapon.MaxAmmo);
    }
}
