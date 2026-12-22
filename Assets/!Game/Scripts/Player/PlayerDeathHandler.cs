using System;
using UnityEngine;

public class PlayerDeathHandler : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Health _playerHealth;
    [SerializeField] private PlayerGiftWallet _giftWallet;
    [SerializeField] private DeathScreenUi _deathScreenUi;

    [Header("Player Controls")]
    [SerializeField] private PlayerMovement _playerMovement;
    [SerializeField] private PlayerCameraController _cameraController;
    [SerializeField] private PlayerWeaponController _weaponController;
    [SerializeField] private PlayerMeleeAttacker _meleeAttacker;
    [SerializeField] private PlayerInteractor _interactor;

    [Header("Death Transition")]
    [SerializeField] private float _showDelay = 0.5f;

    private bool _isHandlingDeath;

    private void OnEnable()
    {
        _playerHealth.Died += HandleDied;
    }

    private void OnDisable()
    {
        _playerHealth.Died -= HandleDied;
    }

    private void HandleDied()
    {
        if (_isHandlingDeath)
        {
            return;
        }

        _isHandlingDeath = true;
        ShowDeathScreenAsync();
    }

    private async void ShowDeathScreenAsync()
    {
        if (_playerMovement != null)
        {
            _playerMovement.enabled = false;
        }

        _cameraController.SetUiBlocked(true);
        _weaponController.SetUiBlocked(true);
        _meleeAttacker.SetUiBlocked(true);
        _interactor.SetUiBlocked(true);

        if (_showDelay > 0f)
        {
            try
            {
                await Awaitable.WaitForSecondsAsync(_showDelay, destroyCancellationToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }

        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        _deathScreenUi.Show(_giftWallet.TotalCollected);
    }
}
