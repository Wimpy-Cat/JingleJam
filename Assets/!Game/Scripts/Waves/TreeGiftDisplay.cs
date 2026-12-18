using UnityEngine;

public class TreeGiftDisplay : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform _treeAnchor;
    [SerializeField] private GameObject _giftVisualPrefab;

    [Header("Layout")]
    [SerializeField] private int _maxVisibleGifts = 8;
    [SerializeField] private float _ringRadius = 1.65f;
    [SerializeField] private float _yOffset = 0.38f;

    private GameObject[] _placedGifts;
    private int _placedCount;

    public int PlacedCount => _placedCount;

    private void Awake()
    {
        _placedGifts = new GameObject[_maxVisibleGifts];
        float angleStep = Mathf.PI * 2f / Mathf.Max(1, _maxVisibleGifts);

        for (int i = 0; i < _maxVisibleGifts; i++)
        {
            float angle = angleStep * i;
            Vector3 offset = new Vector3(Mathf.Cos(angle) * _ringRadius, _yOffset, Mathf.Sin(angle) * _ringRadius);
            Quaternion rotation = Quaternion.Euler(0f, (i * 47f) % 360f, 0f);

            GameObject giftObj = Instantiate(_giftVisualPrefab, _treeAnchor.position + offset, rotation, _treeAnchor);
            Collider[] colliders = giftObj.GetComponentsInChildren<Collider>(true);
            for (int c = 0; c < colliders.Length; c++)
            {
                colliders[c].enabled = false;
            }

            MonoBehaviour[] behaviours = giftObj.GetComponentsInChildren<MonoBehaviour>(true);
            for (int b = 0; b < behaviours.Length; b++)
            {
                behaviours[b].enabled = false;
            }

            giftObj.SetActive(false);
            _placedGifts[i] = giftObj;
        }
    }

    public void PlaceNextGift()
    {
        if (_placedCount >= _placedGifts.Length)
        {
            return;
        }

        _placedGifts[_placedCount].SetActive(true);
        _placedCount++;
    }
}
