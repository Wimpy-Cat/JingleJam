using System.Text;
using TMPro;
using UnityEngine;

public class GiftWalletHudView : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerGiftWallet _giftWallet;
    [SerializeField] private TMP_Text _giftCountText;

    private readonly StringBuilder _sb = new StringBuilder(16);

    private void OnEnable()
    {
        _giftWallet.GiftCountChanged += HandleGiftCountChanged;
    }

    private void Start()
    {
        HandleGiftCountChanged(_giftWallet.GiftCount);
    }

    private void OnDisable()
    {
        _giftWallet.GiftCountChanged -= HandleGiftCountChanged;
    }

    private void HandleGiftCountChanged(int count)
    {
        _sb.Clear();
        _sb.Append("ПОДАРКИ: ");
        _sb.Append(count);
        _giftCountText.SetText(_sb);
    }
}
