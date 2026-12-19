using UnityEngine;

public class ExplosionVfxHandler : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private ShurikenVfxPool _vfxPool;
    [SerializeField] private PooledShurikenVfx _explosionPrefab;
    [SerializeField] private Light _explosionLight;
    [SerializeField] private BloodStainPool _ashStainPool;

    [Header("Scale & Light Flash")]
    [SerializeField] private float _referenceRadius = 4.5f;
    [SerializeField] private float _minScale = 0.55f;
    [SerializeField] private float _maxScale = 1.75f;
    [SerializeField] private float _surfaceOffset = 0.12f;
    [SerializeField] private float _flashIntensity = 10f;
    [SerializeField] private float _flashDuration = 0.22f;

    [Header("Ash Stains")]
    [SerializeField] private float _mainAshMinSize = 3.2f;
    [SerializeField] private float _mainAshMaxSize = 4.4f;

    private float _flashTimer;

    private void Awake()
    {
        _explosionLight.intensity = 0f;
    }

    private void OnEnable()
    {
        Projectile.AnyExploded += HandleExploded;
    }

    private void Update()
    {
        if (_flashTimer <= 0f)
        {
            return;
        }

        _flashTimer -= Time.deltaTime;
        float t = Mathf.Clamp01(_flashTimer / Mathf.Max(0.01f, _flashDuration));
        _explosionLight.intensity = _flashIntensity * (t * t);
    }

    private void OnDisable()
    {
        Projectile.AnyExploded -= HandleExploded;
        _flashTimer = 0f;
        _explosionLight.intensity = 0f;
    }

    private void HandleExploded(Vector3 hitPoint, Vector3 hitNormal, float explosionRadius, bool hitStaticSurface)
    {
        Vector3 normal = hitNormal.sqrMagnitude > 0.001f ? hitNormal.normalized : Vector3.up;
        Vector3 spawnPos = hitPoint + normal * _surfaceOffset;
        Quaternion rotation = Quaternion.LookRotation(normal);

        PooledShurikenVfx vfx = _vfxPool.Get(_explosionPrefab, spawnPos, rotation);
        float scale = Mathf.Clamp(explosionRadius / Mathf.Max(0.1f, _referenceRadius), _minScale, _maxScale);
        vfx.transform.localScale = new Vector3(scale, scale, scale);
        vfx.Play();

        _explosionLight.transform.position = hitPoint + normal * 0.5f;
        _explosionLight.intensity = _flashIntensity;
        _flashTimer = _flashDuration;

        SpawnAshStains(hitPoint, normal, scale, hitStaticSurface);
    }

    private void SpawnAshStains(Vector3 hitPoint, Vector3 normal, float scale, bool hitStaticSurface)
    {
        if (hitStaticSurface)
        {
            Vector3 probeOrigin = hitPoint + normal * 0.35f;
            if (_ashStainPool.TrySpawnProjectedStain(probeOrigin, -normal, _mainAshMinSize * scale, _mainAshMaxSize * scale))
            {
                return;
            }
        }

        _ashStainPool.TrySpawnProjectedStain(hitPoint + Vector3.up * 0.25f, Vector3.down, _mainAshMinSize * scale, _mainAshMaxSize * scale);
    }
}
