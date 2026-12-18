using System;
using UnityEngine;

[Serializable]
public struct WeaponSlotEntry
{
    public WeaponConfig Config;
    public int Ammo;
    public Material SkinMaterial;

    public WeaponSlotEntry(WeaponConfig config, int ammo, Material skinMaterial = null)
    {
        Config = config;
        Ammo = ammo;
        SkinMaterial = skinMaterial;
    }
}
