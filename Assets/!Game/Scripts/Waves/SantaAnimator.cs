using UnityEngine;

public class SantaAnimator : MonoBehaviour
{
    private static readonly int IsDeliveringHash = Animator.StringToHash("IsDelivering");

    [Header("References")]
    [SerializeField] private Animator _animator;
    [SerializeField] private GiftTurnInStation _giftTurnInStation;
    [SerializeField] private WeaponChestController _chestController;
    [SerializeField] private WaveController _waveController;

    private void OnEnable()
    {
        _giftTurnInStation.GiftTurnedIn += HandleGiftTurnedIn;
        _chestController.RewardCollected += HandleRewardCollected;
        _waveController.WaveStarted += HandleWaveStarted;
    }

    private void OnDisable()
    {
        _giftTurnInStation.GiftTurnedIn -= HandleGiftTurnedIn;
        _chestController.RewardCollected -= HandleRewardCollected;
        _waveController.WaveStarted -= HandleWaveStarted;
    }

    private void HandleGiftTurnedIn(WeaponConfig rewardWeapon, Material rolledSkin)
    {
        _animator.SetBool(IsDeliveringHash, true);
    }

    private void HandleRewardCollected(WeaponConfig weapon, Material skin, bool storedInLocker)
    {
        _animator.SetBool(IsDeliveringHash, false);
    }

    private void HandleWaveStarted(int waveNumber)
    {
        _animator.SetBool(IsDeliveringHash, false);
    }
}
