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
    [SerializeField] private string _storySceneName = "scn_scenes";
    [SerializeField] private string _endlessSceneName = "scn_loop_mode";

    [Header("Audio (Optional Mixer)")]
    [SerializeField] private AudioMixer _audioMixer;

    [Header("Panels")]
    [SerializeField] private GameObject _mainPanel;
    [SerializeField] private GameObject _modeSelectPanel;
    [SerializeField] private GameObject _shopPanel;
    [SerializeField] private MetaShopUi _shopUi;
    [SerializeField] private GameObject _settingsPanel;
    [SerializeField] private GameObject _creditsPanel;
    [SerializeField] private CreditsScroller _creditsScroller;

    [Header("Main Buttons")]
    [SerializeField] private Button _playButton;
    [SerializeField] private Button _shopButton;
    [SerializeField] private Button _settingsButton;
    [SerializeField] private Button _creditsButton;

    [Header("Mode Select Buttons")]
    [SerializeField] private Button _storyModeButton;
    [SerializeField] private Button _endlessModeButton;
    [SerializeField] private Button _modeSelectBackButton;

    [Header("Back / Utility Buttons")]
    [SerializeField] private Button _shopBackButton;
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
        _playButton.onClick.AddListener(ShowModeSelectPanel);
        _shopButton.onClick.AddListener(ShowShopPanel);
        _settingsButton.onClick.AddListener(ShowSettingsPanel);
        _creditsButton.onClick.AddListener(ShowCreditsPanel);

        _storyModeButton.onClick.AddListener(HandleStoryModeClicked);
        _endlessModeButton.onClick.AddListener(HandleEndlessModeClicked);
        _modeSelectBackButton.onClick.AddListener(ShowMainPanel);

        _shopBackButton.onClick.AddListener(ShowMainPanel);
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
        _playButton.onClick.RemoveListener(ShowModeSelectPanel);
        _shopButton.onClick.RemoveListener(ShowShopPanel);
        _settingsButton.onClick.RemoveListener(ShowSettingsPanel);
        _creditsButton.onClick.RemoveListener(ShowCreditsPanel);

        _storyModeButton.onClick.RemoveListener(HandleStoryModeClicked);
        _endlessModeButton.onClick.RemoveListener(HandleEndlessModeClicked);
        _modeSelectBackButton.onClick.RemoveListener(ShowMainPanel);

        _shopBackButton.onClick.RemoveListener(ShowMainPanel);
        _settingsBackButton.onClick.RemoveListener(HandleSettingsBackClicked);
        _resetDefaultsButton.onClick.RemoveListener(HandleResetDefaultsClicked);
        _creditsBackButton.onClick.RemoveListener(ShowMainPanel);

        _masterSlider.onValueChanged.RemoveListener(HandleMasterChanged);
        _musicSlider.onValueChanged.RemoveListener(HandleMusicChanged);
        _sfxSlider.onValueChanged.RemoveListener(HandleSfxChanged);
        _sensitivitySlider.onValueChanged.RemoveListener(HandleSensitivityChanged);
        _invertYToggle.onValueChanged.RemoveListener(HandleInvertYChanged);
    }

    private void HandleStoryModeClicked()
    {
        LoadGameScene(_storySceneName);
    }

    private void HandleEndlessModeClicked()
    {
        LoadGameScene(_endlessSceneName);
    }

    private void LoadGameScene(string sceneName)
    {
        GameSettings.Save();
        Time.timeScale = 1f;
        ScreenFader.LoadSceneWithFade(sceneName);
    }

    private void ShowMainPanel()
    {
        _creditsScroller.StopScrolling();
        _mainPanel.SetActive(true);
        _modeSelectPanel.SetActive(false);
        _shopPanel.SetActive(false);
        _settingsPanel.SetActive(false);
        _creditsPanel.SetActive(false);
    }

    private void ShowModeSelectPanel()
    {
        _creditsScroller.StopScrolling();
        _mainPanel.SetActive(false);
        _modeSelectPanel.SetActive(true);
        _shopPanel.SetActive(false);
        _settingsPanel.SetActive(false);
        _creditsPanel.SetActive(false);
    }

    private void ShowShopPanel()
    {
        _creditsScroller.StopScrolling();
        _mainPanel.SetActive(false);
        _modeSelectPanel.SetActive(false);
        _shopPanel.SetActive(true);
        _settingsPanel.SetActive(false);
        _creditsPanel.SetActive(false);
        _shopUi.Refresh();
    }

    private void ShowSettingsPanel()
    {
        _creditsScroller.StopScrolling();
        SyncControlsFromSettings();
        _mainPanel.SetActive(false);
        _modeSelectPanel.SetActive(false);
        _shopPanel.SetActive(false);
        _settingsPanel.SetActive(true);
        _creditsPanel.SetActive(false);
    }

    private void ShowCreditsPanel()
    {
        _mainPanel.SetActive(false);
        _modeSelectPanel.SetActive(false);
        _shopPanel.SetActive(false);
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
