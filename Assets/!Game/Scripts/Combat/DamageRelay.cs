using UnityEngine;

public class DamageRelay : MonoBehaviour, IDamageable
{
    [SerializeField] private Health _targetHealth;

    public void TakeDamage(DamageInfo damageInfo)
    {
        _targetHealth.TakeDamage(damageInfo);
    }
}
