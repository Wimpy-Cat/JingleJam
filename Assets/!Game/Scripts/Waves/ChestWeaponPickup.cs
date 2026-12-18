using System.Text;
using UnityEngine;

public class ChestWeaponPickup : MonoBehaviour, IInteractable
{
    [Header("References")]
    [SerializeField] private WeaponChestController _chestController;

    private readonly StringBuilder _sb = new StringBuilder(48);

    private WeaponConfig _cachedWeapon;
    private Material _cachedSkin;
    private string _cachedPrompt = string.Empty;

    public bool CanInteract(GameObject interactor)
    {
        return _chestController.IsWaitingPickup;
    }

    public string GetPromptText()
    {
        WeaponConfig weapon = _chestController.PendingWeapon;
        Material skin = _chestController.PendingSkin;

        if (weapon == null)
        {
            return string.Empty;
        }

        if (weapon != _cachedWeapon || skin != _cachedSkin)
        {
            _cachedWeapon = weapon;
            _cachedSkin = skin;
            BuildPrompt(weapon, skin);
        }

        return _cachedPrompt;
    }

    public void Interact(GameObject interactor)
    {
        _chestController.CollectReward();
    }

    private void BuildPrompt(WeaponConfig weapon, Material skin)
    {
        _sb.Clear();
        _sb.Append("[E] Забрать ");
        _sb.Append(weapon.WeaponName);

        if (skin != null)
        {
            _sb.Append(" (Скин: ");
            _sb.Append(skin.name);
            _sb.Append(')');
        }

        _cachedPrompt = _sb.ToString();
    }
}
