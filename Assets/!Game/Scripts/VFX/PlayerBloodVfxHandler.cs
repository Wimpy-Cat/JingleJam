using UnityEngine;

public class PlayerBloodVfxHandler : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Health _playerHealth;
    [SerializeField] private ShurikenVfxPool _vfxPool;
    [SerializeField] private BloodStainPool _stainPool;
    [SerializeField] private Transform _playerRoot;
    [SerializeField] private Transform _cameraTransform;

    [Header("Pooled VFX Prefabs")]
    [SerializeField] private PooledShurikenVfx _hitBloodPrefab;
    [SerializeField] private PooledShurikenVfx _deathBloodPrefab;

    [Header("First-Person Burst Placement")]
    [SerializeField] private float _forwardSpawnOffset = 0.65f;
    [SerializeField] private float _verticalSpawnOffset = -0.25f;
    [SerializeField] private float _hitSideOffset = 0.2f;

    [Header("Surface Stains")]
    [SerializeField] private float _hitStainMinSize = 0.65f;
    [SerializeField] private float _hitStainMaxSize = 1.05f;
    [SerializeField] private float _deathPoolMinSize = 1.5f;
    [SerializeField] private float _deathPoolMaxSize = 2.2f;
    [SerializeField] private int _deathSplashCount = 3;
    [SerializeField] private float _deathSplashRadius = 1.2f;

    private void OnEnable()
    {
        _playerHealth.Damaged += HandleDamaged;
        _playerHealth.Died += HandleDied;
    }

    private void OnDisable()
    {
        _playerHealth.Damaged -= HandleDamaged;
        _playerHealth.Died -= HandleDied;
    }

    private void HandleDamaged(DamageInfo damageInfo)
    {
        Vector3 hitDir = damageInfo.HitNormal.sqrMagnitude > 0.001f
            ? damageInfo.HitNormal.normalized
            : -_cameraTransform.forward;

        Vector3 burstPos = _cameraTransform.position
            + _cameraTransform.forward * _forwardSpawnOffset
            + Vector3.up * _verticalSpawnOffset
            + hitDir * _hitSideOffset;

        Quaternion rotation = Quaternion.LookRotation(hitDir);
        PooledShurikenVfx vfx = _vfxPool.Get(_hitBloodPrefab, burstPos, rotation);
        vfx.Play();

        Vector3 floorOrigin = _playerRoot.position + Vector3.up * 0.35f;
        _stainPool.TrySpawnProjectedStain(floorOrigin, Vector3.down, _hitStainMinSize, _hitStainMaxSize);

        if (damageInfo.Impulse.sqrMagnitude > 0.01f)
        {
            _stainPool.TrySpawnProjectedStain(floorOrigin, damageInfo.Impulse.normalized, _hitStainMinSize * 0.85f, _hitStainMaxSize * 0.85f);
        }
    }

    private void HandleDied()
    {
        Vector3 center = _playerRoot.position + Vector3.up * 0.8f;
        PooledShurikenVfx vfx = _vfxPool.Get(_deathBloodPrefab, center, Quaternion.identity);
        vfx.Play();

        _stainPool.TrySpawnProjectedStain(center, Vector3.down, _deathPoolMinSize, _deathPoolMaxSize);

        for (int i = 0; i < _deathSplashCount; i++)
        {
            Vector2 offset = Random.insideUnitCircle * _deathSplashRadius;
            Vector3 splashOrigin = _playerRoot.position + new Vector3(offset.x, 0.45f, offset.y);
            _stainPool.TrySpawnProjectedStain(splashOrigin, Vector3.down, _hitStainMinSize, _hitStainMaxSize);
        }
    }
}
