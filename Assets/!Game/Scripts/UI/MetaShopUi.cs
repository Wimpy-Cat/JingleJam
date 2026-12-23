using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[Serializable]
public struct MetaUpgradeRowUi
{
    [SerializeField] private MetaUpgradeType _type;
    [SerializeField] private string _title;
    [SerializeField] private TMP_Text _titleText;
    [SerializeField] private TMP_Text _levelText;
    [SerializeField] private TMP_Text _bonusText;
    [SerializeField] private Button _buyButton;
    [SerializeField] private TMP_Text _buyButtonText;

    public MetaUpgradeType Type => _type;
    public string Title => _title;
    public TMP_Text TitleText => _titleText;
    public TMP_Text LevelText => _levelText;
    public TMP_Text BonusText => _bonusText;
    public Button BuyButton => _buyButton;
    public TMP_Text BuyButtonText => _buyButtonText;
}

public class MetaShopUi : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private TMP_Text _coinsText;
    [SerializeField] private MetaUpgradeRowUi[] _rows;

    private readonly StringBuilder _sb = new StringBuilder(32);

    private void OnEnable()
    {
        MetaProgression.Changed += Refresh;

        if (_rows != null)
        {
            for (int i = 0; i < _rows.Length; i++)
            {
                MetaUpgradeType type = _rows[i].Type;
                _rows[i].BuyButton.onClick.AddListener(() => HandleBuyClicked(type));
            }
        }

        Refresh();
    }

    private void OnDisable()
    {
        MetaProgression.Changed -= Refresh;

        if (_rows != null)
        {
            for (int i = 0; i < _rows.Length; i++)
            {
                _rows[i].BuyButton.onClick.RemoveAllListeners();
            }
        }
    }

    public void Refresh()
    {
        _sb.Clear();
        _sb.Append("Монеты: ");
        _sb.Append(MetaProgression.Coins);
        _coinsText.SetText(_sb);

        if (_rows == null)
        {
            return;
        }

        for (int i = 0; i < _rows.Length; i++)
        {
            RefreshRow(_rows[i]);
        }
    }

    private void RefreshRow(MetaUpgradeRowUi row)
    {
        int level = MetaProgression.GetLevel(row.Type);
        bool isMax = level >= MetaProgression.MaxUpgradeLevel;
        int bonusPercent = Mathf.RoundToInt(MetaProgression.GetBonusPercent(row.Type));
        int perLevel = MetaProgression.GetPercentPerLevel(row.Type);

        if (row.TitleText != null)
        {
            _sb.Clear();
            _sb.Append(row.Title);
            _sb.Append(" (+");
            _sb.Append(perLevel);
            _sb.Append("%)");
            row.TitleText.SetText(_sb);
        }

        if (row.LevelText != null)
        {
            _sb.Clear();
            _sb.Append("Ур. ");
            _sb.Append(level);
            _sb.Append('/');
            _sb.Append(MetaProgression.MaxUpgradeLevel);
            row.LevelText.SetText(_sb);
        }

        if (row.BonusText != null)
        {
            _sb.Clear();
            _sb.Append('+');
            _sb.Append(bonusPercent);
            _sb.Append('%');
            row.BonusText.SetText(_sb);
        }

        _sb.Clear();
        if (isMax)
        {
            _sb.Append("Макс.");
            row.BuyButton.interactable = false;
        }
        else
        {
            int cost = MetaProgression.GetCost(row.Type);
            _sb.Append(cost);
            _sb.Append(" мон.");
            row.BuyButton.interactable = MetaProgression.CanAfford(row.Type);
        }

        row.BuyButtonText.SetText(_sb);
    }

    private void HandleBuyClicked(MetaUpgradeType type)
    {
        MetaProgression.TryBuyUpgrade(type);
    }
}
