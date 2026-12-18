using System;
using System.Text;
using TMPro;
using UnityEngine;

public class WeaponLockerSlotButton : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private UnityEngine.UI.Button _button;
    [SerializeField] private TMP_Text _labelText;

    private readonly StringBuilder _sb = new StringBuilder(32);

    private Action<int> _onClicked;
    private int _slotIndex;

    private void OnEnable()
    {
        _button.onClick.AddListener(HandleButtonClicked);
    }

    private void OnDisable()
    {
        _button.onClick.RemoveListener(HandleButtonClicked);
    }

    public void Bind(int slotIndex, WeaponSlotEntry entry, Action<int> onClicked)
    {
        _slotIndex = slotIndex;
        _onClicked = onClicked;

        _sb.Clear();
        _sb.Append(entry.Config.WeaponName);
        _sb.Append("  [");

        if (entry.Config.InfiniteAmmo || entry.Ammo < 0)
        {
            _sb.Append("INF");
        }
        else
        {
            _sb.Append(entry.Ammo);
        }

        _sb.Append(']');
        _labelText.SetText(_sb);
    }

    private void HandleButtonClicked()
    {
        _onClicked?.Invoke(_slotIndex);
    }
}
