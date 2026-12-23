using System;
using UnityEngine;

public class PlayerWeaponController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerInputReader _inputReader;
    [SerializeField] private Transform _cameraTransform;
    [SerializeField] private Transform _muzzleTransform;
    [SerializeField] private PlayerWeaponViewModel _weaponViewModel;
    [SerializeField] private ProjectilePool _projectilePool;
    [SerializeField] private GameObject _instigatorRoot;

    [Header("Loadout")]
    [SerializeField] private WeaponConfig _starterWeapon;
    [SerializeField] private float _emptyDiscardDelay = 0.35f;

    [Header("Empty Weapon Throw")]
    [SerializeField] private float _throwSpeed = 26f;
    [SerializeField] private float _throwUpwardBoost = 2.5f;
    [SerializeField] private float _throwGravity = 14f;
    [SerializeField] private float _throwHitRadius = 0.22f;
    [SerializeField] private float _minThrowDamage = 25f;
    [SerializeField] private float _maxThrowDamage = 120f;
    [SerializeField] private float _minThrowKnockback = 8f;
    [SerializeField] private float _maxThrowKnockback = 24f;
    [SerializeField] private Vector3 _throwSpinSpeed = new Vector3(900f, 180f, 0f);
    [SerializeField] private float _throwLifetime = 3f;
    [SerializeField] private LayerMask _throwHitMask = ~0;

    public event Action<WeaponConfig> WeaponEquipped;
    public event Action<WeaponConfig, Material> WeaponSkinApplied;
    public event Action<int, int> AmmoChanged;
    public event Action<int> SlotChanged;
    public event Action<WeaponConfig> Fired;
    public event Action<WeaponConfig> DryFired;
    public event Action<WeaponConfig> WeaponDiscarded;
    public event Action<Vector3, Vector3, Collider> HitscanPelletFired;
    public event Action<float> OnSpinningUp;

    private readonly RaycastHit[] _raycastBuffer = new RaycastHit[8];

    private WeaponConfig _currentWeapon;
    private WeaponConfig _bonusWeapon;
    private Material _bonusSkinMaterial;
    private int _currentAmmo;
    private int _bonusAmmo;
    private int _activeSlotIndex;
    private float _fireCooldownTimer;
    private float _spinUpTimer;
    private bool _semiAutoFireQueued;
    private bool _isWaitingEmptyDiscard;
    private bool _isUiBlocked;
    private int _equipVersion;

    public WeaponConfig CurrentWeapon => _currentWeapon;
    public int CurrentAmmo => _currentAmmo;
    public int ActiveSlotIndex => _activeSlotIndex;
    public WeaponConfig BonusWeapon => _bonusWeapon;
    public Material BonusSkinMaterial => _bonusSkinMaterial;
    public int BonusAmmo => _activeSlotIndex == 1 ? _currentAmmo : _bonusAmmo;
    public bool HasBonusWeapon => _bonusWeapon != null;

    private void OnEnable()
    {
        _inputReader.AttackPressed += HandleAttackPressed;
        _inputReader.Slot1Pressed += HandleSlot1Pressed;
        _inputReader.Slot2Pressed += HandleSlot2Pressed;
    }

    private void Start()
    {
        _activeSlotIndex = 0;
        _bonusWeapon = null;
        _bonusAmmo = 0;
        EquipWeapon(_starterWeapon);
        SlotChanged?.Invoke(_activeSlotIndex);
    }

    private void Update()
    {
        float deltaTime = Time.deltaTime;

        if (_fireCooldownTimer > 0f)
        {
            _fireCooldownTimer -= deltaTime;
        }

        if (_isUiBlocked || Cursor.lockState != CursorLockMode.Locked)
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
        _inputReader.Slot1Pressed -= HandleSlot1Pressed;
        _inputReader.Slot2Pressed -= HandleSlot2Pressed;
    }

    public void EquipWeapon(WeaponConfig newWeapon)
    {
        int ammo = MetaProgression.GetScaledMaxAmmo(newWeapon);
        ApplyWeaponState(newWeapon, ammo);
    }

    public void EquipBonusWeapon(WeaponConfig newWeapon, int ammo, Material skinMaterial = null)
    {
        _bonusWeapon = newWeapon;
        _bonusSkinMaterial = skinMaterial;
        _bonusAmmo = newWeapon.InfiniteAmmo ? -1 : ammo;
        _activeSlotIndex = 1;
        ApplyWeaponState(_bonusWeapon, _bonusAmmo);
        WeaponSkinApplied?.Invoke(_bonusWeapon, _bonusSkinMaterial);
        SlotChanged?.Invoke(_activeSlotIndex);
    }

    public WeaponSlotEntry SwapBonusWeapon(WeaponConfig incomingWeapon, int incomingAmmo, Material incomingSkinMaterial = null)
    {
        int outgoingAmmo = _activeSlotIndex == 1 ? _currentAmmo : _bonusAmmo;
        WeaponSlotEntry previous = new WeaponSlotEntry(_bonusWeapon, outgoingAmmo, _bonusSkinMaterial);

        _bonusWeapon = incomingWeapon;
        _bonusSkinMaterial = incomingSkinMaterial;
        _bonusAmmo = incomingWeapon.InfiniteAmmo ? -1 : incomingAmmo;
        _activeSlotIndex = 1;
        ApplyWeaponState(_bonusWeapon, _bonusAmmo);
        WeaponSkinApplied?.Invoke(_bonusWeapon, _bonusSkinMaterial);
        SlotChanged?.Invoke(_activeSlotIndex);
        return previous;
    }

    public void SwitchToSlot(int slotIndex)
    {
        if (_isWaitingEmptyDiscard || slotIndex == _activeSlotIndex)
        {
            return;
        }

        if (slotIndex == 0)
        {
            if (_activeSlotIndex == 1 && _bonusWeapon != null)
            {
                _bonusAmmo = _currentAmmo;
            }

            _activeSlotIndex = 0;
            ApplyWeaponState(_starterWeapon, -1);
            WeaponSkinApplied?.Invoke(_starterWeapon, null);
            SlotChanged?.Invoke(_activeSlotIndex);
            return;
        }

        if (slotIndex == 1 && _bonusWeapon != null)
        {
            _activeSlotIndex = 1;
            ApplyWeaponState(_bonusWeapon, _bonusAmmo);
            WeaponSkinApplied?.Invoke(_bonusWeapon, _bonusSkinMaterial);
            SlotChanged?.Invoke(_activeSlotIndex);
        }
    }

    public void ApplyFireLock(float duration)
    {
        if (duration <= 0f)
        {
            return;
        }

        _fireCooldownTimer = Mathf.Max(_fireCooldownTimer, duration);
    }

    public void SetUiBlocked(bool isBlocked)
    {
        _isUiBlocked = isBlocked;

        if (isBlocked)
        {
            ResetSpin();
            _semiAutoFireQueued = false;
        }
    }

    public void RefillAllAmmo()
    {
        if (_bonusWeapon != null && !_bonusWeapon.InfiniteAmmo)
        {
            _bonusAmmo = MetaProgression.GetScaledMaxAmmo(_bonusWeapon);
        }

        if (_currentWeapon != null && !_currentWeapon.InfiniteAmmo)
        {
            int scaledMax = MetaProgression.GetScaledMaxAmmo(_currentWeapon);
            _currentAmmo = scaledMax;
            AmmoChanged?.Invoke(_currentAmmo, scaledMax);
        }
    }

    private void ApplyWeaponState(WeaponConfig weapon, int ammo)
    {
        _equipVersion++;
        _isWaitingEmptyDiscard = false;
        _currentWeapon = weapon;
        _currentAmmo = ammo;
        _fireCooldownTimer = 0f;
        _spinUpTimer = 0f;
        _semiAutoFireQueued = false;

        WeaponEquipped?.Invoke(_currentWeapon);
        AmmoChanged?.Invoke(_currentAmmo, MetaProgression.GetScaledMaxAmmo(_currentWeapon));
    }

    private void HandleSlot1Pressed()
    {
        if (_isUiBlocked)
        {
            return;
        }

        SwitchToSlot(0);
    }

    private void HandleSlot2Pressed()
    {
        if (_isUiBlocked)
        {
            return;
        }

        SwitchToSlot(1);
    }

    private void HandleAttackPressed()
    {
        if (_isUiBlocked || Cursor.lockState != CursorLockMode.Locked || _isWaitingEmptyDiscard)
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
        ThrowEmptyWeapon(_currentWeapon, _bonusSkinMaterial);
        WeaponDiscarded?.Invoke(_currentWeapon);
        DiscardEmptyWeaponAsync(_equipVersion);
    }

    private void ThrowEmptyWeapon(WeaponConfig weapon, Material skinMaterial)
    {
        Vector3 spawnPos = GetMuzzleTransform().position;
        Vector3 aimPoint = CalculateAimPoint();
        Vector3 toAim = aimPoint - spawnPos;
        Vector3 direction = toAim.sqrMagnitude > 0.01f ? toAim.normalized : _cameraTransform.forward;

        GameObject thrownGo = new GameObject($"Thrown_{weapon.WeaponName}");
        thrownGo.transform.position = spawnPos;
        thrownGo.transform.rotation = Quaternion.LookRotation(direction);

        float damageMult = MetaProgression.DamageMultiplier;
        ThrownWeaponProjectile projectile = thrownGo.AddComponent<ThrownWeaponProjectile>();
        projectile.Initialize(
            weapon,
            skinMaterial,
            direction,
            _throwSpeed,
            _throwUpwardBoost,
            _throwGravity,
            _throwHitRadius,
            _minThrowDamage * damageMult,
            _maxThrowDamage * damageMult,
            _minThrowKnockback,
            _maxThrowKnockback,
            _throwHitMask,
            _instigatorRoot,
            _throwSpinSpeed,
            _throwLifetime);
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

        _bonusWeapon = null;
        _bonusSkinMaterial = null;
        _bonusAmmo = 0;
        _activeSlotIndex = 0;
        ApplyWeaponState(_starterWeapon, -1);
        WeaponSkinApplied?.Invoke(_starterWeapon, null);
        SlotChanged?.Invoke(_activeSlotIndex);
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
                HitscanPelletFired?.Invoke(closestHit.point, closestHit.normal, closestHit.collider);

                if (closestHit.collider.TryGetComponent(out IDamageable damageable))
                {
                    DamageInfo info = new DamageInfo(
                        _currentWeapon.Damage * MetaProgression.DamageMultiplier,
                        closestHit.point,
                        closestHit.normal,
                        shotDirection * _currentWeapon.KnockbackImpulse,
                        _instigatorRoot,
                        _currentWeapon.KillHealMultiplier,
                        _currentWeapon.HitReaction,
                        _currentWeapon.HitReactionDuration,
                        _currentWeapon.SlowSpeedMultiplier);

                    damageable.TakeDamage(info);
                }
            }
            else
            {
                Vector3 missPoint = origin + shotDirection * _currentWeapon.Range;
                HitscanPelletFired?.Invoke(missPoint, -shotDirection, null);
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
        Vector3 spawnPos = GetMuzzleTransform().position;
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

    private Transform GetMuzzleTransform()
    {
        if (_weaponViewModel != null && _weaponViewModel.ActiveMuzzleTransform != null)
        {
            return _weaponViewModel.ActiveMuzzleTransform;
        }

        return _muzzleTransform;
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
