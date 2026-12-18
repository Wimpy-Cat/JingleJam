using UnityEngine;

public class PlayerKillHealer : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Health _playerHealth;
    [SerializeField] private GameObject _playerRoot;

    private void OnEnable()
    {
        EnemyBase.AnyEnemyKilled += HandleAnyEnemyKilled;
    }

    private void OnDisable()
    {
        EnemyBase.AnyEnemyKilled -= HandleAnyEnemyKilled;
    }

    private void HandleAnyEnemyKilled(EnemyConfig config, GameObject instigator, float killHealMultiplier)
    {
        if (instigator != _playerRoot)
        {
            return;
        }

        _playerHealth.Heal(config.KillHealAmount * killHealMultiplier);
    }
}
