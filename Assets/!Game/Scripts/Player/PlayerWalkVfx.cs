using System;
using UnityEngine;

public class PlayerWalkVfx : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CharacterController _characterController;
    [SerializeField] private PlayerMovement _movement;
    [SerializeField] private PlayerSlider _slider;
    [SerializeField] private GroundSurfaceDetector _surfaceDetector;
    [SerializeField] private Transform _playerRoot;
    [SerializeField] private Transform _forwardReference;
    [SerializeField] private ParticleSystem _walkSnowSystem;
    [SerializeField] private ParticleSystem _walkGroundSystem;

    [Header("Step Rhythm")]
    [SerializeField] private float _minWalkSpeed = 2.5f;
    [SerializeField] private float _stepDistance = 2.4f;

    [Header("Step Placement & Burst")]
    [SerializeField] private float _groundYOffset = 0.06f;
    [SerializeField] private float _forwardOffset = 0.35f;
    [SerializeField] private float _footSideOffset = 0.22f;
    [SerializeField] private int _snowParticlesPerStep = 7;
    [SerializeField] private int _groundParticlesPerStep = 5;
    [SerializeField] private float _snowPuffSpeed = 2.2f;
    [SerializeField] private float _groundPuffSpeed = 1.6f;

    public event Action<bool> Stepped;

    private float _distanceAccumulator;
    private bool _isRightFoot;

    private void Update()
    {
        if (!_characterController.isGrounded || _slider.IsSliding)
        {
            _distanceAccumulator = 0f;
            return;
        }

        float speed = _movement.HorizontalSpeed;
        if (speed < _minWalkSpeed)
        {
            _distanceAccumulator = 0f;
            return;
        }

        _distanceAccumulator += speed * Time.deltaTime;
        if (_distanceAccumulator < _stepDistance)
        {
            return;
        }

        _distanceAccumulator -= _stepDistance;
        TriggerStep();
    }

    private void TriggerStep()
    {
        bool isOnSnow = _surfaceDetector.RefreshAndCheckSnow();

        Vector3 forward = _forwardReference.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude > 0.001f)
        {
            forward.Normalize();
        }
        else
        {
            forward = Vector3.forward;
        }

        Vector3 right = Vector3.Cross(Vector3.up, forward);
        float sideSign = _isRightFoot ? 1f : -1f;
        _isRightFoot = !_isRightFoot;

        Vector3 footPos = _playerRoot.position
            + Vector3.up * _groundYOffset
            + forward * _forwardOffset
            + right * (sideSign * _footSideOffset);

        if (isOnSnow)
        {
            EmitStepPuff(_walkSnowSystem, footPos, _snowParticlesPerStep, _snowPuffSpeed);
        }
        else
        {
            EmitStepPuff(_walkGroundSystem, footPos, _groundParticlesPerStep, _groundPuffSpeed);
        }

        Stepped?.Invoke(isOnSnow);
    }

    private void EmitStepPuff(ParticleSystem system, Vector3 footPos, int count, float puffSpeed)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 radial = UnityEngine.Random.insideUnitCircle.normalized;
            Vector3 velocity = new Vector3(radial.x, UnityEngine.Random.Range(0.45f, 1.0f), radial.y)
                * (puffSpeed * UnityEngine.Random.Range(0.6f, 1.25f));

            ParticleSystem.EmitParams emitParams = new ParticleSystem.EmitParams();
            emitParams.position = footPos;
            emitParams.velocity = velocity;
            system.Emit(emitParams, 1);
        }
    }
}
