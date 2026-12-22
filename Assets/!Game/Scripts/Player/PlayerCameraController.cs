using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerCameraController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private MovementConfig _config;
    [SerializeField] private PlayerInputReader _inputReader;
    [SerializeField] private PlayerMovement _playerMovement;
    [SerializeField] private PlayerSlider _playerSlider;
    [SerializeField] private PlayerWeaponController _weaponController;
    [SerializeField] private Health _playerHealth;
    [SerializeField] private Transform _playerRootTransform;
    [SerializeField] private Transform _cameraPivotTransform;
    [SerializeField] private Camera _playerCamera;

    [Header("Recoil Return")]
    [SerializeField] private float _recoilReturnSpeed = 16f;
    [SerializeField] private float _maxRecoilPitch = 6f;

    [Header("Damage Shake")]
    [SerializeField] private float _damageShakeIntensity = 3.2f;
    [SerializeField] private float _damageShakeDuration = 0.22f;
    [SerializeField] private float _damageShakeReferenceAmount = 25f;
    [SerializeField] private float _minDamageShakeFactor = 0.45f;

    private float _pitch;
    private float _currentTilt;
    private float _shakeTimer;
    private float _shakeDuration;
    private float _shakeIntensity;
    private float _recoilPitch;
    private Vector3 _shakeOffset;
    private bool _isUiBlocked;

    private void OnEnable()
    {
        _weaponController.Fired += HandleWeaponFired;
        _playerHealth.Damaged += HandlePlayerDamaged;
    }

    private void Start()
    {
        GameSettings.EnsureLoaded();
        _playerCamera.fieldOfView = _config.BaseFov;

        if (!_isUiBlocked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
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
        if (deltaTime <= 0f)
        {
            return;
        }

        UpdateCameraHeight(deltaTime);
        UpdateCameraShake(deltaTime);
        UpdateCameraTilt(deltaTime);
        UpdateDynamicFov(deltaTime);
    }

    private void OnDisable()
    {
        _weaponController.Fired -= HandleWeaponFired;
        _playerHealth.Damaged -= HandlePlayerDamaged;
    }

    public void SetUiBlocked(bool isBlocked)
    {
        _isUiBlocked = isBlocked;

        if (isBlocked)
        {
            _shakeTimer = 0f;
            _shakeOffset = Vector3.zero;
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

    private void HandleWeaponFired(WeaponConfig weapon)
    {
        TriggerShake(weapon.CameraShakeIntensity, weapon.CameraShakeDuration);

        if (weapon.CameraRecoilKick > 0f)
        {
            _recoilPitch = Mathf.Min(_recoilPitch + weapon.CameraRecoilKick, _maxRecoilPitch);
        }
    }

    private void HandlePlayerDamaged(DamageInfo damageInfo)
    {
        float ratio = Mathf.Clamp01(damageInfo.Amount / Mathf.Max(1f, _damageShakeReferenceAmount));
        float factor = Mathf.Lerp(_minDamageShakeFactor, 1f, ratio);
        TriggerShake(_damageShakeIntensity * factor, _damageShakeDuration);
    }

    private void TriggerShake(float intensity, float duration)
    {
        if (duration <= 0f || intensity <= 0f)
        {
            return;
        }

        _shakeDuration = Mathf.Max(_shakeDuration, duration);
        _shakeTimer = Mathf.Max(_shakeTimer, duration);
        _shakeIntensity = Mathf.Max(_shakeIntensity, intensity);
    }

    private void UpdateCameraShake(float deltaTime)
    {
        if (_recoilPitch > 0f)
        {
            _recoilPitch = Mathf.MoveTowards(_recoilPitch, 0f, _recoilReturnSpeed * deltaTime);
        }

        if (_shakeTimer <= 0f)
        {
            _shakeOffset = Vector3.zero;
            _shakeIntensity = 0f;
            _shakeDuration = 0f;
            return;
        }

        _shakeTimer -= deltaTime;
        if (_shakeTimer <= 0f)
        {
            _shakeOffset = Vector3.zero;
            _shakeIntensity = 0f;
            _shakeDuration = 0f;
            return;
        }

        float strength = (_shakeTimer / Mathf.Max(0.001f, _shakeDuration)) * _shakeIntensity;
        _shakeOffset.x = Random.Range(-strength, strength);
        _shakeOffset.y = Random.Range(-strength, strength) * 0.7f;
        _shakeOffset.z = Random.Range(-strength, strength) * 0.5f;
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
        _cameraPivotTransform.localRotation = Quaternion.Euler(
            _pitch - _recoilPitch + _shakeOffset.x,
            _shakeOffset.y,
            _currentTilt + _shakeOffset.z);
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