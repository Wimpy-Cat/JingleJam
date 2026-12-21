using System;
using System.Collections.Generic;
using UnityEngine;

public class WaveGiftSpawner : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private WaveSystemConfig _config;
    [SerializeField] private ArenaSpawnLocator _spawnLocator;
    [SerializeField] private GiftPickup _giftPrefab;

    [Header("Pool")]
    [SerializeField] private int _prewarmCount = 4;

    public event Action<Vector3> GiftSpawned;

    private readonly List<GiftPickup> _giftPool = new List<GiftPickup>(8);

    private int _spawnedCount;
    private int _maxGiftsThisWave;

    public int SpawnedCount => _spawnedCount;
    public int MaxGiftsThisWave => _maxGiftsThisWave;
    public bool CanSpawnMore => _spawnedCount < _maxGiftsThisWave;

    private void Awake()
    {
        for (int i = 0; i < _prewarmCount; i++)
        {
            CreatePooledGift();
        }
    }

    public void ConfigureForNewWave(int maxGifts)
    {
        _spawnedCount = 0;
        _maxGiftsThisWave = Mathf.Max(0, maxGifts);

        for (int i = 0; i < _giftPool.Count; i++)
        {
            _giftPool[i].gameObject.SetActive(false);
        }
    }

    public bool TrySpawnGift()
    {
        if (_spawnedCount >= _maxGiftsThisWave)
        {
            return false;
        }

        if (!_spawnLocator.TryFindGiftSpawnPoint(out Vector3 navPoint))
        {
            return false;
        }

        GiftPickup gift = GetAvailableGift();
        Vector3 giftPosition = navPoint + Vector3.up * _config.GiftSpawnYOffset;
        gift.transform.SetPositionAndRotation(giftPosition, Quaternion.identity);
        gift.gameObject.SetActive(true);

        _spawnedCount++;
        GiftSpawned?.Invoke(giftPosition);
        return true;
    }

    private GiftPickup GetAvailableGift()
    {
        for (int i = 0; i < _giftPool.Count; i++)
        {
            if (!_giftPool[i].gameObject.activeSelf)
            {
                return _giftPool[i];
            }
        }

        return CreatePooledGift();
    }

    private GiftPickup CreatePooledGift()
    {
        GiftPickup gift = Instantiate(_giftPrefab, transform);
        gift.gameObject.SetActive(false);
        _giftPool.Add(gift);
        return gift;
    }
}
