using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerMovement : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CharacterController _characterController;
    [SerializeField] private Transform _orientationTransform;
    [SerializeField] private Transform _cameraTransform;
    [SerializeField] private MovementConfig _config;
    [SerializeField] private PlayerInputReader _inputReader;
    [SerializeField] private PlayerJumper _jumper;
    [SerializeField] private PlayerWallJumper _wallJumper;
    [SerializeField] private PlayerSlider _slider;
    [SerializeField] private PlayerWeaponController _weaponController;

    private Vector3 _velocity;
    private PhysicsMaterial _currentGroundMaterial;
    private Collider _currentGroundCollider;
    private float _currentWeaponWeight;
    private bool _isNoclip;

    public float HorizontalSpeed => new Vector2(_velocity.x, _velocity.z).magnitude;
    public Vector3 HorizontalVelocity => new Vector3(_velocity.x, 0f, _velocity.z);
    public PhysicsMaterial CurrentGroundMaterial => _currentGroundMaterial;
    public Collider CurrentGroundCollider => _currentGroundCollider;
    public bool IsNoclip => _isNoclip;

    private void OnEnable()
    {
        _weaponController.WeaponEquipped += HandleWeaponEquipped;
    }

    private void Update()
    {
        float deltaTime = Time.deltaTime;
        if (_isNoclip)
        {
            TickNoclipMovement(deltaTime);
            return;
        }

        bool isGrounded = _characterController.isGrounded;

        _jumper.TickTimers(isGrounded, deltaTime);
        _wallJumper.TickTimers(isGrounded, deltaTime);

        Vector3 wishDirection = CalculateWishDirection();

        _config.GetSurfaceInertia(
            _currentGroundMaterial,
            out float acceleration,
            out float deceleration,
            out float slideDeceleration,
            out float maxSpeedMultiplier);

        _config.GetWeightModifiers(
            _currentWeaponWeight,
            out float weightSpeedMult,
            out float weightAccelMult,
            out float weightJumpMult,
            out float weightSlideMult);

        _slider.TickSlide(isGrounded, wishDirection, ref _velocity, slideDeceleration, weightSlideMult, deltaTime);

        if (!_slider.IsSliding)
        {
            if (isGrounded)
            {
                ApplyGroundMovement(
                    wishDirection,
                    acceleration * weightAccelMult,
                    deceleration,
                    maxSpeedMultiplier * weightSpeedMult,
                    deltaTime);
            }
            else
            {
                ApplyAirMovement(wishDirection, weightSpeedMult, weightAccelMult, deltaTime);
            }
        }

        if (_jumper.TryConsumeJump(ref _velocity, _slider.IsSliding, weightJumpMult, out bool shouldCancelSlide))
        {
            if (shouldCancelSlide)
            {
                _slider.ForceStopSlide();
            }

            _wallJumper.ClearBuffer();
        }
        else if (_wallJumper.TryConsumeWallJump(isGrounded, ref _velocity))
        {
            _slider.ForceStopSlide();
        }

        ApplyGravity(isGrounded, deltaTime);

        _characterController.Move(_velocity * deltaTime);

        if (!_characterController.isGrounded)
        {
            _currentGroundMaterial = null;
            _currentGroundCollider = null;
        }
    }

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (hit.normal.y > 0.5f)
        {
            _currentGroundMaterial = hit.collider.sharedMaterial;
            _currentGroundCollider = hit.collider;
            return;
        }

        if (!_characterController.isGrounded && Mathf.Abs(hit.normal.y) <= _config.WallMaxNormalY)
        {
            _wallJumper.RegisterWallHit(hit, _velocity);
        }
    }

    private void OnDisable()
    {
        _weaponController.WeaponEquipped -= HandleWeaponEquipped;
    }

    public void SetNoclip(bool isNoclip)
    {
        _isNoclip = isNoclip;
        _velocity = Vector3.zero;
        _slider.ForceStopSlide();
        _characterController.enabled = !isNoclip;
    }

    private void TickNoclipMovement(float deltaTime)
    {
        Vector2 moveInput = _inputReader.MoveInput;
        Vector3 moveDirection = _cameraTransform.forward * moveInput.y + _cameraTransform.right * moveInput.x;

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.spaceKey.isPressed)
            {
                moveDirection += Vector3.up;
            }

            if (keyboard.leftCtrlKey.isPressed)
            {
                moveDirection += Vector3.down;
            }
        }

        if (moveDirection.sqrMagnitude > 1f)
        {
            moveDirection.Normalize();
        }

        float speed = keyboard != null && keyboard.leftShiftKey.isPressed ? 45f : 20f;
        transform.position += moveDirection * (speed * deltaTime);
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
        float targetMaxSpeed = _config.RunSpeed * maxSpeedMultiplier * MetaProgression.SpeedMultiplier;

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

    private void ApplyAirMovement(
        Vector3 wishDirection,
        float weightSpeedMultiplier,
        float weightAccelMultiplier,
        float deltaTime)
    {
        wishDirection = _wallJumper.FilterAirWishDirection(wishDirection);
        if (wishDirection.sqrMagnitude < 0.01f)
        {
            return;
        }

        Vector3 horizontalVelocity = new Vector3(_velocity.x, 0f, _velocity.z);
        float speedMeta = MetaProgression.SpeedMultiplier;
        float effectiveAirCap = _config.AirSpeedCap * weightSpeedMultiplier * speedMeta;
        float currentSpeedInWishDir = Vector3.Dot(horizontalVelocity, wishDirection);
        float addSpeed = effectiveAirCap - currentSpeedInWishDir;

        if (addSpeed <= 0f)
        {
            return;
        }

        float accelSpeed = _config.AirAcceleration * weightAccelMultiplier * effectiveAirCap * deltaTime;
        if (accelSpeed > addSpeed)
        {
            accelSpeed = addSpeed;
        }

        horizontalVelocity += wishDirection * accelSpeed;

        float newSpeed = horizontalVelocity.magnitude;
        float maxHorizontalSpeed = _config.MaxHorizontalSpeed * speedMeta;
        if (newSpeed > maxHorizontalSpeed)
        {
            horizontalVelocity *= maxHorizontalSpeed / newSpeed;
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

    private void HandleWeaponEquipped(WeaponConfig weapon)
    {
        _currentWeaponWeight = weapon.Weight;
    }
}
