using System;

[Serializable]
public struct WeaponSlotEntry
{
    public WeaponConfig Config;
    public int Ammo;

    public WeaponSlotEntry(WeaponConfig config, int ammo)
    {
        Config = config;
        Ammo = ammo;
    }
}
