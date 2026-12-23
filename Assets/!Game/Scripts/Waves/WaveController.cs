using System;
using UnityEngine;

public enum WavePhase
{
    Combat,
    OvertimeEnrage,
    Intermission
}

public class WaveController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private WaveSystemConfig _config;
    [SerializeField] private WaveEnemySpawner _enemySpawner;
    [SerializeField] private WaveGiftSpawner _giftSpawner;

    public event Action<int> WaveStarted;
    public event Action WaveOvertimeStarted;
    public event Action<int> WaveCompleted;
    public event Action<float> IntermissionStarted;
    public event Action<WavePhase, int, float> OnStateTicked;

    private WavePhase _currentPhase;
    private int _currentWave;
    private float _phaseTimer;
    private float _spawnTimer;
    private float _giftTimer;

    private float _currentSpawnInterval;
    private int _currentMaxAlive;
    private bool _isPaused;
    private bool _isInitialized;

    public WavePhase CurrentPhase => _currentPhase;
    public int CurrentWave => _currentWave;
    public float PhaseTimer => _phaseTimer;
    public bool IsInitialized => _isInitialized;

    private void OnEnable()
    {
        _enemySpawner.AllEnemiesDefeated += HandleAllEnemiesDefeated;
    }

    private void Start()
    {
        if (_isPaused)
        {
            return;
        }

        InitializeWaves();
    }

    private void Update()
    {
        if (_isPaused)
        {
            return;
        }

        float deltaTime = Time.deltaTime;

        if (_currentPhase == WavePhase.Combat)
        {
            TickCombatPhase(deltaTime);
        }
        else if (_currentPhase == WavePhase.Intermission)
        {
            TickIntermissionPhase(deltaTime);
        }

        OnStateTicked?.Invoke(_currentPhase, _currentWave, _phaseTimer);
    }

    private void OnDisable()
    {
        _enemySpawner.AllEnemiesDefeated -= HandleAllEnemiesDefeated;
    }

    public void SetPaused(bool isPaused)
    {
        _isPaused = isPaused;
        if (!_isPaused && !_isInitialized)
        {
            InitializeWaves();
        }
    }

    public void SkipWaveToIntermission()
    {
        if (_currentPhase == WavePhase.Intermission)
        {
            return;
        }

        CompleteCurrentWave();
        _enemySpawner.ForceKillAll();
        OnStateTicked?.Invoke(_currentPhase, _currentWave, _phaseTimer);
    }

    private void InitializeWaves()
    {
        _isInitialized = true;

        if (_config.InitialDelayDuration > 0f)
        {
            _currentWave = 0;
            _currentPhase = WavePhase.Intermission;
            _phaseTimer = _config.InitialDelayDuration;
            IntermissionStarted?.Invoke(_phaseTimer);
            OnStateTicked?.Invoke(_currentPhase, _currentWave, _phaseTimer);
            return;
        }

        StartWave(1);
    }

    private void StartWave(int waveNumber)
    {
        _currentWave = waveNumber;
        _currentPhase = WavePhase.Combat;

        _config.GetWaveParameters(
            _currentWave,
            out _phaseTimer,
            out _currentSpawnInterval,
            out _currentMaxAlive,
            out float healthMultiplier,
            out float speedMultiplier,
            out float damageMultiplier,
            out WavePoolEntry[] enemyPool);

        _enemySpawner.ConfigureWave(enemyPool, healthMultiplier, speedMultiplier, damageMultiplier);
        _giftSpawner.ConfigureForNewWave(_config.GetMaxGiftsForWave(_currentWave));

        _spawnTimer = 0.5f;
        _giftTimer = _giftSpawner.TrySpawnGift() ? _config.GiftSpawnInterval : 0f;

        WaveStarted?.Invoke(_currentWave);
        OnStateTicked?.Invoke(_currentPhase, _currentWave, _phaseTimer);
    }

    private void TickCombatPhase(float deltaTime)
    {
        _phaseTimer -= deltaTime;

        if (_giftSpawner.CanSpawnMore)
        {
            _giftTimer -= deltaTime;
            if (_giftTimer <= 0f)
            {
                _giftTimer = _giftSpawner.TrySpawnGift() ? _config.GiftSpawnInterval : 0f;
            }
        }

        _spawnTimer -= deltaTime;
        if (_spawnTimer <= 0f)
        {
            _spawnTimer = _currentSpawnInterval;
            if (_enemySpawner.AliveCount < _currentMaxAlive)
            {
                _enemySpawner.TrySpawnEnemy();
            }
        }

        if (_phaseTimer <= 0f)
        {
            _phaseTimer = 0f;
            EnterOvertimeOrComplete();
        }
    }

    private void TickIntermissionPhase(float deltaTime)
    {
        _phaseTimer -= deltaTime;
        if (_phaseTimer <= 0f)
        {
            StartWave(_currentWave + 1);
        }
    }

    private void EnterOvertimeOrComplete()
    {
        if (_enemySpawner.AliveCount == 0)
        {
            CompleteCurrentWave();
            return;
        }

        _currentPhase = WavePhase.OvertimeEnrage;
        _enemySpawner.EnrageAliveEnemies(_config.EnrageSpeedMultiplier, _config.EnrageDamageMultiplier);
        WaveOvertimeStarted?.Invoke();
    }

    private void HandleAllEnemiesDefeated()
    {
        if (_currentPhase == WavePhase.OvertimeEnrage)
        {
            CompleteCurrentWave();
        }
    }

    private void CompleteCurrentWave()
    {
        WaveCompleted?.Invoke(_currentWave);

        _currentPhase = WavePhase.Intermission;
        _phaseTimer = _config.IntermissionDuration;
        IntermissionStarted?.Invoke(_phaseTimer);
    }
}
