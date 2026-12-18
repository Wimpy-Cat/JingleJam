using UnityEngine;

public class DamageScreenFlash : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Health _playerHealth;
    [SerializeField] private UnityEngine.UI.Image _vignetteImage;

    [Header("Damage Flash Settings")]
    [SerializeField] private float _maxAlpha = 0.78f;
    [SerializeField] private float _referenceDamage = 25f;
    [SerializeField] private float _fadeSpeed = 2.4f;

    [Header("Heal Flash Settings")]
    [SerializeField] private Color _healColor = new Color(0.12f, 0.88f, 0.28f, 1f);
    [SerializeField] private float _healMaxAlpha = 0.55f;
    [SerializeField] private float _referenceHeal = 25f;
    [SerializeField] private float _healFadeSpeed = 3f;

    [Header("Low Health Pulse")]
    [Range(0f, 1f)]
    [SerializeField] private float _lowHealthThreshold = 0.3f;
    [SerializeField] private float _lowHealthMaxAlpha = 0.25f;
    [SerializeField] private float _lowHealthPulseSpeed = 4.5f;

    private float _damageFlashAlpha;
    private float _healFlashAlpha;
    private Color _damageColor;

    private void Awake()
    {
        _damageColor = _vignetteImage.color;
        ApplyColor(_damageColor, 0f);
    }

    private void OnEnable()
    {
        _playerHealth.Damaged += HandleDamaged;
        _playerHealth.Healed += HandleHealed;
    }

    private void Update()
    {
        float deltaTime = Time.deltaTime;

        if (_damageFlashAlpha > 0f)
        {
            _damageFlashAlpha = Mathf.Max(0f, _damageFlashAlpha - _fadeSpeed * deltaTime);
        }

        if (_healFlashAlpha > 0f)
        {
            _healFlashAlpha = Mathf.Max(0f, _healFlashAlpha - _healFadeSpeed * deltaTime);
        }

        float lowHpAlpha = EvaluateLowHealthAlpha();
        float redAlpha = Mathf.Max(_damageFlashAlpha, lowHpAlpha);
        float finalAlpha = Mathf.Max(redAlpha, _healFlashAlpha);

        if (finalAlpha <= 0f)
        {
            ApplyColor(_damageColor, 0f);
            return;
        }

        Color activeColor = _damageColor;
        if (_healFlashAlpha > 0f)
        {
            float healWeight = _healFlashAlpha / (redAlpha + _healFlashAlpha);
            activeColor = Color.Lerp(_damageColor, _healColor, healWeight);
        }

        ApplyColor(activeColor, finalAlpha);
    }

    private void OnDisable()
    {
        _playerHealth.Damaged -= HandleDamaged;
        _playerHealth.Healed -= HandleHealed;
    }

    private void HandleDamaged(DamageInfo damageInfo)
    {
        float intensity = Mathf.Clamp01(damageInfo.Amount / Mathf.Max(1f, _referenceDamage));
        float targetAlpha = Mathf.Lerp(0.35f * _maxAlpha, _maxAlpha, intensity);
        _damageFlashAlpha = Mathf.Max(_damageFlashAlpha, targetAlpha);
    }

    private void HandleHealed(float amount)
    {
        float intensity = Mathf.Clamp01(amount / Mathf.Max(1f, _referenceHeal));
        float targetAlpha = Mathf.Lerp(0.45f * _healMaxAlpha, _healMaxAlpha, intensity);
        _healFlashAlpha = Mathf.Max(_healFlashAlpha, targetAlpha);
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

    private void ApplyColor(Color color, float alpha)
    {
        color.a = alpha;
        _vignetteImage.color = color;
    }
}
