using System;
using UnityEngine;

[Serializable]
public struct WavePoolEntry
{
    [SerializeField] private EnemyBase _enemyPrefab;
    [SerializeField] private float _weight;

    public EnemyBase EnemyPrefab => _enemyPrefab;
    public float Weight => _weight;
}

[Serializable]
public struct WavePreset
{
    [SerializeField] private float _durationSeconds;
    [SerializeField] private float _spawnInterval;
    [SerializeField] private int _maxAliveEnemies;
    [SerializeField] private float _healthMultiplier;
    [SerializeField] private float _speedMultiplier;
    [SerializeField] private float _damageMultiplier;
    [SerializeField] private WavePoolEntry[] _enemyPool;
    [SerializeField] private WeaponConfig[] _rewardWeapons;
    [SerializeField] private int _giftsPerWave;

    public float DurationSeconds => _durationSeconds;
    public float SpawnInterval => _spawnInterval;
    public int MaxAliveEnemies => _maxAliveEnemies;
    public float HealthMultiplier => _healthMultiplier;
    public float SpeedMultiplier => _speedMultiplier;
    public float DamageMultiplier => _damageMultiplier;
    public WavePoolEntry[] EnemyPool => _enemyPool;
    public WeaponConfig[] RewardWeapons => _rewardWeapons;
    public int GiftsPerWave => _giftsPerWave;
}

[CreateAssetMenu(fileName = "data_wave_system_config", menuName = "Data/Waves/Wave System Config")]
public class WaveSystemConfig : ScriptableObject
{
    [Header("Wave Presets")]
    [SerializeField] private WavePreset[] _presets;

    [Header("Endless Scaling (After Last Preset)")]
    [SerializeField] private float _extraDurationPerWave = 15f;
    [SerializeField] private float _maxWaveDuration = 240f;
    [SerializeField] private float _spawnIntervalDecayPerWave = 0.92f;
    [SerializeField] private float _minSpawnInterval = 0.55f;
    [SerializeField] private int _extraMaxAlivePerWave = 2;
    [SerializeField] private int _maxAliveCap = 40;
    [SerializeField] private float _healthMultiplierStep = 0.2f;
    [SerializeField] private float _speedMultiplierStep = 0.06f;
    [SerializeField] private float _damageMultiplierStep = 0.15f;
    [SerializeField] private int _extraGiftsPerWave = 1;
    [SerializeField] private int _maxGiftsPerWave = 5;

    [Header("Overtime Enrage")]
    [SerializeField] private float _enrageSpeedMultiplier = 1.65f;
    [SerializeField] private float _enrageDamageMultiplier = 1.25f;

    [Header("Intermission (Hub Break)")]
    [SerializeField] private float _initialDelayDuration = 10f;
    [SerializeField] private float _intermissionDuration = 25f;

    [Header("NavMesh Ring Spawn")]
    [SerializeField] private float _minSpawnRadius = 14f;
    [SerializeField] private float _maxSpawnRadius = 30f;
    [SerializeField] private float _navMeshSampleDistance = 4f;
    [SerializeField] private int _maxSpawnAttempts = 12;
    [SerializeField] private float _flyingSpawnHeightOffset = 2f;

    [Header("Gift Spawn")]
    [SerializeField] private float _giftSpawnInterval = 20f;
    [SerializeField] private float _giftSpawnYOffset = 0.5f;

    public float EnrageSpeedMultiplier => _enrageSpeedMultiplier;
    public float EnrageDamageMultiplier => _enrageDamageMultiplier;
    public float InitialDelayDuration => _initialDelayDuration;
    public float IntermissionDuration => _intermissionDuration;
    public float MinSpawnRadius => _minSpawnRadius;
    public float MaxSpawnRadius => _maxSpawnRadius;
    public float NavMeshSampleDistance => _navMeshSampleDistance;
    public int MaxSpawnAttempts => _maxSpawnAttempts;
    public float FlyingSpawnHeightOffset => _flyingSpawnHeightOffset;
    public float GiftSpawnInterval => _giftSpawnInterval;
    public float GiftSpawnYOffset => _giftSpawnYOffset;

    public void GetWaveParameters(
        int waveNumber,
        out float durationSeconds,
        out float spawnInterval,
        out int maxAliveEnemies,
        out float healthMultiplier,
        out float speedMultiplier,
        out float damageMultiplier,
        out WavePoolEntry[] enemyPool)
    {
        int clampedIndex = Mathf.Clamp(waveNumber - 1, 0, _presets.Length - 1);
        WavePreset basePreset = _presets[clampedIndex];
        enemyPool = basePreset.EnemyPool;

        if (waveNumber <= _presets.Length)
        {
            durationSeconds = basePreset.DurationSeconds;
            spawnInterval = basePreset.SpawnInterval;
            maxAliveEnemies = basePreset.MaxAliveEnemies;
            healthMultiplier = basePreset.HealthMultiplier;
            speedMultiplier = basePreset.SpeedMultiplier;
            damageMultiplier = basePreset.DamageMultiplier;
            return;
        }

        int overflowWaves = waveNumber - _presets.Length;
        durationSeconds = Mathf.Min(
            _maxWaveDuration,
            basePreset.DurationSeconds + overflowWaves * _extraDurationPerWave);

        spawnInterval = Mathf.Max(
            _minSpawnInterval,
            basePreset.SpawnInterval * Mathf.Pow(_spawnIntervalDecayPerWave, overflowWaves));

        maxAliveEnemies = Mathf.Min(
            _maxAliveCap,
            basePreset.MaxAliveEnemies + overflowWaves * _extraMaxAlivePerWave);

        healthMultiplier = basePreset.HealthMultiplier + overflowWaves * _healthMultiplierStep;
        speedMultiplier = basePreset.SpeedMultiplier + overflowWaves * _speedMultiplierStep;
        damageMultiplier = basePreset.DamageMultiplier + overflowWaves * _damageMultiplierStep;
    }

    public WeaponConfig[] GetRewardWeapons(int waveNumber)
    {
        int clampedIndex = Mathf.Clamp(waveNumber - 1, 0, _presets.Length - 1);
        return _presets[clampedIndex].RewardWeapons;
    }

    public int GetMaxGiftsForWave(int waveNumber)
    {
        int clampedIndex = Mathf.Clamp(waveNumber - 1, 0, _presets.Length - 1);
        int baseGifts = Mathf.Max(1, _presets[clampedIndex].GiftsPerWave);

        if (waveNumber <= _presets.Length)
        {
            return baseGifts;
        }

        int overflowWaves = waveNumber - _presets.Length;
        return Mathf.Min(_maxGiftsPerWave, baseGifts + overflowWaves * _extraGiftsPerWave);
    }
}
