using UnityEngine;

public readonly struct DamageInfo
{
    public readonly float Amount;
    public readonly Vector3 HitPoint;
    public readonly Vector3 HitNormal;
    public readonly Vector3 Impulse;
    public readonly GameObject Instigator;
    public readonly float KillHealMultiplier;

    public DamageInfo(
        float amount,
        Vector3 hitPoint,
        Vector3 hitNormal,
        Vector3 impulse,
        GameObject instigator,
        float killHealMultiplier = 1f)
    {
        Amount = amount;
        HitPoint = hitPoint;
        HitNormal = hitNormal;
        Impulse = impulse;
        Instigator = instigator;
        KillHealMultiplier = killHealMultiplier;
    }
}
