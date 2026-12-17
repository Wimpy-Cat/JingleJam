using System;
using UnityEngine;

public class PlayerJumper : MonoBehaviour
{
    [SerializeField] private MovementConfig _config;
    [SerializeField] private PlayerInputReader _inputReader;

    public event Action Jumped;
    public event Action Landed;

    private float _coyoteTimer;
    private float _jumpBufferTimer;
    private float _bhopWindowTimer;
    private bool _wasGrounded;

    public bool ShouldPreserveMomentum => _bhopWindowTimer > 0f && _jumpBufferTimer > 0f;

    private void OnEnable()
    {
        _inputReader.JumpPressed += HandleJumpPressed;
    }

    private void OnDisable()
    {
        _inputReader.JumpPressed -= HandleJumpPressed;
    }

    public void TickTimers(bool isGrounded, float deltaTime)
    {
        if (isGrounded)
        {
            _coyoteTimer = _config.CoyoteTime;
        }
        else
        {
            _coyoteTimer -= deltaTime;
        }

        if (_jumpBufferTimer > 0f)
        {
            _jumpBufferTimer -= deltaTime;
        }

        if (_bhopWindowTimer > 0f)
        {
            _bhopWindowTimer -= deltaTime;
        }

        if (isGrounded && !_wasGrounded)
        {
            _bhopWindowTimer = _config.BhopWindowTime;
            Landed?.Invoke();
        }

        _wasGrounded = isGrounded;
    }

    public bool TryConsumeJump(ref Vector3 velocity, bool isSliding, float jumpMultiplier, out bool shouldCancelSlide)
    {
        if (_jumpBufferTimer <= 0f || _coyoteTimer <= 0f)
        {
            shouldCancelSlide = false;
            return false;
        }

        if (isSliding || _bhopWindowTimer > 0f)
        {
            Vector3 horizontalVelocity = new Vector3(velocity.x, 0f, velocity.z);
            float currentSpeed = horizontalVelocity.magnitude;

            if (currentSpeed > 0.01f)
            {
                float boostedSpeed = Mathf.Min(currentSpeed + _config.BhopSpeedGain, _config.MaxHorizontalSpeed);
                horizontalVelocity *= boostedSpeed / currentSpeed;
                velocity.x = horizontalVelocity.x;
                velocity.z = horizontalVelocity.z;
            }
        }

        shouldCancelSlide = isSliding;
        velocity.y = _config.JumpForce * jumpMultiplier;

        _jumpBufferTimer = 0f;
        _coyoteTimer = 0f;
        _bhopWindowTimer = 0f;

        Jumped?.Invoke();
        return true;
    }

    private void HandleJumpPressed()
    {
        _jumpBufferTimer = _config.JumpBufferTime;
    }
}
