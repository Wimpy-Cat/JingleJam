using UnityEngine;
using UnityEngine.InputSystem;

public class CheatConsole : MonoBehaviour
{
    [Header("Player References")]
    [SerializeField] private Health _playerHealth;
    [SerializeField] private PlayerMovement _playerMovement;
    [SerializeField] private PlayerCameraController _cameraController;
    [SerializeField] private PlayerWeaponController _weaponController;
    [SerializeField] private PlayerMeleeAttacker _meleeAttacker;
    [SerializeField] private PlayerInteractor _interactor;
    [SerializeField] private WeaponLockerStorage _lockerStorage;

    [Header("Weapons")]
    [SerializeField] private WeaponConfig[] _allWeapons;

    [Header("Waves")]
    [SerializeField] private WaveController _waveController;

    private const string InputControlName = "CheatConsoleInput";

    private bool _isOpen;
    private bool _focusInputNextFrame;
    private string _commandInput = string.Empty;
    private string _statusMessage = string.Empty;

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }

        if (keyboard.backquoteKey.wasPressedThisFrame || keyboard.f1Key.wasPressedThisFrame)
        {
            ToggleConsole();
        }
    }

    private void OnGUI()
    {
        if (!_isOpen)
        {
            return;
        }

        Event currentEvent = Event.current;
        if (currentEvent.type == EventType.KeyDown &&
            (currentEvent.keyCode == KeyCode.Return || currentEvent.keyCode == KeyCode.KeypadEnter))
        {
            ExecuteCommand(_commandInput);
            _commandInput = string.Empty;
            currentEvent.Use();
        }

        GUILayout.BeginArea(new Rect(12f, 12f, 440f, 195f), GUI.skin.box);

        GUILayout.Label("Cheat Console (` / F1)");

        GUI.SetNextControlName(InputControlName);
        _commandInput = GUILayout.TextField(_commandInput);

        if (_focusInputNextFrame)
        {
            GUI.FocusControl(InputControlName);
            _focusInputNextFrame = false;
        }

        GUILayout.BeginHorizontal();

        if (GUILayout.Button(_playerHealth.IsInvulnerable ? "God: ON" : "God: OFF"))
        {
            ToggleGod();
        }

        if (GUILayout.Button(_playerMovement.IsNoclip ? "Noclip: ON" : "Noclip: OFF"))
        {
            ToggleNoclip();
        }

        if (GUILayout.Button("All Weapons + Skins"))
        {
            GiveAllWeaponsAndSkins();
        }

        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();

        if (GUILayout.Button("Kill Enemies"))
        {
            KillAllEnemies();
        }

        if (GUILayout.Button("Max Ammo"))
        {
            RefillAmmo();
        }

        if (GUILayout.Button("Close"))
        {
            SetConsoleOpen(false);
        }

        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();

        if (GUILayout.Button("Skip Wave"))
        {
            SkipWaveToHub();
        }

        GUILayout.EndHorizontal();

        if (!string.IsNullOrEmpty(_statusMessage))
        {
            GUILayout.Label(_statusMessage);
        }

        GUILayout.EndArea();
    }

    private void ToggleConsole()
    {
        SetConsoleOpen(!_isOpen);
    }

    private void SetConsoleOpen(bool isOpen)
    {
        _isOpen = isOpen;
        _focusInputNextFrame = isOpen;

        _cameraController.SetUiBlocked(isOpen);
        _weaponController.SetUiBlocked(isOpen);
        _meleeAttacker.SetUiBlocked(isOpen);
        _interactor.SetUiBlocked(isOpen);
    }

    private void ExecuteCommand(string rawCommand)
    {
        string command = rawCommand.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(command))
        {
            return;
        }

        switch (command)
        {
            case "god":
                ToggleGod();
                break;
            case "noclip":
                ToggleNoclip();
                break;
            case "weapons":
            case "giveall":
                GiveAllWeaponsAndSkins();
                break;
            case "killall":
            case "kill":
                KillAllEnemies();
                break;
            case "ammo":
            case "maxammo":
                RefillAmmo();
                break;
            case "skip":
            case "skipwave":
            case "hub":
                SkipWaveToHub();
                break;
            default:
                _statusMessage = $"Unknown: {command} (god, noclip, weapons, killall, ammo, skip)";
                break;
        }
    }

    private void ToggleGod()
    {
        bool nextState = !_playerHealth.IsInvulnerable;
        _playerHealth.SetInvulnerable(nextState);
        _statusMessage = nextState ? "God: ON" : "God: OFF";
    }

    private void ToggleNoclip()
    {
        bool nextState = !_playerMovement.IsNoclip;
        _playerMovement.SetNoclip(nextState);
        _statusMessage = nextState ? "Noclip: ON" : "Noclip: OFF";
    }

    private void GiveAllWeaponsAndSkins()
    {
        int addedCount = 0;

        for (int i = 0; i < _allWeapons.Length; i++)
        {
            WeaponConfig weapon = _allWeapons[i];
            if (weapon == null)
            {
                continue;
            }

            if (TryGiveWeaponVariant(weapon, null))
            {
                addedCount++;
            }

            Material[] skins = weapon.SkinMaterials;
            if (skins == null)
            {
                continue;
            }

            for (int j = 0; j < skins.Length; j++)
            {
                Material skin = skins[j];
                if (skin != null && TryGiveWeaponVariant(weapon, skin))
                {
                    addedCount++;
                }
            }
        }

        _statusMessage = $"Added weapons/skins: {addedCount}";
    }

    private bool TryGiveWeaponVariant(WeaponConfig weapon, Material skin)
    {
        if (HasWeaponVariant(weapon, skin))
        {
            return false;
        }

        if (!_weaponController.HasBonusWeapon)
        {
            _weaponController.EquipBonusWeapon(weapon, weapon.MaxAmmo, skin);
            return true;
        }

        _lockerStorage.StoreWeapon(weapon, weapon.MaxAmmo, skin);
        return true;
    }

    private bool HasWeaponVariant(WeaponConfig weapon, Material skin)
    {
        if (skin == null && _weaponController.CurrentWeapon == weapon && _weaponController.ActiveSlotIndex == 0)
        {
            return true;
        }

        if (_weaponController.BonusWeapon == weapon && _weaponController.BonusSkinMaterial == skin)
        {
            return true;
        }

        int storedCount = _lockerStorage.StoredCount;
        for (int i = 0; i < storedCount; i++)
        {
            WeaponSlotEntry entry = _lockerStorage.GetEntry(i);
            if (entry.Config == weapon && entry.SkinMaterial == skin)
            {
                return true;
            }
        }

        return false;
    }

    private void KillAllEnemies()
    {
        EnemyBase[] enemies = FindObjectsByType<EnemyBase>();
        int killedCount = 0;

        for (int i = 0; i < enemies.Length; i++)
        {
            EnemyBase enemy = enemies[i];
            if (enemy != null && enemy.gameObject.activeInHierarchy)
            {
                enemy.ForceKill();
                killedCount++;
            }
        }

        _statusMessage = $"Killed enemies: {killedCount}";
    }

    private void RefillAmmo()
    {
        _weaponController.RefillAllAmmo();
        _statusMessage = "Ammo refilled";
    }

    private void SkipWaveToHub()
    {
        if (_waveController.CurrentPhase == WavePhase.Intermission)
        {
            _statusMessage = "Already in hub phase";
            return;
        }

        int skippedWave = _waveController.CurrentWave;
        _waveController.SkipWaveToIntermission();
        _statusMessage = $"Skipped wave {skippedWave} -> Hub";
    }
}
