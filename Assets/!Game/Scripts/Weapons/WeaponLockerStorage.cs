using System;
using System.Collections.Generic;
using UnityEngine;

public class WeaponLockerStorage : MonoBehaviour
{
    public event Action ContentsChanged;
    public event Action<WeaponConfig> WeaponTaken;

    private readonly List<WeaponSlotEntry> _storedWeapons = new List<WeaponSlotEntry>(16);

    public int StoredCount => _storedWeapons.Count;

    public WeaponSlotEntry GetEntry(int index)
    {
        return _storedWeapons[index];
    }

    public void StoreWeapon(WeaponConfig weapon, int ammo, Material skinMaterial = null)
    {
        int storedAmmo = weapon.InfiniteAmmo ? -1 : ammo;
        _storedWeapons.Add(new WeaponSlotEntry(weapon, storedAmmo, skinMaterial));
        ContentsChanged?.Invoke();
    }

    public bool TrySwapWithPlayerSlot(int lockerIndex, PlayerWeaponController weaponController)
    {
        if (lockerIndex < 0 || lockerIndex >= _storedWeapons.Count)
        {
            return false;
        }

        WeaponSlotEntry selected = _storedWeapons[lockerIndex];

        if (!weaponController.HasBonusWeapon)
        {
            _storedWeapons.RemoveAt(lockerIndex);
            weaponController.EquipBonusWeapon(selected.Config, selected.Ammo, selected.SkinMaterial);
            ContentsChanged?.Invoke();
            WeaponTaken?.Invoke(selected.Config);
            return true;
        }

        WeaponSlotEntry previousPlayerWeapon = weaponController.SwapBonusWeapon(selected.Config, selected.Ammo, selected.SkinMaterial);
        _storedWeapons[lockerIndex] = previousPlayerWeapon;
        ContentsChanged?.Invoke();
        WeaponTaken?.Invoke(selected.Config);
        return true;
    }
}
