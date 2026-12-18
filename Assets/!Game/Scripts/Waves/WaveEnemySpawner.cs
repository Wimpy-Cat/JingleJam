using System;
using System.Collections.Generic;
using UnityEngine;

public class WaveEnemySpawner : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private WaveSystemConfig _config;
    [SerializeField] private EnemyPool _enemyPool;
    [SerializeField] private ArenaSpawnLocator _spawnLocator;
    [SerializeField] private Transform _playerTransform;

    public event Action<Vector3> EnemySpawned;
    public event Action AllEnemiesDefeated;

    private readonly List<EnemyBase> _activeEnemies = new List<EnemyBase>(32);

    private WavePoolEntry[] _currentPool;
    private float _totalPoolWeight;
    private float _healthMultiplier;
    private float _speedMultiplier;
    private float _damageMultiplier;

    public int AliveCount => _activeEnemies.Count;

    private void OnDestroy()
    {
        for (int i = 0; i < _activeEnemies.Count; i++)
        {
            _activeEnemies[i].Defeated -= HandleEnemyDefeated;
        }
    }

    public void ConfigureWave(
        WavePoolEntry[] enemyPool,
        float healthMultiplier,
        float speedMultiplier,
        float damageMultiplier)
    {
        _currentPool = enemyPool;
        _healthMultiplier = healthMultiplier;
        _speedMultiplier = speedMultiplier;
        _damageMultiplier = damageMultiplier;
        _totalPoolWeight = CalculateTotalWeight(enemyPool);
    }

    public void TrySpawnEnemy()
    {
        EnemyBase prefab = SelectWeightedPrefab();
        if (prefab == null)
        {
            return;
        }

        if (!_spawnLocator.TryFindSpawnPoint(out Vector3 navPoint))
        {
            return;
        }

        Vector3 spawnPosition = navPoint;
        if (prefab is FlyingEnemy)
        {
            spawnPosition.y += _config.FlyingSpawnHeightOffset;
        }

        Vector3 toPlayer = _playerTransform.position - spawnPosition;
        toPlayer.y = 0f;
        Quaternion rotation = toPlayer.sqrMagnitude > 0.01f
            ? Quaternion.LookRotation(toPlayer.normalized)
            : Quaternion.identity;

        EnemyBase enemy = _enemyPool.Get(
            prefab,
            spawnPosition,
            rotation,
            _playerTransform,
            _healthMultiplier,
            _speedMultiplier,
            _damageMultiplier);

        enemy.Defeated += HandleEnemyDefeated;
        _activeEnemies.Add(enemy);
        EnemySpawned?.Invoke(spawnPosition);
    }

    public void EnrageAliveEnemies(float speedMultiplier, float damageMultiplier)
    {
        for (int i = 0; i < _activeEnemies.Count; i++)
        {
            _activeEnemies[i].SetEnraged(speedMultiplier, damageMultiplier);
        }
    }

    private void HandleEnemyDefeated(EnemyBase enemy)
    {
        enemy.Defeated -= HandleEnemyDefeated;
        _activeEnemies.Remove(enemy);

        if (_activeEnemies.Count == 0)
        {
            AllEnemiesDefeated?.Invoke();
        }
    }

    private float CalculateTotalWeight(WavePoolEntry[] pool)
    {
        float total = 0f;
        for (int i = 0; i < pool.Length; i++)
        {
            total += Mathf.Max(0f, pool[i].Weight);
        }

        return total;
    }

    private EnemyBase SelectWeightedPrefab()
    {
        if (_totalPoolWeight <= 0f)
        {
            return null;
        }

        float roll = UnityEngine.Random.Range(0f, _totalPoolWeight);
        float cumulative = 0f;

        for (int i = 0; i < _currentPool.Length; i++)
        {
            cumulative += Mathf.Max(0f, _currentPool[i].Weight);
            if (roll <= cumulative)
            {
                return _currentPool[i].EnemyPrefab;
            }
        }

        return _currentPool[_currentPool.Length - 1].EnemyPrefab;
    }
}
