using UnityEngine;

public class PlayerMovement : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CharacterController _characterController;
    [SerializeField] private Transform _orientationTransform;
    [SerializeField] private MovementConfig _config;
    [SerializeField] private PlayerInputReader _inputReader;
    [SerializeField] private PlayerJumper _jumper;
    [SerializeField] private PlayerSlider _slider;

    private Vector3 _velocity;
    private PhysicsMaterial _currentGroundMaterial;

    public float HorizontalSpeed => new Vector2(_velocity.x, _velocity.z).magnitude;

    private void Update()
    {
        float deltaTime = Time.deltaTime;
        bool isGrounded = _characterController.isGrounded;

        _jumper.TickTimers(isGrounded, deltaTime);

        Vector3 wishDirection = CalculateWishDirection();

        _config.GetSurfaceInertia(
            _currentGroundMaterial,
            out float acceleration,
            out float deceleration,
            out float slideDeceleration,
            out float maxSpeedMultiplier);

        _slider.TickSlide(isGrounded, wishDirection, ref _velocity, slideDeceleration, deltaTime);

        if (!_slider.IsSliding)
        {
            if (isGrounded)
            {
                ApplyGroundMovement(wishDirection, acceleration, deceleration, maxSpeedMultiplier, deltaTime);
            }
            else
            {
                ApplyAirMovement(wishDirection, deltaTime);
            }
        }

        if (_jumper.TryConsumeJump(ref _velocity, _slider.IsSliding, out bool shouldCancelSlide))
        {
            if (shouldCancelSlide)
            {
                _slider.ForceStopSlide();
            }
        }

        ApplyGravity(isGrounded, deltaTime);

        _characterController.Move(_velocity * deltaTime);

        if (!_characterController.isGrounded)
        {
            _currentGroundMaterial = null;
        }
    }

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (hit.normal.y > 0.5f)
        {
            _currentGroundMaterial = hit.collider.sharedMaterial;
        }
    }

    private Vector3 CalculateWishDirection()
    {
        Vector2 moveInput = _inputReader.MoveInput;
        Vector3 forward = _orientationTransform.forward;
        Vector3 right = _orientationTransform.right;
        forward.y = 0f;
        right.y = 0f;
        forward.Normalize();
        right.Normalize();

        Vector3 direction = forward * moveInput.y + right * moveInput.x;
        if (direction.sqrMagnitude > 1f)
        {
            direction.Normalize();
        }

        return direction;
    }

    private void ApplyGroundMovement(
        Vector3 wishDirection,
        float acceleration,
        float deceleration,
        float maxSpeedMultiplier,
        float deltaTime)
    {
        if (_jumper.ShouldPreserveMomentum)
        {
            return;
        }

        Vector3 horizontalVelocity = new Vector3(_velocity.x, 0f, _velocity.z);
        float targetMaxSpeed = _config.RunSpeed * maxSpeedMultiplier;

        if (wishDirection.sqrMagnitude > 0.01f)
        {
            Vector3 targetVelocity = wishDirection * targetMaxSpeed;
            horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, targetVelocity, acceleration * deltaTime);
        }
        else
        {
            horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, Vector3.zero, deceleration * deltaTime);
        }

        _velocity.x = horizontalVelocity.x;
        _velocity.z = horizontalVelocity.z;
    }

    private void ApplyAirMovement(Vector3 wishDirection, float deltaTime)
    {
        if (wishDirection.sqrMagnitude < 0.01f)
        {
            return;
        }

        Vector3 horizontalVelocity = new Vector3(_velocity.x, 0f, _velocity.z);
        float currentSpeedInWishDir = Vector3.Dot(horizontalVelocity, wishDirection);
        float addSpeed = _config.AirSpeedCap - currentSpeedInWishDir;

        if (addSpeed <= 0f)
        {
            return;
        }

        float accelSpeed = _config.AirAcceleration * _config.AirSpeedCap * deltaTime;
        if (accelSpeed > addSpeed)
        {
            accelSpeed = addSpeed;
        }

        horizontalVelocity += wishDirection * accelSpeed;

        float newSpeed = horizontalVelocity.magnitude;
        if (newSpeed > _config.MaxHorizontalSpeed)
        {
            horizontalVelocity *= _config.MaxHorizontalSpeed / newSpeed;
        }

        _velocity.x = horizontalVelocity.x;
        _velocity.z = horizontalVelocity.z;
    }

    private void ApplyGravity(bool isGrounded, float deltaTime)
    {
        if (isGrounded && _velocity.y < 0f)
        {
            _velocity.y = _config.GroundedDownForce;
            return;
        }

        _velocity.y -= _config.Gravity * deltaTime;
    }
}
