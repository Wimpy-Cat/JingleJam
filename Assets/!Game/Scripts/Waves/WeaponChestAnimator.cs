using System.Threading;
using UnityEngine;

public class WeaponChestAnimator : MonoBehaviour
{
    [Header("Chest Hierarchy")]
    [SerializeField] private Transform _chestRootTransform;
    [SerializeField] private Transform _lidTransform;
    [SerializeField] private Transform _weaponSlotTransform;

    [Header("Timings")]
    [SerializeField] private float _dropHeight = 3.5f;
    [SerializeField] private float _dropDuration = 0.42f;
    [SerializeField] private float _openDelay = 0.2f;
    [SerializeField] private float _lidOpenDuration = 0.35f;
    [SerializeField] private float _lidOpenAngle = -110f;
    [SerializeField] private float _weaponRiseDuration = 0.55f;
    [SerializeField] private float _weaponHoverHeight = 1.05f;
    [SerializeField] private float _weaponSpinSpeed = 110f;

    [Header("Orientation")]
    [SerializeField] private float _chestYawOffset = 180f;
    [SerializeField] private float _weaponInitialYaw = 90f;

    [Header("Collision")]
    [SerializeField] private Collider[] _solidColliders;
    [SerializeField] private LayerMask _playerLayerMask;
    [SerializeField] private Vector3 _playerClearanceHalfExtents = new Vector3(1.95f, 1.0f, 1.0f);
    [SerializeField] private Vector3 _playerClearanceOffset = new Vector3(0f, 0.8f, 0f);

    private readonly Collider[] _playerOverlapBuffer = new Collider[2];
    private Quaternion _lidClosedRotation;
    private Vector3 _weaponSlotBaseLocalPos;
    private bool _isSpinning;
    private bool _pendingSolidEnable;

    private void Awake()
    {
        _lidClosedRotation = _lidTransform.localRotation;
        _weaponSlotBaseLocalPos = _weaponSlotTransform.localPosition;
    }

    private void Update()
    {
        if (_pendingSolidEnable && !IsPlayerInsideChest())
        {
            SetSolidCollidersEnabled(true);
            _pendingSolidEnable = false;
        }

        if (!_isSpinning)
        {
            return;
        }

        _weaponSlotTransform.Rotate(Vector3.up, _weaponSpinSpeed * Time.deltaTime, Space.Self);
    }

    public void PrepareForDrop(Vector3 landingPosition, Quaternion facingRotation)
    {
        _isSpinning = false;
        _pendingSolidEnable = false;
        SetSolidCollidersEnabled(false);
        _lidTransform.localRotation = _lidClosedRotation;
        _weaponSlotTransform.localPosition = _weaponSlotBaseLocalPos;
        _weaponSlotTransform.localRotation = Quaternion.Euler(0f, _weaponInitialYaw, 0f);
        Quaternion chestRotation = facingRotation * Quaternion.Euler(0f, _chestYawOffset, 0f);
        _chestRootTransform.SetPositionAndRotation(landingPosition + Vector3.up * _dropHeight, chestRotation);
    }

    public void StopSpinning()
    {
        _isSpinning = false;
    }

    public async Awaitable PlayDropAsync(Vector3 landingPosition, CancellationToken ct)
    {
        Vector3 startPos = landingPosition + Vector3.up * _dropHeight;
        float elapsed = 0f;

        while (elapsed < _dropDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / _dropDuration);
            float eased = t * t;
            _chestRootTransform.position = Vector3.Lerp(startPos, landingPosition, eased);
            await Awaitable.NextFrameAsync(ct);
        }

        _chestRootTransform.position = landingPosition;
        _pendingSolidEnable = true;

        if (_openDelay > 0f)
        {
            await Awaitable.WaitForSecondsAsync(_openDelay, ct);
        }
    }

    public async Awaitable PlayLidOpenAsync(CancellationToken ct)
    {
        Quaternion lidOpenRot = _lidClosedRotation * Quaternion.Euler(_lidOpenAngle, 0f, 0f);
        float elapsed = 0f;

        while (elapsed < _lidOpenDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / _lidOpenDuration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            _lidTransform.localRotation = Quaternion.Slerp(_lidClosedRotation, lidOpenRot, eased);
            await Awaitable.NextFrameAsync(ct);
        }

        _lidTransform.localRotation = lidOpenRot;
    }

    public async Awaitable PlayWeaponRiseAsync(CancellationToken ct)
    {
        Vector3 riseTarget = _weaponSlotBaseLocalPos + Vector3.up * _weaponHoverHeight;
        float elapsed = 0f;

        while (elapsed < _weaponRiseDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / _weaponRiseDuration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            _weaponSlotTransform.localPosition = Vector3.Lerp(_weaponSlotBaseLocalPos, riseTarget, eased);
            _weaponSlotTransform.Rotate(Vector3.up, _weaponSpinSpeed * Time.deltaTime, Space.Self);
            await Awaitable.NextFrameAsync(ct);
        }

        _weaponSlotTransform.localPosition = riseTarget;
        _isSpinning = true;
    }

    private void SetSolidCollidersEnabled(bool isEnabled)
    {
        for (int i = 0; i < _solidColliders.Length; i++)
        {
            _solidColliders[i].enabled = isEnabled;
        }
    }

    private bool IsPlayerInsideChest()
    {
        Vector3 worldCenter = _chestRootTransform.TransformPoint(_playerClearanceOffset);
        int hitCount = Physics.OverlapBoxNonAlloc(
            worldCenter,
            _playerClearanceHalfExtents,
            _playerOverlapBuffer,
            _chestRootTransform.rotation,
            _playerLayerMask,
            QueryTriggerInteraction.Ignore);

        return hitCount > 0;
    }
}
