using UnityEngine;

[CreateAssetMenu(fileName = "data_movement_config", menuName = "Data/Player/MovementConfig")]
public class MovementConfig : ScriptableObject
{
    [Header("Run & Inertia (Default Surface)")]
    [SerializeField] private float _runSpeed = 15f;
    [SerializeField] private float _defaultGroundAcceleration = 85f;
    [SerializeField] private float _defaultGroundDeceleration = 55f;
    [SerializeField] private float _defaultSlideDeceleration = 9f;
    [SerializeField] private SurfaceInertiaProfile[] _surfaceProfiles;

    [Header("Air & Bunnyhop")]
    [SerializeField] private float _airAcceleration = 28f;
    [SerializeField] private float _airSpeedCap = 15f;
    [SerializeField] private float _bhopSpeedGain = 1.8f;
    [SerializeField] private float _bhopWindowTime = 0.12f;
    [SerializeField] private float _maxHorizontalSpeed = 32f;

    [Header("Jump & Gravity")]
    [SerializeField] private float _jumpForce = 11.5f;
    [SerializeField] private float _gravity = 30f;
    [SerializeField] private float _coyoteTime = 0.12f;
    [SerializeField] private float _jumpBufferTime = 0.14f;
    [SerializeField] private float _groundedDownForce = -2f;

    [Header("Wall Jump")]
    [SerializeField] private float _wallJumpWindow = 0.18f;
    [SerializeField] private float _wallJumpBufferTime = 0.14f;
    [SerializeField] private float _wallJumpVerticalForce = 12f;
    [SerializeField] private float _wallJumpHorizontalSpeed = 16f;
    [SerializeField] private float _wallJumpSpeedGain = 2f;
    [SerializeField] private float _wallJumpMinNormalDot = 0.25f;
    [SerializeField] private float _wallMaxNormalY = 0.25f;
    [SerializeField] private int _maxConsecutiveWallJumps = 2;
    [SerializeField] private float _wallJumpCooldown = 0.75f;
    [SerializeField] private float _wallJumpAirControlLock = 0.22f;
    [SerializeField] private LayerMask _wallMask = ~0;

    [Header("Slide")]
    [SerializeField] private float _slideInitialSpeed = 22f;
    [SerializeField] private float _slideMinSpeed = 6f;
    [SerializeField] private float _slideSteerControl = 12f;
    [SerializeField] private float _slideCooldown = 0.6f;
    [SerializeField] private float _standingHeight = 2f;
    [SerializeField] private float _slideHeight = 1f;
    [SerializeField] private float _heightTransitionSpeed = 18f;
    [SerializeField] private LayerMask _ceilingMask = ~0;

    [Header("Slide Knockdown")]
    [SerializeField] private float _slideKnockdownMinSpeed = 14f;
    [SerializeField] private float _slideKnockdownRadius = 1.35f;
    [SerializeField] private float _slideKnockdownForwardOffset = 0.6f;
    [SerializeField] private float _slideKnockdownImpulse = 9f;
    [SerializeField] private float _slideKnockdownUpImpulse = 4.5f;
    [SerializeField] private float _slideKnockdownDuration = 2.5f;
    [SerializeField] private LayerMask _slideKnockdownEnemyMask = 1 << 8;

    [Header("Camera")]
    [SerializeField] private float _lookSensitivity = 0.15f;
    [SerializeField] private float _maxPitchAngle = 89f;
    [SerializeField] private float _standingCameraY = 1.65f;
    [SerializeField] private float _slideCameraY = 0.75f;
    [SerializeField] private float _strafeTiltAngle = 2f;
    [SerializeField] private float _slideTiltAngle = 4f;
    [SerializeField] private float _tiltSpeed = 12f;
    [SerializeField] private float _baseFov = 95f;
    [SerializeField] private float _maxSpeedFovBonus = 15f;
    [SerializeField] private float _fovLerpSpeed = 10f;

    [Header("Weapon Weight Impact")]
    [SerializeField] private float _heavySpeedMultiplier = 0.65f;
    [SerializeField] private float _heavyAccelerationMultiplier = 0.6f;
    [SerializeField] private float _heavyJumpMultiplier = 0.85f;
    [SerializeField] private float _heavySlideMultiplier = 0.75f;

