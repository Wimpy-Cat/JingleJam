using System;
using System.Collections.Generic;
using UnityEngine;

public class WaveEnemySpawner : MonoBehaviour
{
    private const int VisibilityBlockingMask = 51;

    [Header("References")]
    [SerializeField] private WaveSystemConfig _config;
    [SerializeField] private EnemyPool _enemyPool;
    [SerializeField] private ArenaSpawnLocator _spawnLocator;
    [SerializeField] private Transform _playerTransform;

    [Header("Relocation (Anti-Stuck / Keep Nearby)")]
    [SerializeField] private float _relocateCheckInterval = 0.6f;
    [SerializeField] private float _teleportDistance = 24.0f;
    [SerializeField] private float _stuckTeleportDistance = 12.0f;
    [SerializeField] private float _stuckDuration = 3.0f;
    [SerializeField] private float _visibleConeDot = 0.35f;

    public event Action<Vector3> EnemySpawned;
    public event Action AllEnemiesDefeated;

    private readonly List<EnemyBase> _activeEnemies = new List<EnemyBase>(32);
    private readonly List<float> _stuckTimers = new List<float>(32);

    private WavePoolEntry[] _currentPool;
    private Camera _playerCamera;
    private float _totalPoolWeight;
    private float _healthMultiplier;
    private float _speedMultiplier;
    private float _damageMultiplier;
    private float _relocateCheckTimer;

    public int AliveCount => _activeEnemies.Count;

    private void Start()
    {
        _playerCamera = Camera.main;
    }

    private void Update()
    {
        if (_activeEnemies.Count == 0)
        {
            return;
        }

        _relocateCheckTimer -= Time.deltaTime;
        if (_relocateCheckTimer > 0f)
        {
            return;
        }

        _relocateCheckTimer = _relocateCheckInterval;
        TickRelocationChecks(_relocateCheckInterval);
    }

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

        Vector3 viewerForward = _playerCamera != null ? _playerCamera.transform.forward : _playerTransform.forward;
        if (!_spawnLocator.TryFindSpawnPoint(viewerForward, out Vector3 navPoint))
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
        _stuckTimers.Add(0f);
        EnemySpawned?.Invoke(spawnPosition);
    }

    public void EnrageAliveEnemies(float speedMultiplier, float damageMultiplier)
    {
        for (int i = 0; i < _activeEnemies.Count; i++)
        {
            _activeEnemies[i].SetEnraged(speedMultiplier, damageMultiplier);
        }
    }

    public void ForceKillAll()
    {
        for (int i = _activeEnemies.Count - 1; i >= 0; i--)
        {
            _activeEnemies[i].ForceKill();
        }
    }

    private void TickRelocationChecks(float interval)
    {
        if (_playerCamera == null)
        {
            _playerCamera = Camera.main;
        }

        Vector3 viewerPos = _playerTransform.position;
        Vector3 viewerForward = _playerCamera != null ? _playerCamera.transform.forward : _playerTransform.forward;
        float teleportDistSqr = _teleportDistance * _teleportDistance;
        float stuckDistSqr = _stuckTeleportDistance * _stuckTeleportDistance;

        for (int i = 0; i < _activeEnemies.Count; i++)
        {
            EnemyBase enemy = _activeEnemies[i];
            float distSqr = (enemy.transform.position - viewerPos).sqrMagnitude;

            if (enemy.IsNavigationStuck())
            {
                _stuckTimers[i] += interval;
            }
            else
            {
                _stuckTimers[i] = 0f;
            }

            bool isTooFar = distSqr >= teleportDistSqr;
            bool isStuckTooLong = _stuckTimers[i] >= _stuckDuration && distSqr >= stuckDistSqr;

            if (!isTooFar && !isStuckTooLong)
            {
                continue;
            }

            if (IsVisibleToPlayer(viewerPos, viewerForward, enemy.transform.position))
            {
                continue;
            }

            if (_spawnLocator.TryFindRelocationPoint(viewerForward, out Vector3 newPos))
            {
                if (enemy is FlyingEnemy)
                {
                    newPos.y += _config.FlyingSpawnHeightOffset;
                }

                enemy.Relocate(newPos);
                _stuckTimers[i] = 0f;
            }
        }
    }

    private bool IsVisibleToPlayer(Vector3 viewerPos, Vector3 viewerForward, Vector3 enemyPos)
    {
        Vector3 eyePos = viewerPos + Vector3.up * 1.4f;
        Vector3 targetPos = enemyPos + Vector3.up * 1.0f;
        Vector3 toEnemy = targetPos - eyePos;
        float dist = toEnemy.magnitude;

        if (dist < 0.1f)
        {
            return true;
        }

        float dot = Vector3.Dot(viewerForward.normalized, toEnemy / dist);
        if (dot < _visibleConeDot)
        {
            return false;
        }

        return !Physics.Linecast(eyePos, targetPos, VisibilityBlockingMask, QueryTriggerInteraction.Ignore);
    }

    private void HandleEnemyDefeated(EnemyBase enemy)
    {
        enemy.Defeated -= HandleEnemyDefeated;
        int index = _activeEnemies.IndexOf(enemy);
        if (index >= 0)
        {
            _activeEnemies.RemoveAt(index);
            _stuckTimers.RemoveAt(index);
        }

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
