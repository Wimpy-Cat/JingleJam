using UnityEngine;

public class MusicController : MonoBehaviour
{
    [Header("Mode")]
    [SerializeField] private bool _isMenuScene;

    [Header("Gameplay References")]
    [SerializeField] private WaveController _waveController;
    [SerializeField] private GiftTurnInStation _giftTurnInStation;
    [SerializeField] private WeaponChestController _chestController;

    [Header("Sources")]
    [SerializeField] private AudioSource _menuSource;
    [SerializeField] private AudioSource _waveSource;
    [SerializeField] private AudioSource _giftTurnInSource;

    [Header("Volumes & Fades")]
    [Range(0f, 1f)]
    [SerializeField] private float _menuTargetVolume = 0.7f;
    [Range(0f, 1f)]
    [SerializeField] private float _waveTargetVolume = 0.8f;
    [Range(0f, 1f)]
    [SerializeField] private float _giftTargetVolume = 0.85f;
    [SerializeField] private float _fadeInDuration = 1.5f;
    [SerializeField] private float _fadeOutDuration = 1.5f;

    private float _menuGoal;
    private float _waveGoal;
    private float _giftGoal;

    private void Awake()
    {
        SetupSource(_menuSource);
        SetupSource(_waveSource);
        SetupSource(_giftTurnInSource);
    }

    private void OnEnable()
    {
        if (_isMenuScene)
        {
            return;
        }

        _waveController.WaveStarted += HandleWaveStarted;
        _waveController.WaveCompleted += HandleWaveCompleted;
        _giftTurnInStation.GiftTurnedIn += HandleGiftTurnedIn;
        _chestController.RewardCollected += HandleRewardCollected;
    }

    private void Start()
    {
        if (_isMenuScene)
        {
            StartTrack(_menuSource);
            _menuGoal = _menuTargetVolume;
            return;
        }

        if (_waveController.CurrentPhase == WavePhase.Combat || _waveController.CurrentPhase == WavePhase.OvertimeEnrage)
        {
            StartTrack(_waveSource);
            _waveGoal = _waveTargetVolume;
        }
    }

    private void Update()
    {
        float deltaTime = Time.unscaledDeltaTime;
        TickFade(_menuSource, _menuGoal, _menuTargetVolume, deltaTime);
        TickFade(_waveSource, _waveGoal, _waveTargetVolume, deltaTime);
        TickFade(_giftTurnInSource, _giftGoal, _giftTargetVolume, deltaTime);
    }

    private void OnDisable()
    {
        if (_isMenuScene)
        {
            return;
        }

        _waveController.WaveStarted -= HandleWaveStarted;
        _waveController.WaveCompleted -= HandleWaveCompleted;
        _giftTurnInStation.GiftTurnedIn -= HandleGiftTurnedIn;
        _chestController.RewardCollected -= HandleRewardCollected;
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

    private void HandleWaveStarted(int waveNumber)
    {
        _giftGoal = 0f;
        StartTrack(_waveSource);
        _waveGoal = _waveTargetVolume;
    }

    private void HandleWaveCompleted(int waveNumber)
    {
        _waveGoal = 0f;
    }

    private void HandleGiftTurnedIn(WeaponConfig rewardWeapon, Material rolledSkin)
    {
        StartTrack(_giftTurnInSource);
        _giftGoal = _giftTargetVolume;
    }

    private void HandleRewardCollected(WeaponConfig weapon, Material skin, bool storedInLocker)
    {
        _giftGoal = 0f;
    }
}
