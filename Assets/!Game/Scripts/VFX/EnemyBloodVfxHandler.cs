using UnityEngine;

public class EnemyBloodVfxHandler : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private ShurikenVfxPool _vfxPool;
    [SerializeField] private BloodStainPool _stainPool;

    [Header("Pooled VFX Prefabs")]
    [SerializeField] private PooledShurikenVfx _hitBloodPrefab;
    [SerializeField] private PooledShurikenVfx _deathBloodPrefab;

    [Header("Surface Stains")]
    [SerializeField] private float _hitStainMinSize = 0.55f;
    [SerializeField] private float _hitStainMaxSize = 0.95f;
    [SerializeField] private float _deathPoolMinSize = 1.4f;
    [SerializeField] private float _deathPoolMaxSize = 2.1f;
    [SerializeField] private int _deathSplashCount = 3;
    [SerializeField] private float _deathSplashRadius = 1.15f;
    [SerializeField] private float _deathSplashMinSize = 0.45f;
    [SerializeField] private float _deathSplashMaxSize = 0.85f;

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

        _stainPool.TrySpawnProjectedStain(hitPoint + Vector3.up * 0.25f, Vector3.down, _hitStainMinSize, _hitStainMaxSize);
        if (hitNormal.sqrMagnitude > 0.001f)
        {
            _stainPool.TrySpawnProjectedStain(hitPoint, -hitNormal, _hitStainMinSize * 0.85f, _hitStainMaxSize * 0.85f);
        }
    }

    private void HandleEnemyDeathBurst(Vector3 position)
    {
        PooledShurikenVfx vfx = _vfxPool.Get(_deathBloodPrefab, position, Quaternion.identity);
        vfx.Play();

        _stainPool.TrySpawnProjectedStain(position + Vector3.up * 0.25f, Vector3.down, _deathPoolMinSize, _deathPoolMaxSize);

        for (int i = 0; i < _deathSplashCount; i++)
        {
            Vector2 offset = Random.insideUnitCircle * _deathSplashRadius;
            Vector3 splashOrigin = position + new Vector3(offset.x, 0.35f, offset.y);
            _stainPool.TrySpawnProjectedStain(splashOrigin, Vector3.down, _deathSplashMinSize, _deathSplashMaxSize);
        }
    }
}
