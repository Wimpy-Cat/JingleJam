using UnityEngine;
using UnityEngine.Audio;

public class PlayerAudioController : MonoBehaviour
{
    [Header("Gameplay References")]
    [SerializeField] private PlayerMovement _movement;
    [SerializeField] private PlayerWalkVfx _walkVfx;
    [SerializeField] private PlayerJumper _jumper;
    [SerializeField] private PlayerSlider _slider;
    [SerializeField] private PlayerWallJumper _wallJumper;
    [SerializeField] private GroundSurfaceDetector _surfaceDetector;
    [SerializeField] private Health _playerHealth;
    [SerializeField] private SurfaceAudioConfig _surfaceConfig;

    [Header("Audio References")]
    [SerializeField] private SfxPool _sfxPool;
    [SerializeField] private AudioSource _slideLoopSource;
    [SerializeField] private AudioMixerGroup _playerSfxGroup;
    [SerializeField] private AudioMixerGroup _playerVoiceGroup;

    [Header("Player Clips")]
    [SerializeField] private AudioClip[] _jumpEffortClips;
    [SerializeField] private AudioClip[] _hurtClips;
    [SerializeField] private AudioClip _deathClip;

    [Header("Tuning")]
    [SerializeField] private float _startupLandIgnoreTime = 0.15f;
    [SerializeField] private float _stepVolume = 0.65f;
    [SerializeField] private float _jumpSurfaceVolume = 0.7f;
    [SerializeField] private float _jumpEffortVolume = 0.8f;
    [SerializeField] private float _landVolume = 0.75f;
    [SerializeField] private float _wallBounceVolume = 0.85f;
    [SerializeField] private float _slideMaxVolume = 0.7f;
    [SerializeField] private float _slideReferenceSpeed = 20f;
    [SerializeField] private float _pitchVariance = 0.06f;

    private float _enableTime;
    private SurfaceType _activeSlideSurface;
    private bool _hasSlideSurface;

    private void Awake()
    {
        _slideLoopSource.playOnAwake = false;
        _slideLoopSource.loop = true;
        _slideLoopSource.volume = 0f;
    }

    private void OnEnable()
    {
        _enableTime = Time.time;
        _walkVfx.Stepped += HandleStepped;
        _jumper.Jumped += HandleJumped;
        _jumper.Landed += HandleLanded;
        _slider.SlideStateChanged += HandleSlideStateChanged;
        _wallJumper.WallJumped += HandleWallJumped;
        _playerHealth.Damaged += HandleDamaged;
        _playerHealth.Died += HandleDied;
    }

    private void Update()
    {
        if (!_slider.IsSliding)
        {
            return;
        }

        SurfaceType currentSurface = GetGroundSurface();
        if (!_hasSlideSurface || currentSurface != _activeSlideSurface)
        {
            ApplySlideClip(currentSurface);
        }

        float speedRatio = Mathf.Clamp01(_movement.HorizontalSpeed / Mathf.Max(1f, _slideReferenceSpeed));
        _slideLoopSource.volume = _slideMaxVolume * speedRatio * GameSettings.SfxGain;
        _slideLoopSource.pitch = Mathf.Lerp(0.85f, 1.15f, speedRatio);
    }

    private void OnDisable()
    {
        _walkVfx.Stepped -= HandleStepped;
        _jumper.Jumped -= HandleJumped;
        _jumper.Landed -= HandleLanded;
        _slider.SlideStateChanged -= HandleSlideStateChanged;
        _wallJumper.WallJumped -= HandleWallJumped;
        _playerHealth.Damaged -= HandleDamaged;
        _playerHealth.Died -= HandleDied;
        StopSlideLoop();
    }

    private void HandleStepped(bool isOnSnow)
    {
        SurfaceType surface = GetGroundSurface();
        if (_surfaceConfig.TryGetSoundSet(surface, out SurfaceSoundSet set))
        {
            Play2DVaried(SfxPool.PickRandom(set.FootstepClips), _stepVolume, _playerSfxGroup);
        }
    }

    private void HandleJumped()
    {
        SurfaceType surface = GetGroundSurface();
        if (_surfaceConfig.TryGetSoundSet(surface, out SurfaceSoundSet set))
        {
            Play2DVaried(SfxPool.PickRandom(set.JumpClips), _jumpSurfaceVolume, _playerSfxGroup);
        }

        Play2DVaried(SfxPool.PickRandom(_jumpEffortClips), _jumpEffortVolume, _playerVoiceGroup);
    }

    private void HandleLanded()
    {
        if (Time.time - _enableTime < _startupLandIgnoreTime)
        {
            return;
        }

        SurfaceType surface = GetGroundSurface();
        if (_surfaceConfig.TryGetSoundSet(surface, out SurfaceSoundSet set))
        {
            Play2DVaried(SfxPool.PickRandom(set.LandClips), _landVolume, _playerSfxGroup);
        }
    }

    private void HandleSlideStateChanged(bool isSliding)
    {
        if (!isSliding)
        {
            StopSlideLoop();
            return;
        }

        ApplySlideClip(GetGroundSurface());
    }

    private void HandleWallJumped(Vector3 bounceDirection)
    {
        SurfaceType surface = _surfaceDetector.GetSurfaceType(_wallJumper.LastWallCollider, _wallJumper.LastWallMaterial);
        if (_surfaceConfig.TryGetSoundSet(surface, out SurfaceSoundSet set))
        {
            Play2DVaried(SfxPool.PickRandom(set.WallBounceClips), _wallBounceVolume, _playerSfxGroup);
        }
    }

    private void HandleDamaged(DamageInfo info)
    {
        Play2DVaried(SfxPool.PickRandom(_hurtClips), 1f, _playerVoiceGroup);
    }

    private void HandleDied()
    {
        StopSlideLoop();
        _sfxPool.Play2DSound(_deathClip, 1f, 1f, _playerVoiceGroup);
    }

    private SurfaceType GetGroundSurface()
    {
        return _surfaceDetector.GetSurfaceType(_movement.CurrentGroundCollider, _movement.CurrentGroundMaterial);
    }

    private void ApplySlideClip(SurfaceType surface)
    {
        _activeSlideSurface = surface;
        _hasSlideSurface = true;

        if (!_surfaceConfig.TryGetSoundSet(surface, out SurfaceSoundSet set) || set.SlideLoopClip == null)
        {
            StopSlideLoop();
            return;
        }

        if (_slideLoopSource.clip != set.SlideLoopClip)
        {
            _slideLoopSource.clip = set.SlideLoopClip;
        }

        if (!_slideLoopSource.isPlaying)
        {
            _slideLoopSource.Play();
        }
    }

    private void StopSlideLoop()
    {
        _hasSlideSurface = false;
        _slideLoopSource.volume = 0f;
        if (_slideLoopSource.isPlaying)
        {
            _slideLoopSource.Stop();
        }
    }

    private void Play2DVaried(AudioClip clip, float volume, AudioMixerGroup outputGroup)
    {
        float pitch = 1f + Random.Range(-_pitchVariance, _pitchVariance);
        _sfxPool.Play2DSound(clip, volume, pitch, outputGroup);
    }
}
