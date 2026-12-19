using UnityEngine;

public class BloodStainPool : MonoBehaviour
{
    private static readonly int SeedId = Shader.PropertyToID("_Seed");
    private static readonly int OpacityId = Shader.PropertyToID("_Opacity");

    [Header("Prefab & Pool")]
    [SerializeField] private Renderer _stainPrefab;
    [SerializeField] private int _maxStains = 48;
    [SerializeField] private float _surfaceOffset = 0.02f;

    [Header("Lifetime")]
    [SerializeField] private float _stainLifetime = 18f;
    [SerializeField] private float _fadeOutDuration = 3f;

    [Header("Raycast")]
    [SerializeField] private LayerMask _surfaceMask = ~0;
    [SerializeField] private float _maxCastDistance = 5f;

    private readonly RaycastHit[] _hitBuffer = new RaycastHit[4];

    private Renderer[] _stains;
    private float[] _ages;
    private float[] _seeds;
    private bool[] _active;
    private MaterialPropertyBlock _propertyBlock;
    private Transform _poolRoot;
    private int _nextIndex;

    private void Awake()
    {
        _propertyBlock = new MaterialPropertyBlock();
        _poolRoot = new GameObject("[BloodStains]").transform;
        _stains = new Renderer[_maxStains];
        _ages = new float[_maxStains];
        _seeds = new float[_maxStains];
        _active = new bool[_maxStains];

        for (int i = 0; i < _maxStains; i++)
        {
            Renderer stain = Instantiate(_stainPrefab, _poolRoot);
            stain.gameObject.SetActive(false);
            _stains[i] = stain;
        }
    }

    private void Update()
    {
        float deltaTime = Time.deltaTime;
        float fadeStart = Mathf.Max(0f, _stainLifetime - _fadeOutDuration);

        for (int i = 0; i < _maxStains; i++)
        {
            if (!_active[i])
            {
                continue;
            }

            _ages[i] += deltaTime;
            if (_ages[i] >= _stainLifetime)
            {
                _active[i] = false;
                _stains[i].gameObject.SetActive(false);
                continue;
            }

            if (_ages[i] > fadeStart)
            {
                float opacity = Mathf.Clamp01((_stainLifetime - _ages[i]) / Mathf.Max(0.01f, _fadeOutDuration));
                ApplyProperties(_stains[i], _seeds[i], opacity);
            }
        }
    }

    private void OnDestroy()
    {
        if (_poolRoot != null)
        {
            Destroy(_poolRoot.gameObject);
        }
    }

    public bool TrySpawnProjectedStain(Vector3 origin, Vector3 castDirection, float minSize, float maxSize)
    {
        int hitCount = Physics.RaycastNonAlloc(
            origin,
            castDirection,
            _hitBuffer,
            _maxCastDistance,
            _surfaceMask,
            QueryTriggerInteraction.Ignore);

        if (hitCount == 0)
        {
            return false;
        }

        RaycastHit closestHit = default;
        float closestDistance = float.MaxValue;
        bool found = false;

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit candidate = _hitBuffer[i];
            if (candidate.collider.GetComponentInParent<IDamageable>() != null)
            {
                continue;
            }

            if (candidate.distance < closestDistance)
            {
                closestDistance = candidate.distance;
                closestHit = candidate;
                found = true;
            }
        }

        if (!found)
        {
            return false;
        }

        PlaceStain(closestHit.point, closestHit.normal, Random.Range(minSize, maxSize));
        return true;
    }

    private void PlaceStain(Vector3 point, Vector3 normal, float size)
    {
        int index = _nextIndex;
        _nextIndex = (_nextIndex + 1) % _maxStains;

        Renderer stain = _stains[index];
        Transform tr = stain.transform;

        Vector3 upHint = Mathf.Abs(normal.y) > 0.99f ? Vector3.forward : Vector3.up;
        Quaternion alignRotation = Quaternion.LookRotation(-normal, upHint);
        Quaternion randomSpin = Quaternion.AngleAxis(Random.Range(0f, 360f), normal);
        tr.SetPositionAndRotation(point + normal * _surfaceOffset, randomSpin * alignRotation);
        tr.localScale = new Vector3(size, size, 1f);

        float seed = Random.Range(0.1f, 99.9f);
        _ages[index] = 0f;
        _seeds[index] = seed;
        _active[index] = true;

        ApplyProperties(stain, seed, 1f);
        stain.gameObject.SetActive(true);
    }

    private void ApplyProperties(Renderer stain, float seed, float opacity)
    {
        stain.GetPropertyBlock(_propertyBlock);
        _propertyBlock.SetFloat(SeedId, seed);
        _propertyBlock.SetFloat(OpacityId, opacity);
        stain.SetPropertyBlock(_propertyBlock);
    }
}
