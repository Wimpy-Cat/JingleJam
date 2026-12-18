using System;
using UnityEngine;

public class WaveGiftSpawner : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private WaveSystemConfig _config;
    [SerializeField] private ArenaSpawnLocator _spawnLocator;
    [SerializeField] private GiftPickup _giftPrefab;

    public event Action<Vector3> GiftSpawned;

    private GiftPickup _reusableGift;
    private bool _hasSpawnedThisWave;

    private void Awake()
    {
        _reusableGift = Instantiate(_giftPrefab);
        _reusableGift.gameObject.SetActive(false);
    }

    public void ResetForNewWave()
    {
        _hasSpawnedThisWave = false;
        _reusableGift.gameObject.SetActive(false);
    }

    public bool TrySpawnGift()
    {
        if (_hasSpawnedThisWave)
        {
            return true;
        }

        if (!_spawnLocator.TryFindSpawnPoint(out Vector3 navPoint))
        {
            return false;
        }

        _hasSpawnedThisWave = true;
        Vector3 giftPosition = navPoint + Vector3.up * _config.GiftSpawnYOffset;
        _reusableGift.transform.SetPositionAndRotation(giftPosition, Quaternion.identity);
        _reusableGift.gameObject.SetActive(true);
        GiftSpawned?.Invoke(giftPosition);
        return true;
    }
}
