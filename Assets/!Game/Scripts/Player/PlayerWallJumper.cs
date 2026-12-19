using System;
using UnityEngine;

public class PlayerWallJumper : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private MovementConfig _config;
    [SerializeField] private PlayerInputReader _inputReader;

    public event Action<Vector3> WallJumped;

    private Vector3 _wallNormal;
    private Vector3 _lastWallNormal;
    private Vector3 _wallHitPoint;
    private Collider _lastWallCollider;
    private PhysicsMaterial _lastWallMaterial;
    private Vector3 _incomingDirection;
    private float _wallContactTimer;
    private float _wallJumpBufferTimer;
    private float _wallJumpCooldownTimer;
    private float _wallJumpLockTimer;
    private int _consecutiveWallJumps;
    private bool _hasIncomingDirection;

    public Vector3 LastWallNormal => _lastWallNormal;
    public Vector3 LastWallHitPoint => _wallHitPoint;
    public Collider LastWallCollider => _lastWallCollider;
    public PhysicsMaterial LastWallMaterial => _lastWallMaterial;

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
        if (_wallJumpCooldownTimer > 0f)
        {
            _wallJumpCooldownTimer -= deltaTime;

            if (_wallJumpCooldownTimer <= 0f)
            {
                _wallJumpCooldownTimer = 0f;
                _consecutiveWallJumps = 0;
            }
        }

        if (_wallJumpLockTimer > 0f)
        {
            _wallJumpLockTimer -= deltaTime;
        }

        if (isGrounded)
        {
            _wallContactTimer = 0f;
            _wallJumpLockTimer = 0f;
            _hasIncomingDirection = false;

            if (_wallJumpCooldownTimer <= 0f)
            {
                _consecutiveWallJumps = 0;
            }
        }
        else if (_wallContactTimer > 0f)
        {
            _wallContactTimer -= deltaTime;

            if (_wallContactTimer <= 0f)
            {
                _hasIncomingDirection = false;
            }
        }

        if (_wallJumpBufferTimer > 0f)
        {
            _wallJumpBufferTimer -= deltaTime;
        }
    }

    public void RegisterWallHit(ControllerColliderHit hit, Vector3 currentVelocity)
    {
        int hitLayerMask = 1 << hit.gameObject.layer;
        if ((_config.WallMask.value & hitLayerMask) == 0)
        {
            return;
        }

        Vector3 horizontalNormal = new Vector3(hit.normal.x, 0f, hit.normal.z);
        if (horizontalNormal.sqrMagnitude < 0.001f)
        {
            return;
        }

        horizontalNormal.Normalize();
        _wallNormal = horizontalNormal;
        _wallHitPoint = hit.point;
        _lastWallCollider = hit.collider;
        _lastWallMaterial = hit.collider.sharedMaterial;
        _wallContactTimer = _config.WallJumpWindow;

        Vector3 horizontalVelocity = new Vector3(currentVelocity.x, 0f, currentVelocity.z);
        if (horizontalVelocity.sqrMagnitude > 0.01f)
        {
            Vector3 velocityDir = horizontalVelocity.normalized;
            if (Vector3.Dot(velocityDir, _wallNormal) < -0.05f)
            {
                _incomingDirection = velocityDir;
                _hasIncomingDirection = true;
            }
        }
    }

    public void ClearBuffer()
    {
        _wallJumpBufferTimer = 0f;
    }

    public Vector3 FilterAirWishDirection(Vector3 wishDirection)
    {
        if (_wallJumpLockTimer <= 0f)
        {
            return wishDirection;
        }

        float intoWallDot = Vector3.Dot(wishDirection, _lastWallNormal);
        if (intoWallDot < 0f)
        {
            wishDirection -= _lastWallNormal * intoWallDot;
        }

        return wishDirection;
    }

    public bool TryConsumeWallJump(bool isGrounded, ref Vector3 velocity)
    {
        if (isGrounded || _wallJumpCooldownTimer > 0f || _wallContactTimer <= 0f || _wallJumpBufferTimer <= 0f)
        {
            return false;
        }

        Vector3 bounceDirection = CalculateBounceDirection();
        float currentHorizontalSpeed = new Vector2(velocity.x, velocity.z).magnitude;
        float targetSpeed = Mathf.Max(currentHorizontalSpeed + _config.WallJumpSpeedGain, _config.WallJumpHorizontalSpeed);
        targetSpeed = Mathf.Min(targetSpeed, _config.MaxHorizontalSpeed);

        velocity.x = bounceDirection.x * targetSpeed;
        velocity.z = bounceDirection.z * targetSpeed;
        velocity.y = _config.WallJumpVerticalForce;

        _wallContactTimer = 0f;
        _wallJumpBufferTimer = 0f;
        _hasIncomingDirection = false;
        _lastWallNormal = _wallNormal;
        _wallJumpLockTimer = _config.WallJumpAirControlLock;

        _consecutiveWallJumps++;
        if (_consecutiveWallJumps >= _config.MaxConsecutiveWallJumps)
        {
            _wallJumpCooldownTimer = _config.WallJumpCooldown;
        }

        WallJumped?.Invoke(bounceDirection);
        return true;
    }

    private void HandleJumpPressed()
    {
        _wallJumpBufferTimer = _config.WallJumpBufferTime;
    }

    private Vector3 CalculateBounceDirection()
    {
        if (!_hasIncomingDirection)
        {
            return _wallNormal;
        }

        Vector3 reflected = Vector3.Reflect(_incomingDirection, _wallNormal);
        reflected.y = 0f;

        if (reflected.sqrMagnitude < 0.001f)
        {
            return _wallNormal;
        }

        reflected.Normalize();

        float normalDot = Vector3.Dot(reflected, _wallNormal);
        if (normalDot < _config.WallJumpMinNormalDot)
        {
            reflected = (_wallNormal * _config.WallJumpMinNormalDot + (reflected - _wallNormal * normalDot)).normalized;
        }

        return reflected;
    }
}