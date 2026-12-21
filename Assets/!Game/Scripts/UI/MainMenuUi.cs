using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenuUi : MonoBehaviour
{
    [Header("Scene Loading")]
    [SerializeField] private string _gameSceneName = "scn_scenes";

    [Header("Audio (Optional Mixer)")]
    [SerializeField] private AudioMixer _audioMixer;

    [Header("Panels")]
    [SerializeField] private GameObject _mainPanel;
    [SerializeField] private GameObject _settingsPanel;
    [SerializeField] private GameObject _creditsPanel;
    [SerializeField] private CreditsScroller _creditsScroller;

    [Header("Main Buttons")]
    [SerializeField] private Button _playButton;
    [SerializeField] private Button _settingsButton;
    [SerializeField] private Button _creditsButton;

    [Header("Back / Utility Buttons")]
    [SerializeField] private Button _settingsBackButton;
    [SerializeField] private Button _resetDefaultsButton;
    [SerializeField] private Button _creditsBackButton;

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

    private readonly StringBuilder _sb = new StringBuilder(16);

    private void Awake()
    {
        GameSettings.EnsureLoaded();
        GameSettings.ApplyAudio(_audioMixer);

        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        SyncControlsFromSettings();
        ShowMainPanel();
    }

    private void OnEnable()
    {
        _playButton.onClick.AddListener(HandlePlayClicked);
        _settingsButton.onClick.AddListener(ShowSettingsPanel);
        _creditsButton.onClick.AddListener(ShowCreditsPanel);

        _settingsBackButton.onClick.AddListener(HandleSettingsBackClicked);
        _resetDefaultsButton.onClick.AddListener(HandleResetDefaultsClicked);
        _creditsBackButton.onClick.AddListener(ShowMainPanel);

        _masterSlider.onValueChanged.AddListener(HandleMasterChanged);
        _musicSlider.onValueChanged.AddListener(HandleMusicChanged);
        _sfxSlider.onValueChanged.AddListener(HandleSfxChanged);
        _sensitivitySlider.onValueChanged.AddListener(HandleSensitivityChanged);
        _invertYToggle.onValueChanged.AddListener(HandleInvertYChanged);
    }

    private void Update()
    {
        if (Keyboard.current == null)
        {
            return;
        }

        if (Keyboard.current.escapeKey.wasPressedThisFrame && !_mainPanel.activeSelf)
        {
            if (_settingsPanel.activeSelf)
            {
                GameSettings.Save();
            }

            ShowMainPanel();
        }
    }

    private void OnDisable()
    {
        _playButton.onClick.RemoveListener(HandlePlayClicked);
        _settingsButton.onClick.RemoveListener(ShowSettingsPanel);
        _creditsButton.onClick.RemoveListener(ShowCreditsPanel);

        _settingsBackButton.onClick.RemoveListener(HandleSettingsBackClicked);
        _resetDefaultsButton.onClick.RemoveListener(HandleResetDefaultsClicked);
        _creditsBackButton.onClick.RemoveListener(ShowMainPanel);

        _masterSlider.onValueChanged.RemoveListener(HandleMasterChanged);
        _musicSlider.onValueChanged.RemoveListener(HandleMusicChanged);
        _sfxSlider.onValueChanged.RemoveListener(HandleSfxChanged);
        _sensitivitySlider.onValueChanged.RemoveListener(HandleSensitivityChanged);
        _invertYToggle.onValueChanged.RemoveListener(HandleInvertYChanged);
    }

    private void HandlePlayClicked()
    {
        GameSettings.Save();
        Time.timeScale = 1f;
        ScreenFader.LoadSceneWithFade(_gameSceneName);
    }

    private void ShowMainPanel()
    {
        _creditsScroller.StopScrolling();
        _mainPanel.SetActive(true);
        _settingsPanel.SetActive(false);
        _creditsPanel.SetActive(false);
    }

    private void ShowSettingsPanel()
    {
        _creditsScroller.StopScrolling();
        SyncControlsFromSettings();
        _mainPanel.SetActive(false);
        _settingsPanel.SetActive(true);
        _creditsPanel.SetActive(false);
    }

    private void ShowCreditsPanel()
    {
        _mainPanel.SetActive(false);
        _settingsPanel.SetActive(false);
        _creditsPanel.SetActive(true);
        _creditsScroller.StartScrolling();
    }

    private void HandleSettingsBackClicked()
    {
        GameSettings.Save();
        ShowMainPanel();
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
}
