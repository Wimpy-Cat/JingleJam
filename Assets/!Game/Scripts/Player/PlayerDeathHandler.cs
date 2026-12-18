using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public class PlayerDeathHandler : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Health _playerHealth;

    [Header("Death Transition")]
    [SerializeField] private string _menuSceneName = "scn_main_menu";
    [SerializeField] private float _loadDelay;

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
        ReturnToMenuAsync();
    }

    private async void ReturnToMenuAsync()
    {
        if (_loadDelay > 0f)
        {
            try
            {
                await Awaitable.WaitForSecondsAsync(_loadDelay, destroyCancellationToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }

        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SceneManager.LoadScene(_menuSceneName);
    }
}
