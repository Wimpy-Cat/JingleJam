using System;
using UnityEngine;

public enum MetaUpgradeType
{
    Damage,
    Health,
    Speed,
    Ammo
}

public static class MetaProgression
{
    public const int CoinsPerKill = 25;
    public const int MaxUpgradeLevel = 10;
    public const int BaseUpgradeCost = 100;
    public const float CostMultiplier = 1.5f;

    public const float DamageBonusPerLevel = 0.03f;
    public const float HealthBonusPerLevel = 0.05f;
    public const float SpeedBonusPerLevel = 0.03f;
    public const float AmmoBonusPerLevel = 0.10f;

    private const string CoinsKey = "meta_coins";
    private const string DamageLevelKey = "meta_lvl_damage";
    private const string HealthLevelKey = "meta_lvl_health";
    private const string SpeedLevelKey = "meta_lvl_speed";
    private const string AmmoLevelKey = "meta_lvl_ammo";

    public static event Action Changed;

    private static bool _isLoaded;
    private static int _coins;
    private static int _damageLevel;
    private static int _healthLevel;
    private static int _speedLevel;
    private static int _ammoLevel;

    public static int Coins
    {
        get
        {
            EnsureLoaded();
            return _coins;
        }
    }

    public static float DamageMultiplier
    {
        get
        {
            EnsureLoaded();
            return 1f + _damageLevel * DamageBonusPerLevel;
        }
    }

    public static float HealthMultiplier
    {
        get
        {
            EnsureLoaded();
            return 1f + _healthLevel * HealthBonusPerLevel;
        }
    }

    public static float SpeedMultiplier
    {
        get
        {
            EnsureLoaded();
            return 1f + _speedLevel * SpeedBonusPerLevel;
        }
    }

    public static float AmmoMultiplier
    {
        get
        {
            EnsureLoaded();
            return 1f + _ammoLevel * AmmoBonusPerLevel;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        _isLoaded = false;
        Changed = null;
    }

    public static void EnsureLoaded()
    {
        if (_isLoaded)
        {
            return;
        }

        _coins = Mathf.Max(0, PlayerPrefs.GetInt(CoinsKey, 0));
        _damageLevel = Mathf.Clamp(PlayerPrefs.GetInt(DamageLevelKey, 0), 0, MaxUpgradeLevel);
        _healthLevel = Mathf.Clamp(PlayerPrefs.GetInt(HealthLevelKey, 0), 0, MaxUpgradeLevel);
        _speedLevel = Mathf.Clamp(PlayerPrefs.GetInt(SpeedLevelKey, 0), 0, MaxUpgradeLevel);
        _ammoLevel = Mathf.Clamp(PlayerPrefs.GetInt(AmmoLevelKey, 0), 0, MaxUpgradeLevel);
        _isLoaded = true;
    }

    public static int GetLevel(MetaUpgradeType type)
    {
        EnsureLoaded();

        switch (type)
        {
            case MetaUpgradeType.Damage:
                return _damageLevel;
            case MetaUpgradeType.Health:
                return _healthLevel;
            case MetaUpgradeType.Speed:
                return _speedLevel;
            case MetaUpgradeType.Ammo:
                return _ammoLevel;
            default:
                return 0;
        }
    }

    public static int GetCost(MetaUpgradeType type)
    {
        int level = GetLevel(type);
        if (level >= MaxUpgradeLevel)
        {
            return 0;
        }

        return Mathf.RoundToInt(BaseUpgradeCost * Mathf.Pow(CostMultiplier, level));
    }

    public static float GetBonusPercent(MetaUpgradeType type)
    {
        int level = GetLevel(type);
        return level * GetPercentPerLevel(type);
    }

    public static int GetPercentPerLevel(MetaUpgradeType type)
    {
        switch (type)
        {
            case MetaUpgradeType.Damage:
                return 3;
            case MetaUpgradeType.Health:
                return 5;
            case MetaUpgradeType.Speed:
                return 3;
            case MetaUpgradeType.Ammo:
                return 10;
            default:
                return 0;
        }
    }

    public static bool CanAfford(MetaUpgradeType type)
    {
        int level = GetLevel(type);
        if (level >= MaxUpgradeLevel)
        {
            return false;
        }

        return Coins >= GetCost(type);
    }

    public static bool TryBuyUpgrade(MetaUpgradeType type)
    {
        EnsureLoaded();

        int level = GetLevel(type);
        if (level >= MaxUpgradeLevel)
        {
            return false;
        }

        int cost = GetCost(type);
        if (_coins < cost)
        {
            return false;
        }

        _coins -= cost;
        SetLevel(type, level + 1);
        Save();
        Changed?.Invoke();
        return true;
    }

    public static void AddCoins(int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        EnsureLoaded();
        _coins += amount;
        Save();
        Changed?.Invoke();
    }

    public static int GetScaledMaxAmmo(WeaponConfig weapon)
    {
        if (weapon == null)
        {
            return 0;
        }

        if (weapon.InfiniteAmmo)
        {
            return -1;
        }

        return Mathf.CeilToInt(weapon.MaxAmmo * AmmoMultiplier);
    }

    private static void SetLevel(MetaUpgradeType type, int value)
    {
        int clamped = Mathf.Clamp(value, 0, MaxUpgradeLevel);
        switch (type)
        {
            case MetaUpgradeType.Damage:
                _damageLevel = clamped;
                break;
            case MetaUpgradeType.Health:
                _healthLevel = clamped;
                break;
            case MetaUpgradeType.Speed:
                _speedLevel = clamped;
                break;
            case MetaUpgradeType.Ammo:
                _ammoLevel = clamped;
                break;
        }
    }

    private static void Save()
    {
        PlayerPrefs.SetInt(CoinsKey, _coins);
        PlayerPrefs.SetInt(DamageLevelKey, _damageLevel);
        PlayerPrefs.SetInt(HealthLevelKey, _healthLevel);
        PlayerPrefs.SetInt(SpeedLevelKey, _speedLevel);
        PlayerPrefs.SetInt(AmmoLevelKey, _ammoLevel);
        PlayerPrefs.Save();
    }
}
