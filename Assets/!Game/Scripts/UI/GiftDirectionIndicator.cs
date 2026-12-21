using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class GiftDirectionIndicator : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform _playerTransform;
    [SerializeField] private Transform _referenceTransform;
    [SerializeField] private RectTransform _arrowRect;
    [SerializeField] private Image _arrowImage;

    private void LateUpdate()
    {
        if (!TryGetNearestGiftPosition(out Vector3 nearestGiftPos))
        {
            if (_arrowImage.enabled)
            {
                _arrowImage.enabled = false;
            }

            return;
        }

        if (!_arrowImage.enabled)
        {
            _arrowImage.enabled = true;
        }

        Vector3 flatToGift = nearestGiftPos - _playerTransform.position;
        flatToGift.y = 0f;

        if (flatToGift.sqrMagnitude < 0.001f)
        {
            return;
        }

        Vector3 flatForward = _referenceTransform.forward;
        flatForward.y = 0f;

        if (flatForward.sqrMagnitude < 0.001f)
        {
            flatForward = Vector3.forward;
        }

        float signedAngle = Vector3.SignedAngle(flatToGift.normalized, flatForward.normalized, Vector3.up);
        _arrowRect.localEulerAngles = new Vector3(0f, 0f, signedAngle);
    }

    private bool TryGetNearestGiftPosition(out Vector3 nearestPosition)
    {
        IReadOnlyList<GiftPickup> gifts = GiftPickup.Active;
        int count = gifts.Count;

        if (count == 0)
        {
            nearestPosition = Vector3.zero;
            return false;
        }

        Vector3 origin = _playerTransform.position;
        float bestDistSqr = float.MaxValue;
        nearestPosition = Vector3.zero;
        bool found = false;

        for (int i = 0; i < count; i++)
        {
            GiftPickup gift = gifts[i];
            Vector3 pos = gift.transform.position;
            float distSqr = (pos - origin).sqrMagnitude;

            if (distSqr < bestDistSqr)
            {
                bestDistSqr = distSqr;
                nearestPosition = pos;
                found = true;
            }
        }

        return found;
    }
}
