using UnityEngine;

public class CrosshairReticle : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerWeaponController _weaponController;
    [SerializeField] private RectTransform _dotRect;

    private float _baseSize = 6f;
    private float _bloomPerShot = 8f;
    private float _maxSize = 32f;
    private float _returnSpeed = 12f;
    private float _currentSize = 6f;

    private void OnEnable()
    {
        _weaponController.WeaponEquipped += HandleWeaponEquipped;
        _weaponController.Fired += HandleWeaponFired;
    }

    private void Start()
    {
        if (_weaponController.CurrentWeapon != null)
        {
            ApplyWeaponSettings(_weaponController.CurrentWeapon, true);
        }
    }

    private void Update()
    {
        if (Mathf.Approximately(_currentSize, _baseSize))
        {
            return;
        }

        _currentSize = Mathf.Lerp(_currentSize, _baseSize, _returnSpeed * Time.deltaTime);
        if (Mathf.Abs(_currentSize - _baseSize) < 0.05f)
        {
            _currentSize = _baseSize;
        }

        ApplySize(_currentSize);
    }

    private void OnDisable()
    {
        _weaponController.WeaponEquipped -= HandleWeaponEquipped;
        _weaponController.Fired -= HandleWeaponFired;
    }

    private void HandleWeaponEquipped(WeaponConfig weapon)
    {
        ApplyWeaponSettings(weapon, false);
    }

    private void HandleWeaponFired(WeaponConfig weapon)
    {
        _currentSize = Mathf.Min(_maxSize, _currentSize + _bloomPerShot);
        ApplySize(_currentSize);
    }

    private void ApplyWeaponSettings(WeaponConfig weapon, bool immediate)
    {
        _baseSize = weapon.CrosshairBaseSize;
        _bloomPerShot = weapon.CrosshairBloomPerShot;
        _maxSize = weapon.CrosshairMaxSize;
        _returnSpeed = weapon.CrosshairReturnSpeed;

        if (immediate || _currentSize < _baseSize)
        {
            _currentSize = _baseSize;
            ApplySize(_currentSize);
        }
    }

    private void ApplySize(float size)
    {
        _dotRect.sizeDelta = new Vector2(size, size);
    }
}
