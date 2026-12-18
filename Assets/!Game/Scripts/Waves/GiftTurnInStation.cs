using System;
using UnityEngine;

public class GiftTurnInStation : MonoBehaviour, IInteractable
{
    [Header("References")]
    [SerializeField] private WaveController _waveController;
    [SerializeField] private WaveSystemConfig _waveConfig;
    [SerializeField] private PlayerGiftWallet _giftWallet;
    [SerializeField] private PlayerWeaponController _weaponController;
    [SerializeField] private WeaponLockerStorage _lockerStorage;

    [Header("Marker Visual")]
    [SerializeField] private Renderer _markerRenderer;
    [SerializeField] private Color _readyColor = new Color(0.15f, 0.9f, 0.25f, 0.85f);
    [SerializeField] private Color _idleColor = new Color(0.2f, 0.45f, 0.25f, 0.45f);

    public event Action<WeaponConfig, bool> GiftTurnedIn;

    private MaterialPropertyBlock _propertyBlock;
    private int _baseColorId;
    private bool _lastReadyVisual;

    private void Awake()
    {
        _propertyBlock = new MaterialPropertyBlock();
        _baseColorId = Shader.PropertyToID("_BaseColor");
        ApplyVisualState(false);
    }

    private void OnEnable()
    {
        _waveController.WaveStarted += HandleStateRelevantChanged;
        _waveController.IntermissionStarted += HandleIntermissionStarted;
        _giftWallet.GiftCountChanged += HandleStateRelevantChanged;
        RefreshVisualState();
    }

    private void OnDisable()
    {
        _waveController.WaveStarted -= HandleStateRelevantChanged;
        _waveController.IntermissionStarted -= HandleIntermissionStarted;
        _giftWallet.GiftCountChanged -= HandleStateRelevantChanged;
    }

    public bool CanInteract(GameObject interactor)
    {
        return _waveController.CurrentPhase == WavePhase.Intermission && _giftWallet.GiftCount > 0;
    }

    public string GetPromptText()
    {
        return "[E] Сдать подарок";
    }

    public void Interact(GameObject interactor)
    {
        if (!CanInteract(interactor))
        {
            return;
        }

        WeaponConfig[] rewardPool = _waveConfig.GetRewardWeapons(_waveController.CurrentWave);
        if (rewardPool.Length == 0)
        {
            return;
        }

        if (!_giftWallet.TrySpendGifts(1))
        {
            return;
        }

        int randomIndex = UnityEngine.Random.Range(0, rewardPool.Length);
        WeaponConfig rewardWeapon = rewardPool[randomIndex];
        bool storedInLocker = _weaponController.HasBonusWeapon;

        if (storedInLocker)
        {
            _lockerStorage.StoreWeapon(rewardWeapon, rewardWeapon.MaxAmmo);
        }
        else
        {
            _weaponController.EquipBonusWeapon(rewardWeapon, rewardWeapon.MaxAmmo);
        }

        GiftTurnedIn?.Invoke(rewardWeapon, storedInLocker);
    }

    private void HandleStateRelevantChanged(int value)
    {
        RefreshVisualState();
    }

    private void HandleIntermissionStarted(float duration)
    {
        RefreshVisualState();
    }

    private void RefreshVisualState()
    {
        bool isReady = _waveController.CurrentPhase == WavePhase.Intermission && _giftWallet.GiftCount > 0;
        if (isReady == _lastReadyVisual)
        {
            return;
        }

        ApplyVisualState(isReady);
    }

    private void ApplyVisualState(bool isReady)
    {
        _lastReadyVisual = isReady;
        _markerRenderer.GetPropertyBlock(_propertyBlock);
        _propertyBlock.SetColor(_baseColorId, isReady ? _readyColor : _idleColor);
        _markerRenderer.SetPropertyBlock(_propertyBlock);
    }
}
