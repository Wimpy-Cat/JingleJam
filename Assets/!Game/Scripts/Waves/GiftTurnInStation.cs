using System;
using UnityEngine;

public class GiftTurnInStation : MonoBehaviour, IInteractable
{
    [Header("References")]
    [SerializeField] private WaveController _waveController;
    [SerializeField] private WaveSystemConfig _waveConfig;
    [SerializeField] private PlayerGiftWallet _giftWallet;
    [SerializeField] private WeaponChestController _chestController;
    [SerializeField] private TreeGiftDisplay _treeGiftDisplay;

    [Header("Drop Settings")]
    [SerializeField] private Transform _playerTransform;
    [SerializeField] private Transform _chestDropPoint;
    [SerializeField] private Transform _chestDropPointBack;
    [SerializeField] private float _dropDistanceInFront = 2.6f;
    [SerializeField] private float _groundY;
    [SerializeField] private float _groundClearanceOffset = 0.01f;
    [SerializeField] private float _groundCheckHeight = 2.5f;
    [SerializeField] private float _groundCheckDistance = 8f;
    [SerializeField] private float _chestClearanceRadius = 0.75f;
    [SerializeField] private float _markerAvoidRadius = 2.2f;
    [SerializeField] private float _treeAvoidRadius = 2.8f;
    [SerializeField] private LayerMask _obstacleMask = ~0;
    [Range(0f, 1f)]
    [SerializeField] private float _skinDropChance = 0.45f;

    [Header("Marker Visual")]
    [SerializeField] private Renderer _markerRenderer;
    [SerializeField] private Color _readyColor = new Color(0.15f, 0.9f, 0.25f, 0.85f);
    [SerializeField] private Color _idleColor = new Color(0.2f, 0.45f, 0.25f, 0.45f);

    public event Action<WeaponConfig, Material> GiftTurnedIn;

    private static readonly float[] SearchAngles = { 0f, 45f, -45f, 90f, -90f, 135f, -135f, 180f };
    private static readonly float[] DistanceMultipliers = { 1f, 1.35f, 1.75f };