    public float RunSpeed => _runSpeed;
    public float AirAcceleration => _airAcceleration;
    public float AirSpeedCap => _airSpeedCap;
    public float BhopSpeedGain => _bhopSpeedGain;
    public float BhopWindowTime => _bhopWindowTime;
    public float MaxHorizontalSpeed => _maxHorizontalSpeed;
    public float JumpForce => _jumpForce;
    public float Gravity => _gravity;
    public float CoyoteTime => _coyoteTime;
    public float JumpBufferTime => _jumpBufferTime;
    public float GroundedDownForce => _groundedDownForce;
    public float WallJumpWindow => _wallJumpWindow;
    public float WallJumpBufferTime => _wallJumpBufferTime;
    public float WallJumpVerticalForce => _wallJumpVerticalForce;
    public float WallJumpHorizontalSpeed => _wallJumpHorizontalSpeed;
    public float WallJumpSpeedGain => _wallJumpSpeedGain;
    public float WallJumpMinNormalDot => _wallJumpMinNormalDot;
    public float WallMaxNormalY => _wallMaxNormalY;
    public int MaxConsecutiveWallJumps => _maxConsecutiveWallJumps;
    public float WallJumpCooldown => _wallJumpCooldown;
    public float WallJumpAirControlLock => _wallJumpAirControlLock;
    public LayerMask WallMask => _wallMask;
    public float SlideInitialSpeed => _slideInitialSpeed;
    public float SlideMinSpeed => _slideMinSpeed;
    public float SlideSteerControl => _slideSteerControl;
    public float SlideCooldown => _slideCooldown;
    public float StandingHeight => _standingHeight;
    public float SlideHeight => _slideHeight;
    public float HeightTransitionSpeed => _heightTransitionSpeed;
    public LayerMask CeilingMask => _ceilingMask;
    public float SlideKnockdownMinSpeed => _slideKnockdownMinSpeed;
    public float SlideKnockdownRadius => _slideKnockdownRadius;
    public float SlideKnockdownForwardOffset => _slideKnockdownForwardOffset;
    public float SlideKnockdownImpulse => _slideKnockdownImpulse;
    public float SlideKnockdownUpImpulse => _slideKnockdownUpImpulse;
    public float SlideKnockdownDuration => _slideKnockdownDuration;
    public LayerMask SlideKnockdownEnemyMask => _slideKnockdownEnemyMask;
    public float LookSensitivity => _lookSensitivity;
    public float MaxPitchAngle => _maxPitchAngle;
    public float StandingCameraY => _standingCameraY;
    public float SlideCameraY => _slideCameraY;
    public float StrafeTiltAngle => _strafeTiltAngle;
    public float SlideTiltAngle => _slideTiltAngle;
    public float TiltSpeed => _tiltSpeed;
    public float BaseFov => _baseFov;
    public float MaxSpeedFovBonus => _maxSpeedFovBonus;
    public float FovLerpSpeed => _fovLerpSpeed;

    public void GetSurfaceInertia(
        PhysicsMaterial material,
        out float acceleration,
        out float deceleration,
        out float slideDeceleration,
        out float maxSpeedMultiplier)
    {
        if (material != null)
        {
            for (int i = 0; i < _surfaceProfiles.Length; i++)
            {
                SurfaceInertiaProfile profile = _surfaceProfiles[i];
                if (profile.PhysicsMaterial == material)
                {
                    acceleration = profile.GroundAcceleration;
                    deceleration = profile.GroundDeceleration;
                    slideDeceleration = profile.SlideDeceleration;
                    maxSpeedMultiplier = profile.MaxSpeedMultiplier;
                    return;
                }
            }
        }

        acceleration = _defaultGroundAcceleration;
        deceleration = _defaultGroundDeceleration;
        slideDeceleration = _defaultSlideDeceleration;
        maxSpeedMultiplier = 1f;
    }

    public void GetWeightModifiers(
        float weight,
        out float speedMultiplier,
        out float accelerationMultiplier,
        out float jumpMultiplier,
        out float slideMultiplier)
    {
        float clampedWeight = Mathf.Clamp01(weight);
        speedMultiplier = Mathf.Lerp(1f, _heavySpeedMultiplier, clampedWeight);
        accelerationMultiplier = Mathf.Lerp(1f, _heavyAccelerationMultiplier, clampedWeight);
        jumpMultiplier = Mathf.Lerp(1f, _heavyJumpMultiplier, clampedWeight);
        slideMultiplier = Mathf.Lerp(1f, _heavySlideMultiplier, clampedWeight);
    }
}