using UnityEngine;
using UnityEngine.UI;

public class DamageScreenFlash : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Health _playerHealth;
    [SerializeField] private Image _vignetteImage;

    [Header("Flash Settings")]
    [SerializeField] private float _maxAlpha = 0.78f;
    [SerializeField] private float _referenceDamage = 25f;
    [SerializeField] private float _fadeSpeed = 2.4f;

    [Header("Low Health Pulse")]
    [Range(0f, 1f)]
    [SerializeField] private float _lowHealthThreshold = 0.3f;
    [SerializeField] private float _lowHealthMaxAlpha = 0.25f;
    [SerializeField] private float _lowHealthPulseSpeed = 4.5f;

    private float _flashAlpha;
    private Color _baseColor;

    private void Awake()
    {
        _baseColor = _vignetteImage.color;
        ApplyAlpha(0f);
    }

    private void OnEnable()
    {
        _playerHealth.Damaged += HandleDamaged;
    }

    private void Update()
    {
        if (_flashAlpha > 0f)
        {
            _flashAlpha = Mathf.Max(0f, _flashAlpha - _fadeSpeed * Time.deltaTime);
        }

        float lowHpAlpha = EvaluateLowHealthAlpha();
        float finalAlpha = Mathf.Max(_flashAlpha, lowHpAlpha);
        ApplyAlpha(finalAlpha);
    }

    private void OnDisable()
    {
        _playerHealth.Damaged -= HandleDamaged;
    }

    private void HandleDamaged(DamageInfo damageInfo)
    {
        float intensity = Mathf.Clamp01(damageInfo.Amount / Mathf.Max(1f, _referenceDamage));
        float targetAlpha = Mathf.Lerp(0.35f * _maxAlpha, _maxAlpha, intensity);
        _flashAlpha = Mathf.Max(_flashAlpha, targetAlpha);
    }

    private float EvaluateLowHealthAlpha()
    {
        if (_playerHealth.IsDead || _playerHealth.MaxHealth <= 0f)
        {
            return 0f;
        }

        float ratio = _playerHealth.CurrentHealth / _playerHealth.MaxHealth;
        if (ratio >= _lowHealthThreshold)
        {
            return 0f;
        }

        float severity = 1f - (ratio / _lowHealthThreshold);
        float pulse = 0.65f + 0.35f * Mathf.Sin(Time.time * _lowHealthPulseSpeed);
        return severity * _lowHealthMaxAlpha * pulse;
    }

    private void ApplyAlpha(float alpha)
    {
        _baseColor.a = alpha;
        _vignetteImage.color = _baseColor;
    }
}
