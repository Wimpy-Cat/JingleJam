using System;
using System.Threading;
using UnityEngine;

public class WeaponChestController : MonoBehaviour
{
    [Header("Chest Components")]
    [SerializeField] private GameObject _chestRoot;
    [SerializeField] private GameObject _pickupTriggerObject;
    [SerializeField] private WeaponChestAnimator _chestAnimator;
    [SerializeField] private WeaponDropPreviewSpawner _previewSpawner;

    [Header("Rewards")]
    [SerializeField] private PlayerWeaponController _weaponController;
    [SerializeField] private WeaponLockerStorage _lockerStorage;

    public event Action ChestDropped;
    public event Action ChestOpened;
    public event Action<WeaponConfig, Material, bool> RewardCollected;

    private WeaponConfig _pendingWeapon;
    private Material _pendingSkin;
    private bool _isBusy;
    private bool _isWaitingPickup;

    public bool IsBusy => _isBusy;
    public bool IsWaitingPickup => _isWaitingPickup;
    public WeaponConfig PendingWeapon => _pendingWeapon;
    public Material PendingSkin => _pendingSkin;

    private void Awake()
    {
        ResetChest();
    }

    public void StartDropSequence(Vector3 landingPosition, Quaternion facingRotation, WeaponConfig rewardWeapon, Material skinMaterial)
    {
        if (_isBusy)
        {
            return;
        }

        _isBusy = true;
        _isWaitingPickup = false;
        _pendingWeapon = rewardWeapon;
        _pendingSkin = skinMaterial;

        _previewSpawner.ClearPreview();
        _pickupTriggerObject.SetActive(false);
        _chestAnimator.PrepareForDrop(landingPosition, facingRotation);
        _chestRoot.SetActive(true);

        RunSequenceAsync(landingPosition, destroyCancellationToken);
    }

    public void CollectReward()
    {
        if (!_isWaitingPickup)
        {
            return;
        }

        WeaponConfig weapon = _pendingWeapon;
        Material skin = _pendingSkin;
        bool storedInLocker = _weaponController.HasBonusWeapon;

        int scaledAmmo = MetaProgression.GetScaledMaxAmmo(weapon);

        if (storedInLocker)
        {
            _lockerStorage.StoreWeapon(weapon, scaledAmmo, skin);
        }
        else
        {
            _weaponController.EquipBonusWeapon(weapon, scaledAmmo, skin);
        }

        ResetChest();
        RewardCollected?.Invoke(weapon, skin, storedInLocker);
    }

    private async void RunSequenceAsync(Vector3 landingPosition, CancellationToken ct)
    {
        try
        {
            await _chestAnimator.PlayDropAsync(landingPosition, ct);
            ChestDropped?.Invoke();

            ChestOpened?.Invoke();
            _previewSpawner.SpawnPreview(_pendingWeapon, _pendingSkin);

            await _chestAnimator.PlayLidOpenAsync(ct);
            await _chestAnimator.PlayWeaponRiseAsync(ct);

            _isWaitingPickup = true;
            _pickupTriggerObject.SetActive(true);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void ResetChest()
    {
        _chestAnimator.StopSpinning();
        _previewSpawner.ClearPreview();
        _isBusy = false;
        _isWaitingPickup = false;
        _pendingWeapon = null;
        _pendingSkin = null;
        _pickupTriggerObject.SetActive(false);
        _chestRoot.SetActive(false);
    }
}
