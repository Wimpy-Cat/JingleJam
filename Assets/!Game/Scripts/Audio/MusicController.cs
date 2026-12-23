using UnityEngine;

public class MusicController : MonoBehaviour
{
    [Header("Mode")]
    [SerializeField] private bool _isMenuScene;

    [Header("Gameplay References")]
    [SerializeField] private WaveController _waveController;
    [SerializeField] private IntroCutsceneController _cutsceneController;

    [Header("Sources")]
    [SerializeField] private AudioSource _menuSource;
    [SerializeField] private AudioSource _waveSource;
    [SerializeField] private AudioSource _hubSource;

    [Header("Wave Playlist")]
    [SerializeField] private AudioClip[] _waveClips;

    [Header("Volumes & Fades")]
    [Range(0f, 1f)]
    [SerializeField] private float _menuTargetVolume = 0.7f;
    [Range(0f, 1f)]
    [SerializeField] private float _waveTargetVolume = 0.8f;
    [Range(0f, 1f)]
    [SerializeField] private float _hubTargetVolume = 0.75f;
    [SerializeField] private float _fadeInDuration = 1.5f;
    [SerializeField] private float _fadeOutDuration = 1.5f;

    private float _menuGoal;
    private float _waveGoal;
    private float _hubGoal;
    private int _waveTrackIndex = -1;

    private void Awake()
    {
        SetupSource(_menuSource);
        SetupSource(_waveSource);
        SetupSource(_hubSource);
    }

    private void OnEnable()
    {
        if (_isMenuScene)
        {
            return;
        }

        _waveController.WaveStarted += HandleWaveStarted;
        _waveController.WaveCompleted += HandleWaveCompleted;
        _waveController.IntermissionStarted += HandleIntermissionStarted;

        if (_cutsceneController != null)
        {
            _cutsceneController.CutsceneStarted += HandleCutsceneStarted;
            _cutsceneController.CutsceneFinished += HandleCutsceneFinished;
        }
    }

    private void Start()
    {
        if (_isMenuScene)
        {
            StartTrack(_menuSource);
            _menuGoal = _menuTargetVolume;
            return;
        }

        if (_cutsceneController != null && _cutsceneController.IsPlaying)
        {
            StartTrack(_menuSource);
            _menuGoal = _menuTargetVolume;
            return;
        }

        if (!_waveController.IsInitialized)
        {
            return;
        }

        if (_waveController.CurrentPhase == WavePhase.Intermission)
        {
            StartTrack(_hubSource);
            _hubGoal = _hubTargetVolume;
            return;
        }

        AssignNextWaveClip();
        StartTrack(_waveSource);
        _waveGoal = _waveTargetVolume;
    }

    private void Update()
    {
        float deltaTime = Time.unscaledDeltaTime;
        TickFade(_menuSource, _menuGoal, _menuTargetVolume, deltaTime);
        TickFade(_waveSource, _waveGoal, _waveTargetVolume, deltaTime);
        TickFade(_hubSource, _hubGoal, _hubTargetVolume, deltaTime);
    }

    private void OnDisable()
    {
        if (_isMenuScene)
        {
            return;
        }

        _waveController.WaveStarted -= HandleWaveStarted;
        _waveController.WaveCompleted -= HandleWaveCompleted;
        _waveController.IntermissionStarted -= HandleIntermissionStarted;

        if (_cutsceneController != null)
        {
            _cutsceneController.CutsceneStarted -= HandleCutsceneStarted;
            _cutsceneController.CutsceneFinished -= HandleCutsceneFinished;
        }
    }

    private void SetupSource(AudioSource source)
    {
        if (source == null)
        {
            return;
        }

        source.playOnAwake = false;
        source.loop = true;
        source.spatialBlend = 0f;
        source.volume = 0f;
    }

    private void StartTrack(AudioSource source)
    {
        if (source == null || source.clip == null)
        {
            return;
        }

        if (!source.isPlaying)
        {
            source.Play();
        }
    }

    private void TickFade(AudioSource source, float goal, float maxVolume, float deltaTime)
    {
        if (source == null)
        {
            return;
        }

        float musicGain = GameSettings.MusicGain;
        float scaledGoal = goal * musicGain;
        float scaledMax = maxVolume * musicGain;
        float duration = scaledGoal > source.volume ? _fadeInDuration : _fadeOutDuration;
        float speed = Mathf.Max(0.05f, scaledMax) / Mathf.Max(0.05f, duration);
        source.volume = Mathf.MoveTowards(source.volume, scaledGoal, speed * deltaTime);

        if (goal <= 0f && source.volume <= 0.001f && source.isPlaying)
        {
            source.Stop();
        }
    }

    private void AssignNextWaveClip()
    {
        if (_waveSource == null || _waveClips == null || _waveClips.Length == 0)
        {
            return;
        }

        _waveTrackIndex = (_waveTrackIndex + 1) % _waveClips.Length;
        AudioClip nextClip = _waveClips[_waveTrackIndex];
        if (nextClip != null && _waveSource.clip != nextClip)
        {
            _waveSource.Stop();
            _waveSource.clip = nextClip;
        }
    }

    private void HandleWaveStarted(int waveNumber)
    {
        if (_cutsceneController != null && _cutsceneController.IsPlaying)
        {
            return;
        }

        _menuGoal = 0f;
        _hubGoal = 0f;
        AssignNextWaveClip();
        StartTrack(_waveSource);
        _waveGoal = _waveTargetVolume;
    }

    private void HandleCutsceneStarted()
    {
        _waveGoal = 0f;
        _hubGoal = 0f;
        StartTrack(_menuSource);
        _menuGoal = _menuTargetVolume;
    }

    private void HandleCutsceneFinished()
    {
        if (_waveController.CurrentPhase == WavePhase.Intermission)
        {
            if (_hubSource != null && _menuSource != null && _hubSource.clip == _menuSource.clip && _menuSource.isPlaying)
            {
                _hubSource.time = _menuSource.time;
                _hubSource.volume = _menuSource.volume;
            }

            _menuGoal = 0f;
            _waveGoal = 0f;
            StartTrack(_hubSource);
            _hubGoal = _hubTargetVolume;
            return;
        }

        _menuGoal = 0f;
        _hubGoal = 0f;
        AssignNextWaveClip();
        StartTrack(_waveSource);
        _waveGoal = _waveTargetVolume;
    }

    private void HandleWaveCompleted(int waveNumber)
    {
        _waveGoal = 0f;
    }

    private void HandleIntermissionStarted(float duration)
    {
        if (_cutsceneController != null && _cutsceneController.IsPlaying)
        {
            return;
        }

        _menuGoal = 0f;
        _waveGoal = 0f;
        StartTrack(_hubSource);
        _hubGoal = _hubTargetVolume;
    }
}
