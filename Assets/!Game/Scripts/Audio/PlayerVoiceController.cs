using UnityEngine;

public class PlayerVoiceController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private WaveController _waveController;
    [SerializeField] private Health _playerHealth;
    [SerializeField] private AudioSource _voiceSource;

    [Header("Voice Clips")]
    [SerializeField] private AudioClip[] _combatClips;
    [SerializeField] private AudioClip[] _waveCompleteClips;

    [Header("Cooldowns & Chances")]
    [SerializeField] private float _combatCooldown = 7f;
    [Range(0f, 1f)]
    [SerializeField] private float _killBarkChance = 0.28f;
    [SerializeField] private float _periodicMinInterval = 18f;
    [SerializeField] private float _periodicMaxInterval = 30f;

    private float _nextAllowedCombatTime;
    private float _periodicTimer;

    private void OnEnable()
    {
        _waveController.WaveStarted += HandleWaveStarted;
        _waveController.WaveOvertimeStarted += HandleWaveOvertimeStarted;
        _waveController.WaveCompleted += HandleWaveCompleted;
        EnemyBase.AnyEnemyKilled += HandleAnyEnemyKilled;
        GameSettings.SettingsChanged += HandleSettingsChanged;
        ResetPeriodicTimer();
    }

    private void Update()
    {
        if (_playerHealth.IsDead)
        {
            return;
        }

        bool isCombat = _waveController.CurrentPhase == WavePhase.Combat
            || _waveController.CurrentPhase == WavePhase.OvertimeEnrage;

        if (!isCombat)
        {
            return;
        }

        _periodicTimer -= Time.deltaTime;
        if (_periodicTimer <= 0f)
        {
            TryPlayCombatLine();
            ResetPeriodicTimer();
        }
    }

    private void OnDisable()
    {
        _waveController.WaveStarted -= HandleWaveStarted;
        _waveController.WaveOvertimeStarted -= HandleWaveOvertimeStarted;
        _waveController.WaveCompleted -= HandleWaveCompleted;
        EnemyBase.AnyEnemyKilled -= HandleAnyEnemyKilled;
        GameSettings.SettingsChanged -= HandleSettingsChanged;
    }

    private void HandleWaveStarted(int waveNumber)
    {
        TryPlayCombatLine();
        ResetPeriodicTimer();
    }

    private void HandleWaveOvertimeStarted()
    {
        TryPlayCombatLine();
    }

    private void HandleAnyEnemyKilled(EnemyConfig enemyConfig, GameObject instigator, float healMultiplier)
    {
        if (Random.value <= _killBarkChance)
        {
            TryPlayCombatLine();
        }
    }

    private void HandleWaveCompleted(int waveNumber)
    {
        PlayLine(_waveCompleteClips, true);
    }

    private void TryPlayCombatLine()
    {
        if (_playerHealth.IsDead || Time.time < _nextAllowedCombatTime || _voiceSource.isPlaying)
        {
            return;
        }

        if (PlayLine(_combatClips, false))
        {
            _nextAllowedCombatTime = Time.time + _combatCooldown;
        }
    }

    private bool PlayLine(AudioClip[] clips, bool interruptCurrent)
    {
        AudioClip clip = SfxPool.PickRandom(clips);
        if (clip == null)
        {
            return false;
        }

        if (interruptCurrent)
        {
            _voiceSource.Stop();
        }

        _voiceSource.clip = clip;
        _voiceSource.volume = GameSettings.SfxGain;
        _voiceSource.Play();
        return true;
    }

    private void ResetPeriodicTimer()
    {
        _periodicTimer = Random.Range(_periodicMinInterval, _periodicMaxInterval);
    }

    private void HandleSettingsChanged()
    {
        _voiceSource.volume = GameSettings.SfxGain;
    }
}
