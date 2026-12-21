using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class WeaponLockerSlotButton : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Button _button;
    [SerializeField] private Image _iconImage;
    [SerializeField] private TMP_Text _nameText;
    [SerializeField] private TMP_Text _ammoText;
    [SerializeField] private TMP_Text _skinText;

    private readonly StringBuilder _sb = new StringBuilder(16);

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

        Sprite icon = entry.Config.GetIconForSkin(entry.SkinMaterial);
        _iconImage.sprite = icon;
        _iconImage.enabled = icon != null;

        _nameText.text = entry.Config.WeaponName;

        _sb.Clear();
        if (entry.Config.InfiniteAmmo || entry.Ammo < 0)
        {
            _sb.Append("INF");
        }
        else
        {
            _sb.Append(entry.Ammo);
        }

        _ammoText.SetText(_sb);

        bool hasSkin = entry.SkinMaterial != null;
        _skinText.gameObject.SetActive(hasSkin);
        if (hasSkin)
        {
            _skinText.text = entry.SkinMaterial.name;
        }
    }

    private void HandleButtonClicked()
    {
        _onClicked?.Invoke(_slotIndex);
    }
}
