using UnityEngine;

public class EnemyBloodVfxHandler : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private ShurikenVfxPool _vfxPool;

    [Header("Pooled VFX Prefabs")]
    [SerializeField] private PooledShurikenVfx _hitBloodPrefab;
    [SerializeField] private PooledShurikenVfx _deathBloodPrefab;

    private void OnEnable()
    {
        EnemyHitFeedback.AnyDamaged += HandleEnemyDamaged;
        EnemyHitFeedback.AnyDeathBurst += HandleEnemyDeathBurst;
    }

    private void OnDisable()
    {
        EnemyHitFeedback.AnyDamaged -= HandleEnemyDamaged;
        EnemyHitFeedback.AnyDeathBurst -= HandleEnemyDeathBurst;
    }

    private void HandleEnemyDamaged(Vector3 hitPoint, Vector3 hitNormal)
    {
        Quaternion rotation = hitNormal.sqrMagnitude > 0.001f
            ? Quaternion.LookRotation(hitNormal)
            : Quaternion.identity;

        PooledShurikenVfx vfx = _vfxPool.Get(_hitBloodPrefab, hitPoint, rotation);
        vfx.Play();
    }

    private void HandleEnemyDeathBurst(Vector3 position)
    {
        PooledShurikenVfx vfx = _vfxPool.Get(_deathBloodPrefab, position, Quaternion.identity);
        vfx.Play();
    }
}
