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

    [Header("Knockdown")]
    [SerializeField] private bool _canBeKnockedDown = true;
    [Tooltip("< 0 = использовать время из MovementConfig игрока.")]
    [SerializeField] private float _knockdownDurationOverride = -1f;
    [SerializeField] private float _standUpDuration = 1.2f;

    [Header("Death Launch")]
    [SerializeField] private float _deathLaunchSpeed = 16f;
    [SerializeField] private float _deathLaunchUpSpeed = 4.5f;
    [SerializeField] private float _deathFlightMaxDuration = 1.1f;

    [Header("Melee / Contact Attack")]
    [SerializeField] private float _attackDamage = 15f;
    [SerializeField] private float _attackRange = 2f;
    [SerializeField] private float _attackCooldown = 1f;

    [Header("Ground (NavMesh)")]
    [SerializeField] private float _pathUpdateInterval = 0.12f;
    [SerializeField] private float _acceleration = 70f;
    [SerializeField] private float _brakingDeceleration = 120f;

    [Header("Flying")]
    [SerializeField] private float _hoverHeightOffset = 1.35f;
    [SerializeField] private float _hoverBobAmplitude = 0.35f;
    [SerializeField] private float _hoverBobFrequency = 2.5f;
    [SerializeField] private float _climbSpeedMultiplier = 1.6f;

    [Header("Jump & Drop")]
    [SerializeField] private float _jumpSpeed = 8f;
    [SerializeField] private float _minJumpDuration = 0.25f;
    [SerializeField] private float _jumpUpArcHeight = 1.35f;
    [SerializeField] private float _dropDownArcHeight = 0.55f;
    [SerializeField] private float _minVerticalDiff = 0.45f;
    [SerializeField] private float _maxJumpUpHeight = 3.2f;
    [SerializeField] private float _maxDropDownHeight = 10f;
    [SerializeField] private float _jumpProbeDistance = 1.6f;
    [SerializeField] private float _jumpCheckInterval = 0.16f;
    [SerializeField] private float _jumpCooldown = 0.35f;

    [Header("Kill Reward")]
    [SerializeField] private float _killHealAmount = 10f;

    [Header("Audio")]
    [SerializeField] private AudioClip[] _hurtClips;
    [SerializeField] private AudioClip[] _deathClips;
    [SerializeField] private AudioClip[] _footstepClips;
    [SerializeField] private AudioClip[] _jumpClips;
    [SerializeField] private AudioClip[] _landClips;
    [SerializeField] private AudioClip[] _combatVoiceClips;
    [SerializeField] private AudioClip[] _enragedVoiceClips;

    public float MaxHealth => _maxHealth;
    public float MoveSpeed => _moveSpeed;
    public float RotationSpeed => _rotationSpeed;
    public float StoppingDistance => _stoppingDistance;
    public float KnockbackResistance => _knockbackResistance;
    public float KnockbackDamping => _knockbackDamping;
    public bool CanBeKnockedDown => _canBeKnockedDown;
    public float KnockdownDurationOverride => _knockdownDurationOverride;
    public float StandUpDuration => _standUpDuration;
    public float DeathLaunchSpeed => _deathLaunchSpeed;
    public float DeathLaunchUpSpeed => _deathLaunchUpSpeed;
    public float DeathFlightMaxDuration => _deathFlightMaxDuration;
    public float AttackDamage => _attackDamage;
    public float AttackRange => _attackRange;
    public float AttackCooldown => _attackCooldown;
    public float PathUpdateInterval => _pathUpdateInterval;
    public float Acceleration => _acceleration;
    public float BrakingDeceleration => _brakingDeceleration;
    public float HoverHeightOffset => _hoverHeightOffset;
    public float HoverBobAmplitude => _hoverBobAmplitude;
    public float HoverBobFrequency => _hoverBobFrequency;
    public float ClimbSpeedMultiplier => _climbSpeedMultiplier;
    public float JumpSpeed => _jumpSpeed;
    public float MinJumpDuration => _minJumpDuration;
    public float JumpUpArcHeight => _jumpUpArcHeight;
    public float DropDownArcHeight => _dropDownArcHeight;
    public float MinVerticalDiff => _minVerticalDiff;
    public float MaxJumpUpHeight => _maxJumpUpHeight;
    public float MaxDropDownHeight => _maxDropDownHeight;
    public float JumpProbeDistance => _jumpProbeDistance;
    public float JumpCheckInterval => _jumpCheckInterval;
    public float JumpCooldown => _jumpCooldown;
    public float KillHealAmount => _killHealAmount;
    public AudioClip[] HurtClips => _hurtClips;
    public AudioClip[] DeathClips => _deathClips;
    public AudioClip[] FootstepClips => _footstepClips;
    public AudioClip[] JumpClips => _jumpClips;
    public AudioClip[] LandClips => _landClips;
    public AudioClip[] CombatVoiceClips => _combatVoiceClips;
    public AudioClip[] EnragedVoiceClips => _enragedVoiceClips;
}
