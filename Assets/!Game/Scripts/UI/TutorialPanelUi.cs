using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class TutorialPanelUi : MonoBehaviour
{
    private const string TutorialShownKey = "tutorial_shown";

    [Header("Config")]
    [SerializeField] private TutorialConfig _config;
    [SerializeField] private bool _openOnceOnStart = true;

    [Header("Player Controls")]
    [SerializeField] private PlayerCameraController _cameraController;
    [SerializeField] private PlayerWeaponController _weaponController;
    [SerializeField] private PlayerMeleeAttacker _meleeAttacker;
    [SerializeField] private PlayerInteractor _interactor;

    [Header("UI References")]
    [SerializeField] private GameObject _panelRoot;
    [SerializeField] private TMP_Text _titleText;
    [SerializeField] private TMP_Text _descriptionText;
    [SerializeField] private TMP_Text _pageCounterText;
    [SerializeField] private Image _slideImage;
    [SerializeField] private Button _prevButton;
    [SerializeField] private Button _nextButton;
    [SerializeField] private Button _closeButton;

    public event Action<bool> TutorialOpenChanged;

    private static bool s_shownThisSession;

    private readonly StringBuilder _sb = new StringBuilder(16);

    private int _currentIndex;
    private bool _isOpen;

    public bool IsOpen => _isOpen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        s_shownThisSession = false;
    }

    private void Awake()
    {
        _panelRoot.SetActive(false);
        _isOpen = false;
    }

    private void OnEnable()
    {
        _prevButton.onClick.AddListener(ShowPrevious);
        _nextButton.onClick.AddListener(ShowNext);
        _closeButton.onClick.AddListener(Close);
    }

    private void Start()
    {
        if (_openOnceOnStart && !s_shownThisSession && PlayerPrefs.GetInt(TutorialShownKey, 0) == 0 && _config.Slides.Length > 0)
        {
            s_shownThisSession = true;
            Open(0);
        }
    }

    private void Update()
    {
        if (!_isOpen || Keyboard.current == null)
        {
            return;
        }

        if (Keyboard.current.leftArrowKey.wasPressedThisFrame || Keyboard.current.aKey.wasPressedThisFrame)
        {
            ShowPrevious();
        }
        else if (Keyboard.current.rightArrowKey.wasPressedThisFrame || Keyboard.current.dKey.wasPressedThisFrame)
        {
            ShowNext();
        }
        else if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Close();
        }
    }

    private void OnDisable()
    {
        _prevButton.onClick.RemoveListener(ShowPrevious);
        _nextButton.onClick.RemoveListener(ShowNext);
        _closeButton.onClick.RemoveListener(Close);

        if (_isOpen)
        {
            _isOpen = false;
            Time.timeScale = 1f;
        }
    }

    public void Open(int startIndex)
    {
        if (_config.Slides.Length == 0)
        {
            return;
        }

        _currentIndex = Mathf.Clamp(startIndex, 0, _config.Slides.Length - 1);
        _isOpen = true;
        _panelRoot.SetActive(true);
        Time.timeScale = 0f;

        SetPlayerUiBlocked(true);
        RefreshSlide();
        TutorialOpenChanged?.Invoke(true);
    }

    public void Close()
    {
        if (!_isOpen)
        {
            return;
        }

        PlayerPrefs.SetInt(TutorialShownKey, 1);
        PlayerPrefs.Save();

        _isOpen = false;
        _panelRoot.SetActive(false);
        Time.timeScale = 1f;
        SetPlayerUiBlocked(false);
        TutorialOpenChanged?.Invoke(false);
    }

    private void ShowPrevious()
    {
        int count = _config.Slides.Length;
        if (count == 0)
        {
            return;
        }

        _currentIndex = (_currentIndex - 1 + count) % count;
        RefreshSlide();
    }

    private void ShowNext()
    {
        int count = _config.Slides.Length;
        if (count == 0)
        {
            return;
        }

        _currentIndex = (_currentIndex + 1) % count;
        RefreshSlide();
    }

    private void RefreshSlide()
    {
        TutorialSlide slide = _config.Slides[_currentIndex];
        _titleText.text = slide.Title;
        _descriptionText.text = slide.Description;

        _slideImage.sprite = slide.Image;
        _slideImage.enabled = slide.Image != null;

        _sb.Clear();
        _sb.Append(_currentIndex + 1);
        _sb.Append(" / ");
        _sb.Append(_config.Slides.Length);
        _pageCounterText.SetText(_sb);

        bool canCycle = _config.Slides.Length > 1;
        _prevButton.interactable = canCycle;
        _nextButton.interactable = canCycle;
    }

    private void SetPlayerUiBlocked(bool isBlocked)
    {
        _cameraController.SetUiBlocked(isBlocked);
        _weaponController.SetUiBlocked(isBlocked);
        _meleeAttacker.SetUiBlocked(isBlocked);
        _interactor.SetUiBlocked(isBlocked);
    }
}
