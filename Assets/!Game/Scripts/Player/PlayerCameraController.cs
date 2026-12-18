using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerCameraController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private MovementConfig _config;
    [SerializeField] private PlayerInputReader _inputReader;
    [SerializeField] private PlayerMovement _playerMovement;
    [SerializeField] private PlayerSlider _playerSlider;
    [SerializeField] private Transform _playerRootTransform;
    [SerializeField] private Transform _cameraPivotTransform;
    [SerializeField] private Camera _playerCamera;

    private float _pitch;
    private float _currentTilt;
    private bool _isUiBlocked;

    private void Start()
    {
        GameSettings.EnsureLoaded();
        _playerCamera.fieldOfView = _config.BaseFov;
    }

    private void Update()
    {
        if (!_isUiBlocked)
        {
            HandleWebCursorLock();
        }

        if (_isUiBlocked || Cursor.lockState != CursorLockMode.Locked)
        {
            return;
        }

        UpdateMouseLook();
    }

    private void LateUpdate()
    {
        float deltaTime = Time.deltaTime;
        UpdateCameraHeight(deltaTime);
        UpdateCameraTilt(deltaTime);
        UpdateDynamicFov(deltaTime);
    }

    public void SetUiBlocked(bool isBlocked)
    {
        _isUiBlocked = isBlocked;

        if (isBlocked)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return;
        }

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void HandleWebCursorLock()
    {
        if (Mouse.current == null)
        {
            return;
        }

        if (Cursor.lockState != CursorLockMode.Locked && Mouse.current.leftButton.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void UpdateMouseLook()
    {
        Vector2 lookInput = _inputReader.LookInput;
        float sensitivity = _config.LookSensitivity * GameSettings.MouseSensitivity;
        float mouseX = lookInput.x * sensitivity;
        float mouseY = lookInput.y * sensitivity;

        _playerRootTransform.Rotate(Vector3.up * mouseX);

        _pitch += GameSettings.InvertY ? mouseY : -mouseY;
        _pitch = Mathf.Clamp(_pitch, -_config.MaxPitchAngle, _config.MaxPitchAngle);
    }

    private void UpdateCameraHeight(float deltaTime)
    {
        float targetY = _playerSlider.IsSliding ? _config.SlideCameraY : _config.StandingCameraY;
        Vector3 localPos = _cameraPivotTransform.localPosition;
        localPos.y = Mathf.Lerp(localPos.y, targetY, _config.HeightTransitionSpeed * deltaTime);
        _cameraPivotTransform.localPosition = localPos;
    }

    private void UpdateCameraTilt(float deltaTime)
    {
        float strafeInput = _inputReader.MoveInput.x;
        float targetTilt = -strafeInput * _config.StrafeTiltAngle;

        if (_playerSlider.IsSliding)
        {
            float slideSign = Mathf.Abs(strafeInput) > 0.1f ? -Mathf.Sign(strafeInput) : 1f;
            targetTilt = slideSign * _config.SlideTiltAngle;
        }

        _currentTilt = Mathf.Lerp(_currentTilt, targetTilt, _config.TiltSpeed * deltaTime);
        _cameraPivotTransform.localRotation = Quaternion.Euler(_pitch, 0f, _currentTilt);
    }

    private void UpdateDynamicFov(float deltaTime)
    {
        float speedRatio = Mathf.Clamp01(
            (_playerMovement.HorizontalSpeed - _config.RunSpeed) /
            Mathf.Max(0.01f, _config.MaxHorizontalSpeed - _config.RunSpeed));

        float targetFov = _config.BaseFov + speedRatio * _config.MaxSpeedFovBonus;
        _playerCamera.fieldOfView = Mathf.Lerp(_playerCamera.fieldOfView, targetFov, _config.FovLerpSpeed * deltaTime);
    }
}