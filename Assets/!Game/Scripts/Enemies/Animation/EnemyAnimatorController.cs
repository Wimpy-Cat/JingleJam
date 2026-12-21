using UnityEngine;

public class EnemyAnimatorController : EnemyAnimationDriver
{
    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int NormalizedSpeedHash = Animator.StringToHash("NormalizedSpeed");
    private static readonly int IsMovingHash = Animator.StringToHash("IsMoving");
    private static readonly int IsJumpingHash = Animator.StringToHash("IsJumping");
    private static readonly int IsStaggeredHash = Animator.StringToHash("IsStaggered");
    private static readonly int IsEnragedHash = Animator.StringToHash("IsEnraged");
    private static readonly int AttackHash = Animator.StringToHash("Attack");
    private static readonly int JumpUpHash = Animator.StringToHash("JumpUp");
    private static readonly int JumpDownHash = Animator.StringToHash("JumpDown");
    private static readonly int LandHash = Animator.StringToHash("Land");
    private static readonly int StandUpHash = Animator.StringToHash("StandUp");
    private static readonly int StandUpSpeedHash = Animator.StringToHash("StandUpSpeed");
    private static readonly int DieHash = Animator.StringToHash("Die");

    [Header("Animator")]
    [SerializeField] private Animator _animator;
    [SerializeField] private float _movingThreshold = 0.15f;
    [SerializeField] private float _speedDampTime = 0.08f;

    private float _standUpClipLength = 1f;

    private void Awake()
    {
        CacheStandUpClipLength();
    }

    protected override void OnResetState()
    {
        _animator.Rebind();
        _animator.Update(0f);
        _animator.SetFloat(SpeedHash, 0f);
        _animator.SetFloat(NormalizedSpeedHash, 0f);
        _animator.SetBool(IsMovingHash, false);
        _animator.SetBool(IsJumpingHash, false);
        _animator.SetBool(IsStaggeredHash, false);
        _animator.SetBool(IsEnragedHash, false);
        _animator.SetFloat(StandUpSpeedHash, 1f);
    }

    protected override void OnLocomotionUpdated(float speed, float normalizedSpeed, float deltaTime)
    {
        _animator.SetFloat(SpeedHash, speed, _speedDampTime, deltaTime);
        _animator.SetFloat(NormalizedSpeedHash, normalizedSpeed, _speedDampTime, deltaTime);
        _animator.SetBool(IsMovingHash, !IsJumping && speed > _movingThreshold);
    }

    protected override void OnAttackStarted()
    {
        _animator.SetTrigger(AttackHash);
    }

    protected override void OnJumpUpStarted()
    {
        _animator.SetBool(IsJumpingHash, true);
        _animator.SetTrigger(JumpUpHash);
    }

    protected override void OnJumpDownStarted()
    {
        _animator.SetBool(IsJumpingHash, true);
        _animator.SetTrigger(JumpDownHash);
    }

    protected override void OnLanded()
    {
        _animator.SetBool(IsJumpingHash, false);
        _animator.SetTrigger(LandHash);
    }

    protected override void OnStaggerStarted(float duration)
    {
        _animator.SetBool(IsStaggeredHash, true);
    }

    protected override void OnStaggerEnded()
    {
        _animator.SetBool(IsStaggeredHash, false);
    }

    protected override void OnRecoveredFromKnockdown()
    {
        float targetDuration = Config.StandUpDuration;
        float speed = targetDuration > 0.01f ? _standUpClipLength / targetDuration : 1f;
        _animator.SetFloat(StandUpSpeedHash, speed);
        _animator.SetTrigger(StandUpHash);
    }

    protected override void OnDefeated()
    {
        _animator.SetTrigger(DieHash);
    }

    protected override void OnEnraged()
    {
        _animator.SetBool(IsEnragedHash, true);
    }

    private void CacheStandUpClipLength()
    {
        RuntimeAnimatorController controller = _animator.runtimeAnimatorController;
        if (controller == null)
        {
            return;
        }

        AnimationClip[] clips = controller.animationClips;
        for (int i = 0; i < clips.Length; i++)
        {
            AnimationClip clip = clips[i];
            if (clip != null && clip.name.IndexOf("stand", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                _standUpClipLength = Mathf.Max(0.05f, clip.length);
                return;
            }
        }
    }
}
