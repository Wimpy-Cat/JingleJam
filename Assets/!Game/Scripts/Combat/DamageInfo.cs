using UnityEngine;

public enum EnemyHitReaction
{
    None,
    Slow,
    Stagger
}

public readonly struct DamageInfo
{
    public readonly float Amount;
    public readonly Vector3 HitPoint;
    public readonly Vector3 HitNormal;
    public readonly Vector3 Impulse;
    public readonly GameObject Instigator;
    public readonly float KillHealMultiplier;
    public readonly EnemyHitReaction HitReaction;
    public readonly float HitReactionDuration;
    public readonly float SlowSpeedMultiplier;

    public DamageInfo(
        float amount,
        Vector3 hitPoint,
        Vector3 hitNormal,
        Vector3 impulse,
        GameObject instigator,
        float killHealMultiplier = 1f,
        EnemyHitReaction hitReaction = EnemyHitReaction.None,
        float hitReactionDuration = 0f,
        float slowSpeedMultiplier = 1f)
    {
        Amount = amount;
        HitPoint = hitPoint;
        HitNormal = hitNormal;
        Impulse = impulse;
        Instigator = instigator;
        KillHealMultiplier = killHealMultiplier;
        HitReaction = hitReaction;
        HitReactionDuration = hitReactionDuration;
        SlowSpeedMultiplier = slowSpeedMultiplier;
    }
}
