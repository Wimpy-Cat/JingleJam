using System;
using UnityEngine;

public class Health : MonoBehaviour, IDamageable
{
    [Header("Settings")]
    [SerializeField] private float _maxHealth = 100f;
    [SerializeField] private bool _applyMetaHealthUpgrade;

    public event Action<DamageInfo> Damaged;
    public event Action<float> Healed;
    public event Action<float, float> HealthChanged;
    public event Action Died;

    private float _currentHealth;
    private bool _isDead;
    private bool _isInvulnerable;

    public float MaxHealth => _maxHealth;
    public float CurrentHealth => _currentHealth;
    public bool IsDead => _isDead;
    public bool IsInvulnerable => _isInvulnerable;

    private void Awake()
    {
        if (_applyMetaHealthUpgrade)
        {
            _maxHealth = Mathf.RoundToInt(_maxHealth * MetaProgression.HealthMultiplier);
        }

        _currentHealth = _maxHealth;
        _isDead = false;
    }

    public void ResetHealth(float maxHealth)
    {
        _maxHealth = maxHealth;
        _currentHealth = _maxHealth;
        _isDead = false;
        HealthChanged?.Invoke(_currentHealth, _maxHealth);
    }

    public void SetInvulnerable(bool isInvulnerable)
    {
        _isInvulnerable = isInvulnerable;
    }

    public void TakeDamage(DamageInfo damageInfo)
    {
        if (_isDead || _isInvulnerable || damageInfo.Amount <= 0f)
        {
            return;
        }

        _currentHealth = Mathf.Max(0f, _currentHealth - damageInfo.Amount);

        Damaged?.Invoke(damageInfo);
        HealthChanged?.Invoke(_currentHealth, _maxHealth);

        if (_currentHealth <= 0f)
        {
            _isDead = true;
            Died?.Invoke();
        }
    }

    public void Heal(float amount)
    {
        if (_isDead || amount <= 0f || _currentHealth >= _maxHealth)
        {
            return;
        }

        float previous = _currentHealth;
        _currentHealth = Mathf.Min(_maxHealth, _currentHealth + amount);
        float actualHealed = _currentHealth - previous;

        if (actualHealed > 0f)
        {
            Healed?.Invoke(actualHealed);
            HealthChanged?.Invoke(_currentHealth, _maxHealth);
        }
    }
}
