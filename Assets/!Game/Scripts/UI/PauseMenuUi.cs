using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class PauseMenuUi : MonoBehaviour
{
    [Header("Player Controls")]
    [SerializeField] private Health _playerHealth;
    [SerializeField] private PlayerCameraController _cameraController;
    [SerializeField] private PlayerWeaponController _weaponController;
    [SerializeField] private PlayerMeleeAttacker _meleeAttacker;
    [SerializeField] private PlayerInteractor _interactor;
    [SerializeField] private WeaponLockerUi _lockerUi;
    [SerializeField] private TutorialPanelUi _tutorialUi;

    [Header("Audio (Optional Mixer)")]
    [SerializeField] private AudioMixer _audioMixer;

    [Header("Panels & Tabs")]
    [SerializeField] private GameObject _menuRoot;
    [SerializeField] private GameObject _settingsPanel;
    [SerializeField] private GameObject _controlsPanel;
    [SerializeField] private Button _settingsTabButton;
    [SerializeField] private Button _controlsTabButton;
    [SerializeField] private Button _resumeButton;
    [SerializeField] private Button _resetDefaultsButton;

    [Header("Settings Controls")]
    [SerializeField] private Slider _masterSlider;
    [SerializeField] private TMP_Text _masterValueText;
    [SerializeField] private Slider _musicSlider;
    [SerializeField] private TMP_Text _musicValueText;
    [SerializeField] private Slider _sfxSlider;
    [SerializeField] private TMP_Text _sfxValueText;
    [SerializeField] private Slider _sensitivitySlider;
    [SerializeField] private TMP_Text _sensitivityValueText;
    [SerializeField] private Toggle _invertYToggle;

    public event Action<bool> PauseStateChanged;

    private readonly StringBuilder _sb = new StringBuilder(16);

    private bool _isOpen;
    private int _lockerClosedFrame = -1;
    private int _tutorialClosedFrame = -1;

    public bool IsOpen => _isOpen;

    private void Awake()
    {
        GameSettings.EnsureLoaded();
        GameSettings.ApplyAudio(_audioMixer);

        _menuRoot.SetActive(false);
        _isOpen = false;
        ShowSettingsTab();
        SyncControlsFromSettings();
    }

    private void OnEnable()
    {
        _lockerUi.LockerOpenChanged += HandleLockerOpenChanged;
        if (_tutorialUi != null)
        {
            _tutorialUi.TutorialOpenChanged += HandleTutorialOpenChanged;
        }

        _settingsTabButton.onClick.AddListener(ShowSettingsTab);
        _controlsTabButton.onClick.AddListener(ShowControlsTab);
        _resumeButton.onClick.AddListener(Close);
        _resetDefaultsButton.onClick.AddListener(HandleResetDefaultsClicked);

        _masterSlider.onValueChanged.AddListener(HandleMasterChanged);
        _musicSlider.onValueChanged.AddListener(HandleMusicChanged);
        _sfxSlider.onValueChanged.AddListener(HandleSfxChanged);
        _sensitivitySlider.onValueChanged.AddListener(HandleSensitivityChanged);
        _invertYToggle.onValueChanged.AddListener(HandleInvertYChanged);
    }

    private void Update()
    {
        if (Keyboard.current == null || _playerHealth.IsDead)
        {
            return;
        }

        if (_lockerUi.IsOpen || Time.frameCount == _lockerClosedFrame)
        {
            return;
        }

        if (_tutorialUi != null && (_tutorialUi.IsOpen || Time.frameCount == _tutorialClosedFrame))
        {
            return;
        }

        if (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.tabKey.wasPressedThisFrame)
        {
            if (_isOpen)
            {
                Close();
            }
            else
            {
                Open();
            }
        }
    }

    private void OnDisable()
    {
        _lockerUi.LockerOpenChanged -= HandleLockerOpenChanged;
        if (_tutorialUi != null)
        {
            _tutorialUi.TutorialOpenChanged -= HandleTutorialOpenChanged;
        }

        _settingsTabButton.onClick.RemoveListener(ShowSettingsTab);
        _controlsTabButton.onClick.RemoveListener(ShowControlsTab);
        _resumeButton.onClick.RemoveListener(Close);
        _resetDefaultsButton.onClick.RemoveListener(HandleResetDefaultsClicked);

        _masterSlider.onValueChanged.RemoveListener(HandleMasterChanged);
        _musicSlider.onValueChanged.RemoveListener(HandleMusicChanged);
        _sfxSlider.onValueChanged.RemoveListener(HandleSfxChanged);
        _sensitivitySlider.onValueChanged.RemoveListener(HandleSensitivityChanged);
        _invertYToggle.onValueChanged.RemoveListener(HandleInvertYChanged);
    }

    private void OnDestroy()
    {
        if (_isOpen)
        {
            Time.timeScale = 1f;
        }
    }

    public void Open()
    {
        if (_isOpen)
        {
            return;
        }

        _isOpen = true;
        _menuRoot.SetActive(true);
        Time.timeScale = 0f;

        SyncControlsFromSettings();
        SetPlayerUiBlocked(true);
        PauseStateChanged?.Invoke(true);
    }

    public void Close()
    {
        if (!_isOpen)
        {
            return;
        }

        _isOpen = false;
        _menuRoot.SetActive(false);
        Time.timeScale = 1f;

        GameSettings.Save();
        SetPlayerUiBlocked(false);
        PauseStateChanged?.Invoke(false);
    }

    private void ShowSettingsTab()
    {
        _settingsPanel.SetActive(true);
        _controlsPanel.SetActive(false);
    }

    private void ShowControlsTab()
    {
        _settingsPanel.SetActive(false);
        _controlsPanel.SetActive(true);
    }

    private void HandleLockerOpenChanged(bool isLockerOpen)
    {
        if (!isLockerOpen)
        {
            _lockerClosedFrame = Time.frameCount;
        }
    }

    private void HandleMasterChanged(float value)
    {
        GameSettings.SetMasterVolume(value, _audioMixer);
        UpdatePercentText(_masterValueText, value);
    }

    private void HandleMusicChanged(float value)
    {
        GameSettings.SetMusicVolume(value, _audioMixer);
        UpdatePercentText(_musicValueText, value);
    }

    private void HandleSfxChanged(float value)
    {
        GameSettings.SetSfxVolume(value, _audioMixer);
        UpdatePercentText(_sfxValueText, value);
    }

    private void HandleSensitivityChanged(float value)
    {
        GameSettings.SetMouseSensitivity(value);
        UpdateSensitivityText(value);
    }

    private void HandleInvertYChanged(bool isInverted)
    {
        GameSettings.SetInvertY(isInverted);
    }

    private void HandleResetDefaultsClicked()
    {
        GameSettings.ResetToDefaults(_audioMixer);
        SyncControlsFromSettings();
    }

    private void SyncControlsFromSettings()
    {
        _masterSlider.SetValueWithoutNotify(GameSettings.MasterVolume);
        _musicSlider.SetValueWithoutNotify(GameSettings.MusicVolume);
        _sfxSlider.SetValueWithoutNotify(GameSettings.SfxVolume);
        _sensitivitySlider.SetValueWithoutNotify(GameSettings.MouseSensitivity);
        _invertYToggle.SetIsOnWithoutNotify(GameSettings.InvertY);

        UpdatePercentText(_masterValueText, GameSettings.MasterVolume);
        UpdatePercentText(_musicValueText, GameSettings.MusicVolume);
        UpdatePercentText(_sfxValueText, GameSettings.SfxVolume);
        UpdateSensitivityText(GameSettings.MouseSensitivity);
    }

    private void UpdatePercentText(TMP_Text targetText, float normalizedValue)
    {
        _sb.Clear();
        _sb.Append(Mathf.RoundToInt(normalizedValue * 100f));
        _sb.Append('%');
        targetText.SetText(_sb);
    }

    private void UpdateSensitivityText(float sensitivity)
    {
        _sb.Clear();
        int tenths = Mathf.RoundToInt(sensitivity * 10f);
        _sb.Append(tenths / 10);
        _sb.Append('.');
        _sb.Append(tenths % 10);
        _sb.Append('x');
        _sensitivityValueText.SetText(_sb);
    }

    private void SetPlayerUiBlocked(bool isBlocked)
    {
        _cameraController.SetUiBlocked(isBlocked);
        _weaponController.SetUiBlocked(isBlocked);
        _meleeAttacker.SetUiBlocked(isBlocked);
        _interactor.SetUiBlocked(isBlocked);
    }

    private void HandleTutorialOpenChanged(bool isOpen)
    {
        if (!isOpen)
        {
            _tutorialClosedFrame = Time.frameCount;
        }
    }
}
