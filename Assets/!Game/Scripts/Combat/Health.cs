using System;
using UnityEngine;

public class Health : MonoBehaviour, IDamageable
{
    [Header("Settings")]
    [SerializeField] private float _maxHealth = 100f;

    public event Action<DamageInfo> Damaged;
    public event Action<float, float> HealthChanged;
    public event Action Died;

    private float _currentHealth;
    private bool _isDead;

    public float MaxHealth => _maxHealth;
    public float CurrentHealth => _currentHealth;
    public bool IsDead => _isDead;

    private void Awake()
    {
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

    public void TakeDamage(DamageInfo damageInfo)
    {
        if (_isDead || damageInfo.Amount <= 0f)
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
}
