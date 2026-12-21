using UnityEngine;

public class PlayerSlideVfx : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerSlider _slider;
    [SerializeField] private PlayerMovement _movement;
    [SerializeField] private GroundSurfaceDetector _surfaceDetector;
    [SerializeField] private Transform _vfxPivot;
    [SerializeField] private ParticleSystem _snowSlideSystem;
    [SerializeField] private ParticleSystem _groundSlideSystem;

    [Header("Knockdown Impact VFX")]
    [SerializeField] private PlayerSlideKnockdown _slideKnockdown;
    [SerializeField] private ShurikenVfxPool _vfxPool;
    [SerializeField] private PooledShurikenVfx _knockdownVfxPrefab;

    [Header("Emission Tuning")]
    [SerializeField] private int _startBurstCount = 22;
    [SerializeField] private float _snowMaxRate = 95f;
    [SerializeField] private float _groundMaxRate = 75f;
    [SerializeField] private float _referenceSpeed = 22f;

    private ParticleSystem.EmissionModule _snowEmission;
    private ParticleSystem.EmissionModule _groundEmission;

    private void Awake()
    {
        _snowEmission = _snowSlideSystem.emission;
        _groundEmission = _groundSlideSystem.emission;
        _snowEmission.enabled = true;
        _groundEmission.enabled = true;
        _snowEmission.rateOverTime = 1f;
        _groundEmission.rateOverTime = 1f;
        StopAllEmitters();
    }

    private void OnEnable()
    {
        _slider.SlideStateChanged += HandleSlideStateChanged;
        _slideKnockdown.EnemyKnockedDown += HandleEnemyKnockedDown;
    }

    private void Update()
    {
        if (!_slider.IsSliding)
        {
            return;
        }

        _surfaceDetector.RefreshAndCheckSnow();
        OrientVfxAgainstVelocity();

        float speedRatio = Mathf.Clamp01(_movement.HorizontalSpeed / Mathf.Max(1f, _referenceSpeed));
        ApplyActiveEmitter(speedRatio);
    }

    private void OnDisable()
    {
        _slider.SlideStateChanged -= HandleSlideStateChanged;
        _slideKnockdown.EnemyKnockedDown -= HandleEnemyKnockedDown;
        StopAllEmitters();
    }

    private void HandleEnemyKnockedDown(Vector3 impactPoint, Vector3 knockDirection)
    {
        Quaternion rotation = knockDirection.sqrMagnitude > 0.001f
            ? Quaternion.LookRotation(knockDirection.normalized, Vector3.up)
            : Quaternion.identity;

        PooledShurikenVfx vfx = _vfxPool.Get(_knockdownVfxPrefab, impactPoint, rotation);
        vfx.Play();
    }

    private void HandleSlideStateChanged(bool isSliding)
    {
        if (!isSliding)
        {
            StopAllEmitters();
            return;
        }

        bool isOnSnow = _surfaceDetector.RefreshAndCheckSnow();
        OrientVfxAgainstVelocity();

        if (isOnSnow)
        {
            _snowSlideSystem.Play();
            _snowSlideSystem.Emit(_startBurstCount);
        }
        else
        {
            _groundSlideSystem.Play();
            _groundSlideSystem.Emit(_startBurstCount);
        }
    }

    private void OrientVfxAgainstVelocity()
    {
        Vector3 velocity = _movement.HorizontalVelocity;
        if (velocity.sqrMagnitude > 0.01f)
        {
            _vfxPivot.rotation = Quaternion.LookRotation(-velocity.normalized, Vector3.up);
        }
    }

    private void ApplyActiveEmitter(float speedRatio)
    {
        if (_surfaceDetector.IsOnSnow)
        {
            if (!_snowSlideSystem.isPlaying)
            {
                _snowSlideSystem.Play();
            }

            _snowEmission.rateOverTimeMultiplier = _snowMaxRate * speedRatio;

            if (_groundSlideSystem.isPlaying)
            {
                _groundSlideSystem.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            }
        }
        else
        {
            if (!_groundSlideSystem.isPlaying)
            {
                _groundSlideSystem.Play();
            }

            _groundEmission.rateOverTimeMultiplier = _groundMaxRate * speedRatio;

            if (_snowSlideSystem.isPlaying)
            {
                _snowSlideSystem.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            }
        }
    }

    private void StopAllEmitters()
    {
        _snowEmission.rateOverTimeMultiplier = 0f;
        _groundEmission.rateOverTimeMultiplier = 0f;
        _snowSlideSystem.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        _groundSlideSystem.Stop(false, ParticleSystemStopBehavior.StopEmitting);
    }
}
