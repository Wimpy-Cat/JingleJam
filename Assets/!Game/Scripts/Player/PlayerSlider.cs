using System;
using UnityEngine;

public class PlayerSlider : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private MovementConfig _config;
    [SerializeField] private PlayerInputReader _inputReader;
    [SerializeField] private CharacterController _characterController;
    [SerializeField] private Transform _orientationTransform;
    [SerializeField] private Transform _playerRootTransform;

    public event Action<bool> SlideStateChanged;

    private bool _isSliding;
    private float _slideCooldownTimer;

    public bool IsSliding => _isSliding;

    public void TickSlide(
        bool isGrounded,
        Vector3 wishDirection,
        ref Vector3 velocity,
        float slideDeceleration,
        float slideSpeedMultiplier,
        float deltaTime)
    {
        if (!_isSliding && _slideCooldownTimer > 0f)
        {
            _slideCooldownTimer -= deltaTime;
        }

        UpdateSlideState(isGrounded, wishDirection, slideSpeedMultiplier, ref velocity);
        UpdateColliderHeight(deltaTime);

        if (!_isSliding)
        {
            return;
        }

        ApplySlideVelocity(wishDirection, ref velocity, slideDeceleration, deltaTime);
    }

    public void ForceStopSlide()
    {
        if (!_isSliding)
        {
            return;
        }

        _isSliding = false;
        _slideCooldownTimer = _config.SlideCooldown;
        SlideStateChanged?.Invoke(false);
    }

    private void UpdateSlideState(
        bool isGrounded,
        Vector3 wishDirection,
        float slideSpeedMultiplier,
        ref Vector3 velocity)
    {
        bool wantsSlide = _inputReader.IsSlideHeld;

        if (wantsSlide && isGrounded && !_isSliding && _slideCooldownTimer <= 0f)
        {
            StartSlide(wishDirection, slideSpeedMultiplier, ref velocity);
            return;
        }

        if (!_isSliding)
        {
            return;
        }

        float horizontalSpeed = new Vector2(velocity.x, velocity.z).magnitude;
        bool stoppedBySpeed = horizontalSpeed < _config.SlideMinSpeed;
        bool stoppedByInput = !wantsSlide && CanStandUp();

        if (!isGrounded || stoppedBySpeed || stoppedByInput)
        {
            ForceStopSlide();
        }
    }

    private void StartSlide(Vector3 wishDirection, float slideSpeedMultiplier, ref Vector3 velocity)
    {
        _isSliding = true;

        Vector3 horizontalVelocity = new Vector3(velocity.x, 0f, velocity.z);
        Vector3 slideDirection;

        if (wishDirection.sqrMagnitude > 0.01f)
        {
            slideDirection = wishDirection.normalized;
        }
        else if (horizontalVelocity.sqrMagnitude > 0.01f)
        {
            slideDirection = horizontalVelocity.normalized;
        }
        else
        {
            slideDirection = _orientationTransform.forward;
        }

        float currentSpeed = horizontalVelocity.magnitude;
        float initialSlideSpeed = _config.SlideInitialSpeed * slideSpeedMultiplier;
        float targetSpeed = Mathf.Clamp(currentSpeed, initialSlideSpeed, _config.MaxHorizontalSpeed);

        velocity.x = slideDirection.x * targetSpeed;
        velocity.z = slideDirection.z * targetSpeed;

        SlideStateChanged?.Invoke(true);
    }

    private void ApplySlideVelocity(
        Vector3 wishDirection,
        ref Vector3 velocity,
        float slideDeceleration,
        float deltaTime)
    {
        Vector3 horizontalVelocity = new Vector3(velocity.x, 0f, velocity.z);

        if (wishDirection.sqrMagnitude > 0.01f)
        {
            horizontalVelocity += wishDirection * (_config.SlideSteerControl * deltaTime);
        }

        float speed = horizontalVelocity.magnitude;
        float newSpeed = Mathf.MoveTowards(speed, 0f, slideDeceleration * deltaTime);

        if (speed > 0.001f)
        {
            horizontalVelocity *= newSpeed / speed;
        }

        velocity.x = horizontalVelocity.x;
        velocity.z = horizontalVelocity.z;
    }

    private void UpdateColliderHeight(float deltaTime)
    {
        float targetHeight = _isSliding ? _config.SlideHeight : _config.StandingHeight;
        float currentHeight = _characterController.height;

        if (Mathf.Abs(currentHeight - targetHeight) < 0.001f)
        {
            return;
        }

        float newHeight = Mathf.Lerp(currentHeight, targetHeight, _config.HeightTransitionSpeed * deltaTime);
        _characterController.height = newHeight;

        Vector3 center = _characterController.center;
        center.y = newHeight * 0.5f;
        _characterController.center = center;
    }

    private bool CanStandUp()
    {
        float radius = _characterController.radius * 0.95f;
        float checkDistance = _config.StandingHeight - _config.SlideHeight;
        Vector3 origin = _playerRootTransform.position + Vector3.up * (_config.SlideHeight - radius);

        bool hasCeiling = Physics.SphereCast(
            origin,
            radius,
            Vector3.up,
            out RaycastHit _,
            checkDistance,
            _config.CeilingMask,
            QueryTriggerInteraction.Ignore);

        return !hasCeiling;
    }
}