    private readonly Collider[] _overlapBuffer = new Collider[4];
    private readonly RaycastHit[] _groundHitBuffer = new RaycastHit[4];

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
        _chestController.RewardCollected += HandleRewardCollected;
        RefreshVisualState();
    }

    private void OnDisable()
    {
        _waveController.WaveStarted -= HandleStateRelevantChanged;
        _waveController.IntermissionStarted -= HandleIntermissionStarted;
        _giftWallet.GiftCountChanged -= HandleStateRelevantChanged;
        _chestController.RewardCollected -= HandleRewardCollected;
    }

    public bool CanInteract(GameObject interactor)
    {
        return _waveController.CurrentPhase == WavePhase.Intermission
            && _giftWallet.GiftCount > 0
            && !_chestController.IsBusy;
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

        _treeGiftDisplay.PlaceNextGift();

        int randomIndex = UnityEngine.Random.Range(0, rewardPool.Length);
        WeaponConfig rewardWeapon = rewardPool[randomIndex];
        Material rolledSkin = RollSkin(rewardWeapon);

        Vector3 forward = _playerTransform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.001f)
        {
            forward = Vector3.forward;
        }

        forward.Normalize();
        Transform selectedDropPoint = ResolveDropPoint();
        Vector3 dropPosition = selectedDropPoint != null
            ? new Vector3(selectedDropPoint.position.x, SampleGroundY(selectedDropPoint.position), selectedDropPoint.position.z)
            : FindClearDropPosition(forward);
        Vector3 lookDir = _playerTransform.position - dropPosition;
        lookDir.y = 0f;
        Quaternion facingRotation = lookDir.sqrMagnitude > 0.001f
            ? Quaternion.LookRotation(lookDir.normalized, Vector3.up)
            : Quaternion.LookRotation(-forward, Vector3.up);

        _chestController.StartDropSequence(dropPosition, facingRotation, rewardWeapon, rolledSkin);
        RefreshVisualState();
        GiftTurnedIn?.Invoke(rewardWeapon, rolledSkin);
    }

    private Vector3 FindClearDropPosition(Vector3 playerForward)
    {
        Vector3 playerPos = _playerTransform.position;
        Vector3 fallbackPos = new Vector3(
            playerPos.x + playerForward.x * _dropDistanceInFront,
            _groundY,
            playerPos.z + playerForward.z * _dropDistanceInFront);

        for (int d = 0; d < DistanceMultipliers.Length; d++)
        {
            float distance = _dropDistanceInFront * DistanceMultipliers[d];

            for (int a = 0; a < SearchAngles.Length; a++)
            {
                Vector3 dir = Quaternion.Euler(0f, SearchAngles[a], 0f) * playerForward;
                Vector3 candidate = new Vector3(
                    playerPos.x + dir.x * distance,
                    playerPos.y,
                    playerPos.z + dir.z * distance);

                candidate.y = SampleGroundY(candidate);

                if (IsDropSpotClear(candidate))
                {
                    return candidate;
                }
            }
        }

        fallbackPos = PushAwayFromObstacle(fallbackPos, transform.position, _markerAvoidRadius);
        fallbackPos = PushAwayFromObstacle(fallbackPos, _treeGiftDisplay.transform.position, _treeAvoidRadius);
        fallbackPos.y = SampleGroundY(fallbackPos);
        return fallbackPos;
    }

    private Transform ResolveDropPoint()
    {
        if (_chestDropPoint == null)
        {
            return _chestDropPointBack;
        }

        if (_chestDropPointBack == null)
        {
            return _chestDropPoint;
        }

        float frontSqr = HorizontalSqrDistance(_playerTransform.position, _chestDropPoint.position);
        float backSqr = HorizontalSqrDistance(_playerTransform.position, _chestDropPointBack.position);
        return backSqr < frontSqr ? _chestDropPointBack : _chestDropPoint;
    }

    private float SampleGroundY(Vector3 worldPos)
    {
        Vector3 origin = new Vector3(worldPos.x, worldPos.y + _groundCheckHeight, worldPos.z);
        int hitCount = Physics.RaycastNonAlloc(
            origin,
            Vector3.down,
            _groundHitBuffer,
            _groundCheckDistance,
            _obstacleMask,
            QueryTriggerInteraction.Ignore);

        float bestY = float.MinValue;
        bool found = false;

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit = _groundHitBuffer[i];
            if (hit.collider.transform.root == _playerTransform.root)
            {
                continue;
            }

            if (hit.normal.y < 0.5f)
            {
                continue;
            }

            if (!found || hit.point.y > bestY)
            {
                bestY = hit.point.y;
                found = true;
            }
        }

        return found ? bestY + _groundClearanceOffset : _groundY + _groundClearanceOffset;
    }

    private bool IsDropSpotClear(Vector3 candidate)
    {
        if (HorizontalSqrDistance(candidate, transform.position) < _markerAvoidRadius * _markerAvoidRadius)
        {
            return false;
        }

        if (HorizontalSqrDistance(candidate, _treeGiftDisplay.transform.position) < _treeAvoidRadius * _treeAvoidRadius)
        {
            return false;
        }

        Vector3 checkCenter = candidate + Vector3.up * (_chestClearanceRadius + 0.1f);
        int hitCount = Physics.OverlapSphereNonAlloc(
            checkCenter,
            _chestClearanceRadius,
            _overlapBuffer,
            _obstacleMask,
            QueryTriggerInteraction.Ignore);

        for (int i = 0; i < hitCount; i++)
        {
            if (_overlapBuffer[i].transform.root == _playerTransform.root)
            {
                continue;
            }

            return false;
        }

        return true;
    }

    private Vector3 PushAwayFromObstacle(Vector3 position, Vector3 obstaclePos, float minRadius)
    {
        Vector3 offset = position - obstaclePos;
        offset.y = 0f;
        float sqrDist = offset.sqrMagnitude;
        float minSqr = minRadius * minRadius;

        if (sqrDist >= minSqr)
        {
            return position;
        }

        Vector3 pushDir = sqrDist > 0.0001f ? offset.normalized : Vector3.forward;
        return new Vector3(obstaclePos.x + pushDir.x * minRadius, position.y, obstaclePos.z + pushDir.z * minRadius);
    }

    private float HorizontalSqrDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return dx * dx + dz * dz;
    }

    private Material RollSkin(WeaponConfig weapon)
    {
        Material[] skins = weapon.SkinMaterials;
        if (skins == null || skins.Length == 0)
        {
            return null;
        }

        if (UnityEngine.Random.value > _skinDropChance)
        {
            return null;
        }

        int index = UnityEngine.Random.Range(0, skins.Length);
        return skins[index];
    }

    private void HandleStateRelevantChanged(int value)
    {
        RefreshVisualState();
    }

    private void HandleIntermissionStarted(float duration)
    {
        RefreshVisualState();
    }

    private void HandleRewardCollected(WeaponConfig weapon, Material skin, bool storedInLocker)
    {
        RefreshVisualState();
    }

    private void RefreshVisualState()
    {
        bool isReady = _waveController.CurrentPhase == WavePhase.Intermission
            && _giftWallet.GiftCount > 0
            && !_chestController.IsBusy;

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
