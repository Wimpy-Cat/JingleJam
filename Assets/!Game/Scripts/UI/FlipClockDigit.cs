using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class FlipClockDigit : MonoBehaviour
{
    private const int InfiniteIndex = 10;
    private const int DashIndex = 11;

    private static readonly string[] SymbolTable =
    {
        "0", "1", "2", "3", "4", "5", "6", "7", "8", "9", "∞", "-"
    };

    [Header("Text Layers")]
    [SerializeField] private TextMeshProUGUI _topStaticText;
    [SerializeField] private TextMeshProUGUI _bottomStaticText;
    [SerializeField] private TextMeshProUGUI _flapText;

    [Header("Flip Flap Rects")]
    [SerializeField] private RectTransform _flapRect;
    [SerializeField] private Image _flapShadowImage;

    [Header("Animation")]
    [SerializeField] private float _flipDuration = 0.16f;

    [Header("Alert Tint")]
    [SerializeField] private UnityEngine.UI.Image[] _plateImages;
    [SerializeField] private Color _alertPlateColor = new Color(0.58f, 0.11f, 0.11f, 1f);

    private Color[] _defaultPlateColors;
    private int _currentSymbolIndex = -1;
    private int _targetSymbolIndex = -1;
    private float _flipElapsed;
    private bool _isFlipping;
    private bool _enteredSecondHalf;

    private void Awake()
    {
        _defaultPlateColors = new Color[_plateImages.Length];
        for (int i = 0; i < _plateImages.Length; i++)
        {
            _defaultPlateColors[i] = _plateImages[i].color;
        }
    }

    private void Update()
    {
        if (!_isFlipping)
        {
            return;
        }

        _flipElapsed += Time.deltaTime;
        float normalized = Mathf.Clamp01(_flipElapsed / _flipDuration);

        if (normalized < 0.5f)
        {
            float t = normalized * 2f;
            float scaleY = Mathf.Cos(t * Mathf.PI * 0.5f);
            _flapRect.localScale = new Vector3(1f, scaleY, 1f);
            SetFlapShadowAlpha(t * 0.45f);
        }
        else
        {
            if (!_enteredSecondHalf)
            {
                _enteredSecondHalf = true;
                SwitchFlapToBottomHalf();
                _flapText.SetText(SymbolTable[_targetSymbolIndex]);
            }

            float t = (normalized - 0.5f) * 2f;
            float scaleY = Mathf.Sin(t * Mathf.PI * 0.5f);
            _flapRect.localScale = new Vector3(1f, scaleY, 1f);
            SetFlapShadowAlpha((1f - t) * 0.35f);
        }

        if (normalized >= 1f)
        {
            FinishFlip();
        }
    }

    public void SetDigitImmediate(int digit)
    {
        int index = Mathf.Clamp(digit, 0, 9);
        ApplySymbolImmediate(index);
    }

    public void SetSpecialImmediate(bool isInfinite)
    {
        ApplySymbolImmediate(isInfinite ? InfiniteIndex : DashIndex);
    }

    public void FlipToDigit(int digit)
    {
        int index = Mathf.Clamp(digit, 0, 9);
        StartFlipTo(index);
    }

    public void FlipToSpecial(bool isInfinite)
    {
        StartFlipTo(isInfinite ? InfiniteIndex : DashIndex);
    }

    public void SetAlertState(bool isAlert)
    {
        for (int i = 0; i < _plateImages.Length; i++)
        {
            _plateImages[i].color = isAlert ? _alertPlateColor : _defaultPlateColors[i];
        }
    }

    private void ApplySymbolImmediate(int index)
    {
        _currentSymbolIndex = index;
        _targetSymbolIndex = index;
        _isFlipping = false;

        string sym = SymbolTable[index];
        _topStaticText.SetText(sym);
        _bottomStaticText.SetText(sym);
        _flapRect.gameObject.SetActive(false);
    }

    private void StartFlipTo(int index)
    {
        if (_currentSymbolIndex < 0)
        {
            ApplySymbolImmediate(index);
            return;
        }

        if (index == _targetSymbolIndex && _isFlipping)
        {
            return;
        }

        if (index == _currentSymbolIndex && !_isFlipping)
        {
            return;
        }

        if (_isFlipping)
        {
            _currentSymbolIndex = _targetSymbolIndex;
            _bottomStaticText.SetText(SymbolTable[_currentSymbolIndex]);
        }

        _targetSymbolIndex = index;
        _flipElapsed = 0f;
        _isFlipping = true;
        _enteredSecondHalf = false;

        _topStaticText.SetText(SymbolTable[_targetSymbolIndex]);
        _bottomStaticText.SetText(SymbolTable[_currentSymbolIndex]);
        _flapText.SetText(SymbolTable[_currentSymbolIndex]);

        SwitchFlapToTopHalf();
        _flapRect.localScale = Vector3.one;
        SetFlapShadowAlpha(0f);
        _flapRect.gameObject.SetActive(true);
    }

    private void SwitchFlapToTopHalf()
    {
        _flapRect.anchorMin = new Vector2(0f, 0.5f);
        _flapRect.anchorMax = new Vector2(1f, 1f);
        _flapRect.pivot = new Vector2(0.5f, 0f);
        _flapRect.offsetMin = Vector2.zero;
        _flapRect.offsetMax = Vector2.zero;

        RectTransform textRect = _flapText.rectTransform;
        textRect.anchorMin = new Vector2(0f, -1f);
        textRect.anchorMax = new Vector2(1f, 1f);
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;
    }

    private void SwitchFlapToBottomHalf()
    {
        _flapRect.anchorMin = new Vector2(0f, 0f);
        _flapRect.anchorMax = new Vector2(1f, 0.5f);
        _flapRect.pivot = new Vector2(0.5f, 1f);
        _flapRect.offsetMin = Vector2.zero;
        _flapRect.offsetMax = Vector2.zero;

        RectTransform textRect = _flapText.rectTransform;
        textRect.anchorMin = new Vector2(0f, 0f);
        textRect.anchorMax = new Vector2(1f, 2f);
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;
    }

    private void FinishFlip()
    {
        _currentSymbolIndex = _targetSymbolIndex;
        _isFlipping = false;
        _bottomStaticText.SetText(SymbolTable[_currentSymbolIndex]);
        _flapRect.gameObject.SetActive(false);
    }

    private void SetFlapShadowAlpha(float alpha)
    {
        if (_flapShadowImage == null)
        {
            return;
        }

        Color c = _flapShadowImage.color;
        c.a = alpha;
        _flapShadowImage.color = c;
    }
}
