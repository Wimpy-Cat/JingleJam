using System;
using UnityEngine;

public class PlayerGiftWallet : MonoBehaviour
{
    public event Action<int> GiftCountChanged;

    private int _giftCount;
    private int _totalCollected;

    public int GiftCount => _giftCount;
    public int TotalCollected => _totalCollected;

    public void AddGift(int amount = 1)
    {
        if (amount <= 0)
        {
            return;
        }

        _giftCount += amount;
        _totalCollected += amount;
        GiftCountChanged?.Invoke(_giftCount);
    }

    public bool TrySpendGifts(int amount)
    {
        if (amount <= 0 || _giftCount < amount)
        {
            return false;
        }

        _giftCount -= amount;
        GiftCountChanged?.Invoke(_giftCount);
        return true;
    }
}
