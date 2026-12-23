using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class DeathScreenUi : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GameObject _root;
    [SerializeField] private CanvasGroup _canvasGroup;
    [SerializeField] private TMP_Text _giftsCollectedText;
    [SerializeField] private TMP_Text _enemiesKilledText;
    [SerializeField] private TMP_Text _coinsEarnedText;
    [SerializeField] private Button _restartButton;
    [SerializeField] private Button _menuButton;

    [Header("Settings")]
    [SerializeField] private string _menuSceneName = "scn_main_menu";
    [SerializeField] private float _fadeInDuration = 0.6f;

    private readonly StringBuilder _sb = new StringBuilder(16);

    private int _enemiesKilled;
    private bool _isShown;
    private bool _isTransitioning;

    private void Awake()
    {
        _canvasGroup.alpha = 0f;
        _canvasGroup.interactable = false;
        _canvasGroup.blocksRaycasts = false;
        _root.SetActive(false);
    }

    private void OnEnable()
    {
        EnemyBase.AnyEnemyKilled += HandleAnyEnemyKilled;
        _restartButton.onClick.AddListener(HandleRestartClicked);
        _menuButton.onClick.AddListener(HandleMenuClicked);
    }

    private void OnDisable()
    {
        EnemyBase.AnyEnemyKilled -= HandleAnyEnemyKilled;
        _restartButton.onClick.RemoveListener(HandleRestartClicked);
        _menuButton.onClick.RemoveListener(HandleMenuClicked);
    }

    public void Show(int totalGiftsCollected)
    {
        if (_isShown)
        {
            return;
        }

        _isShown = true;
        _root.SetActive(true);
        _canvasGroup.alpha = 0f;
        _canvasGroup.interactable = false;
        _canvasGroup.blocksRaycasts = true;

        int earnedCoins = _enemiesKilled * MetaProgression.CoinsPerKill;
        MetaProgression.AddCoins(earnedCoins);

        SetCounterText(_giftsCollectedText, totalGiftsCollected);
        SetCounterText(_enemiesKilledText, _enemiesKilled);

        if (_coinsEarnedText != null)
        {
            _sb.Clear();
            _sb.Append('+');
            _sb.Append(earnedCoins);
            _coinsEarnedText.SetText(_sb);
        }

        FadeInAsync();
    }

    private void HandleAnyEnemyKilled(EnemyConfig config, GameObject instigator, float killHealMultiplier)
    {
        _enemiesKilled++;
    }

    private void HandleRestartClicked()
    {
        if (_isTransitioning)
        {
            return;
        }

        _isTransitioning = true;
        _canvasGroup.interactable = false;
        Time.timeScale = 1f;
        ScreenFader.LoadSceneWithFade(SceneManager.GetActiveScene().name);
    }

    private void HandleMenuClicked()
    {
        if (_isTransitioning)
        {
            return;
        }

        _isTransitioning = true;
        _canvasGroup.interactable = false;
        Time.timeScale = 1f;
        ScreenFader.LoadSceneWithFade(_menuSceneName);
    }

    private async void FadeInAsync()
    {
        if (_fadeInDuration <= 0f)
        {
            _canvasGroup.alpha = 1f;
            _canvasGroup.interactable = true;
            return;
        }

        float elapsed = 0f;
        while (elapsed < _fadeInDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / _fadeInDuration);
            _canvasGroup.alpha = t;

            try
            {
                await Awaitable.NextFrameAsync(destroyCancellationToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }

        _canvasGroup.alpha = 1f;
        _canvasGroup.interactable = true;
    }

    private void SetCounterText(TMP_Text targetText, int value)
    {
        _sb.Clear();
        _sb.Append(value);
        targetText.SetText(_sb);
    }
}
