using TMPro;
using UnityEngine;

public class PlayerHudPresenter : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Health _playerHealth;
    [SerializeField] private PlayerWeaponController _weaponController;

    [Header("HUD Elements")]
    [SerializeField] private FlipClockCounter _healthCounter;
    [SerializeField] private FlipClockCounter _ammoCounter;
    [SerializeField] private TextMeshProUGUI _weaponNameText;

    private void OnEnable()
    {
        _playerHealth.HealthChanged += HandleHealthChanged;
        _weaponController.WeaponEquipped += HandleWeaponEquipped;
        _weaponController.AmmoChanged += HandleAmmoChanged;
    }

    private void Start()
    {
        _healthCounter.SetValue(Mathf.CeilToInt(_playerHealth.CurrentHealth));

        if (_weaponController.CurrentWeapon != null)
        {
            HandleWeaponEquipped(_weaponController.CurrentWeapon);
            HandleAmmoChanged(_weaponController.CurrentAmmo, _weaponController.CurrentWeapon.MaxAmmo);
        }
    }

    private void OnDisable()
    {
        _playerHealth.HealthChanged -= HandleHealthChanged;
        _weaponController.WeaponEquipped -= HandleWeaponEquipped;
        _weaponController.AmmoChanged -= HandleAmmoChanged;
    }

    private void HandleHealthChanged(float current, float max)
    {
        _healthCounter.SetValue(Mathf.CeilToInt(current));
    }

    private void HandleWeaponEquipped(WeaponConfig weapon)
    {
        if (_weaponNameText != null)
        {
            _weaponNameText.SetText(weapon.WeaponName);
        }

        if (weapon.InfiniteAmmo)
        {
            _ammoCounter.SetInfinite();
            _ammoCounter.SetAlertState(false);
        }
    }

    private void HandleAmmoChanged(int current, int max)
    {
        if (current < 0)
        {
            _ammoCounter.SetInfinite();
            _ammoCounter.SetAlertState(false);
            return;
        }

        _ammoCounter.SetValue(current);
        _ammoCounter.SetAlertState(current == 0);
    }
}
