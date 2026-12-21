using System;
using UnityEngine;

public class EnemyHitFeedback : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    [Header("References")]
    [SerializeField] private EnemyBase _enemy;
    [SerializeField] private Health _health;
    [SerializeField] private Renderer[] _renderers;

    [Header("Hit Flash")]
    [SerializeField] private Color _flashColor = new Color(1f, 0.1f, 0.1f, 1f);
    [SerializeField] private Color _flashEmissionColor = new Color(0.95f, 0.08f, 0.08f, 1f);
    [SerializeField] private float _flashDuration = 0.12f;

    [Header("Blood VFX")]
    [SerializeField] private float _deathVfxYOffset = 0.9f;

    public static event Action<Vector3, Vector3> AnyDamaged;
    public static event Action<Vector3> AnyDeathBurst;

    private MaterialPropertyBlock _propertyBlock;
    private Color[] _defaultColors;
    private float _flashTimer;
    private bool _isFlashing;

    private void Awake()
    {
        _propertyBlock = new MaterialPropertyBlock();
        _defaultColors = new Color[_renderers.Length];

        for (int i = 0; i < _renderers.Length; i++)
        {
            _defaultColors[i] = _renderers[i].sharedMaterial.GetColor(BaseColorId);
        }
    }

    private void OnEnable()
    {
        _health.Damaged += HandleDamaged;
        if (_enemy != null)
        {
            _enemy.DeathImpactBurst += HandleDeathImpactBurst;
        }
        else
        {
            _health.Died += HandleDied;
        }

        ResetFlash();
    }

    private void Update()
    {
        if (!_isFlashing)
        {
            return;
        }

        _flashTimer -= Time.deltaTime;
        if (_flashTimer <= 0f)
        {
            ResetFlash();
            return;
        }

        float t = Mathf.Clamp01(_flashTimer / _flashDuration);
        ApplyFlash(t);
    }

    private void OnDisable()
    {
        _health.Damaged -= HandleDamaged;
        if (_enemy != null)
        {
            _enemy.DeathImpactBurst -= HandleDeathImpactBurst;
        }
        else
        {
            _health.Died -= HandleDied;
        }

        ResetFlash();
    }

    private void HandleDamaged(DamageInfo damageInfo)
    {
        _flashTimer = _flashDuration;
        _isFlashing = true;
        ApplyFlash(1f);

        AnyDamaged?.Invoke(damageInfo.HitPoint, damageInfo.HitNormal);
    }

    private void HandleDied()
    {
        AnyDeathBurst?.Invoke(transform.position + Vector3.up * _deathVfxYOffset);
    }

    private void HandleDeathImpactBurst(Vector3 impactPoint)
    {
        AnyDeathBurst?.Invoke(impactPoint);
    }

    private void ApplyFlash(float intensity)
    {
        Color emission = Color.Lerp(Color.black, _flashEmissionColor, intensity);

        for (int i = 0; i < _renderers.Length; i++)
        {
            Renderer target = _renderers[i];
            Color color = Color.Lerp(_defaultColors[i], _flashColor, intensity);
            target.GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetColor(BaseColorId, color);
            _propertyBlock.SetColor(EmissionColorId, emission);
            target.SetPropertyBlock(_propertyBlock);
        }
    }

    private void ResetFlash()
    {
        _isFlashing = false;
        _flashTimer = 0f;

        for (int i = 0; i < _renderers.Length; i++)
        {
            Renderer target = _renderers[i];
            target.GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetColor(BaseColorId, _defaultColors[i]);
            _propertyBlock.SetColor(EmissionColorId, Color.black);
            target.SetPropertyBlock(_propertyBlock);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticEvents()
    {
        AnyDamaged = null;
        AnyDeathBurst = null;
    }
}
