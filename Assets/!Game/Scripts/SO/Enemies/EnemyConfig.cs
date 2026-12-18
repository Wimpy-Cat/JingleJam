using UnityEngine;

[CreateAssetMenu(fileName = "data_enemy_config", menuName = "Data/Enemies/Enemy Config")]
public class EnemyConfig : ScriptableObject
{
    [Header("Stats")]
    [SerializeField] private float _maxHealth = 100f;
    [SerializeField] private float _moveSpeed = 5f;
    [SerializeField] private float _rotationSpeed = 8f;
    [SerializeField] private float _stoppingDistance = 1.6f;

    [Header("Knockback")]
    [Tooltip("0 = полное отбрасывание, 1 = иммунитет к отбрасыванию (для жирных врагов).")]
    [Range(0f, 1f)]
    [SerializeField] private float _knockbackResistance;
    [SerializeField] private float _knockbackDamping = 10f;

    [Header("Melee / Contact Attack")]
    [SerializeField] private float _attackDamage = 15f;
    [SerializeField] private float _attackRange = 2f;
    [SerializeField] private float _attackCooldown = 1f;

    [Header("Ground (NavMesh)")]
    [SerializeField] private float _pathUpdateInterval = 0.12f;
    [SerializeField] private float _acceleration = 70f;
    [SerializeField] private float _brakingDeceleration = 120f;

    [Header("Flying")]
    [SerializeField] private float _hoverHeightOffset = 2f;
    [SerializeField] private float _hoverBobAmplitude = 0.35f;
    [SerializeField] private float _hoverBobFrequency = 2.5f;

    [Header("Kill Reward")]
    [SerializeField] private float _killHealAmount = 10f;

    public float MaxHealth => _maxHealth;
    public float MoveSpeed => _moveSpeed;
    public float RotationSpeed => _rotationSpeed;
    public float StoppingDistance => _stoppingDistance;
    public float KnockbackResistance => _knockbackResistance;
    public float KnockbackDamping => _knockbackDamping;
    public float AttackDamage => _attackDamage;
    public float AttackRange => _attackRange;
    public float AttackCooldown => _attackCooldown;
    public float PathUpdateInterval => _pathUpdateInterval;
    public float Acceleration => _acceleration;
    public float BrakingDeceleration => _brakingDeceleration;
    public float HoverHeightOffset => _hoverHeightOffset;
    public float HoverBobAmplitude => _hoverBobAmplitude;
    public float HoverBobFrequency => _hoverBobFrequency;
    public float KillHealAmount => _killHealAmount;
}
