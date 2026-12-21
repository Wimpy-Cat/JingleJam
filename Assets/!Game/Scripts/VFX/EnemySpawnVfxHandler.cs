using UnityEngine;

public class EnemySpawnVfxHandler : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private ShurikenVfxPool _vfxPool;
    [SerializeField] private PooledShurikenVfx _spawnVfxPrefab;

    [Header("Placement")]
    [SerializeField] private float _surfaceOffset = 0.06f;

    private void OnEnable()
    {
        EnemyBase.AnySpawned += HandleEnemySpawned;
    }

    private void OnDisable()
    {
        EnemyBase.AnySpawned -= HandleEnemySpawned;
    }

    private void HandleEnemySpawned(Vector3 spawnPosition)
    {
        Vector3 position = spawnPosition + Vector3.up * _surfaceOffset;
        Quaternion rotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);

        PooledShurikenVfx vfx = _vfxPool.Get(_spawnVfxPrefab, position, rotation);
        vfx.Play();
    }
}
