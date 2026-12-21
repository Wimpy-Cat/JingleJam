using UnityEngine;

public class PlayerArmsMotion : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CharacterController _characterController;
    [SerializeField] private PlayerMovement _playerMovement;
    [SerializeField] private PlayerJumper _playerJumper;
    [SerializeField] private PlayerWallJumper _playerWallJumper;
    [SerializeField] private PlayerSlider _playerSlider;

    [Header("Walk Bob")]
    [SerializeField] private float _walkBobFrequency = 8.5f;
    [SerializeField] private float _walkBobVertical = 0.018f;
    [SerializeField] private float _walkBobHorizontal = 0.010f;
    [SerializeField] private float _walkBobPitch = 1.6f;
    [SerializeField] private float _walkBobRoll = 1.1f;
    [SerializeField] private float _referenceRunSpeed = 15f;

    [Header("Jump & Landing")]
    [SerializeField] private float _airVelocityScale = 0.0022f;
    [SerializeField] private float _maxAirVerticalOffset = 0.026f;
    [SerializeField] private float _jumpImpulseVelocity = -0.32f;
    [SerializeField] private float _landImpulseVelocity = -0.52f;
    [SerializeField] private float _springStiffness = 150f;
    [SerializeField] private float _springDamping = 16f;

    [Header("Slide Motion")]
    [SerializeField] private Vector3 _slidePositionOffset = new Vector3(0f, -0.024f, 0.012f);
    [SerializeField] private Vector3 _slideRotationAngles = new Vector3(2.5f, 0f, -4.5f);
    [SerializeField] private float _slideBobFrequency = 13.5f;
    [SerializeField] private float _slideBobVertical = 0.010f;

    [Header("Smoothing")]
    [SerializeField] private float _smoothSpeed = 14f;

    private Vector3 _baseLocalPosition;
    private Quaternion _baseLocalRotation;
    private Vector3 _currentOffset;
    private Vector3 _currentRotationAngles;
    private float _walkPhase;
    private float _slidePhase;
    private float _springPosY;
    private float _springVelY;

    private void Awake()
    {
        _baseLocalPosition = transform.localPosition;
        _baseLocalRotation = transform.localRotation;
    }

    private void OnEnable()
    {
        _playerJumper.Jumped += HandleJumped;
        _playerJumper.Landed += HandleLanded;
        _playerWallJumper.WallJumped += HandleWallJumped;
    }

    private void LateUpdate()
    {
        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0f)
        {
            return;
        }

        UpdateVerticalSpring(deltaTime);

        Vector3 targetOffset = Vector3.zero;
        Vector3 targetAngles = Vector3.zero;

        float horizontalSpeed = _playerMovement.HorizontalSpeed;
        float speedFactor = Mathf.Clamp01(horizontalSpeed / Mathf.Max(0.1f, _referenceRunSpeed));
        bool isGrounded = _characterController.isGrounded;
        bool isSliding = _playerSlider.IsSliding;

        if (isSliding)
        {
            _slidePhase += deltaTime * _slideBobFrequency * Mathf.Lerp(0.6f, 1.3f, speedFactor);
            float slideBobY = Mathf.Sin(_slidePhase * 2f) * _slideBobVertical * speedFactor;

            targetOffset += _slidePositionOffset;
            targetOffset.y += slideBobY;
            targetAngles += _slideRotationAngles;
            targetAngles.x += Mathf.Sin(_slidePhase * 2f) * 1.4f * speedFactor;
        }
        else if (isGrounded && speedFactor > 0.05f)
        {
            _walkPhase += deltaTime * _walkBobFrequency * Mathf.Lerp(0.65f, 1.35f, speedFactor);
            float verticalWave = Mathf.Sin(_walkPhase * 2f);
            float horizontalWave = Mathf.Cos(_walkPhase);

            targetOffset.x += horizontalWave * _walkBobHorizontal * speedFactor;
            targetOffset.y += verticalWave * _walkBobVertical * speedFactor;
            targetAngles.x += -verticalWave * _walkBobPitch * speedFactor;
            targetAngles.z += -horizontalWave * _walkBobRoll * speedFactor;
        }
        else if (!isGrounded)
        {
            float verticalVel = _characterController.velocity.y;
            float airLagY = Mathf.Clamp(-verticalVel * _airVelocityScale, -_maxAirVerticalOffset, _maxAirVerticalOffset);
            targetOffset.y += airLagY;
            targetAngles.x += Mathf.Clamp(-verticalVel * 0.25f, -3f, 3f);
        }

        targetOffset.y += _springPosY;
        targetAngles.x += _springPosY * 45f;

        float lerpT = 1f - Mathf.Exp(-_smoothSpeed * deltaTime);
        _currentOffset = Vector3.Lerp(_currentOffset, targetOffset, lerpT);
        _currentRotationAngles = Vector3.Lerp(_currentRotationAngles, targetAngles, lerpT);

        transform.localPosition = _baseLocalPosition + _currentOffset;
        transform.localRotation = _baseLocalRotation * Quaternion.Euler(_currentRotationAngles);
    }

    private void OnDisable()
    {
        _playerJumper.Jumped -= HandleJumped;
        _playerJumper.Landed -= HandleLanded;
        _playerWallJumper.WallJumped -= HandleWallJumped;

        _currentOffset = Vector3.zero;
        _currentRotationAngles = Vector3.zero;
        _springPosY = 0f;
        _springVelY = 0f;
        transform.localPosition = _baseLocalPosition;
        transform.localRotation = _baseLocalRotation;
    }

    private void HandleJumped()
    {
        _springVelY += _jumpImpulseVelocity;
    }

    private void HandleWallJumped(Vector3 wallNormal)
    {
        _springVelY += _jumpImpulseVelocity;
    }

    private void HandleLanded()
    {
        _springVelY += _landImpulseVelocity;
    }

    private void UpdateVerticalSpring(float deltaTime)
    {
        float force = -_springStiffness * _springPosY - _springDamping * _springVelY;
        _springVelY += force * deltaTime;
        _springPosY += _springVelY * deltaTime;
        _springPosY = Mathf.Clamp(_springPosY, -0.05f, 0.04f);
    }
}
