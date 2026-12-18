using UnityEngine;
using UnityEngine.UI;

public class CreditsScroller : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private RectTransform _viewportRect;
    [SerializeField] private RectTransform _contentRect;

    [Header("Scroll Settings")]
    [SerializeField] private float _scrollSpeed = 55f;
    [SerializeField] private float _extraPadding = 40f;
    [SerializeField] private bool _loop = true;

    private float _startY;
    private float _endY;
    private bool _isScrolling;

    private void Update()
    {
        if (!_isScrolling)
        {
            return;
        }

        Vector2 pos = _contentRect.anchoredPosition;
        pos.y -= _scrollSpeed * Time.unscaledDeltaTime;

        if (pos.y <= _endY)
        {
            if (_loop)
            {
                pos.y = _startY;
            }
            else
            {
                pos.y = _endY;
                _isScrolling = false;
            }
        }

        _contentRect.anchoredPosition = pos;
    }

    public void StartScrolling()
    {
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(_contentRect);

        float contentHeight = _contentRect.rect.height;
        float viewportHeight = _viewportRect.rect.height;

        _startY = contentHeight + _extraPadding;
        _endY = -viewportHeight - _extraPadding;

        Vector2 pos = _contentRect.anchoredPosition;
        pos.y = _startY;
        _contentRect.anchoredPosition = pos;
        _isScrolling = true;
    }

    public void StopScrolling()
    {
        _isScrolling = false;
    }
}
