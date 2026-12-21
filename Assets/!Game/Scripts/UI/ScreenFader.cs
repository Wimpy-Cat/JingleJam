using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public class ScreenFader : MonoBehaviour
{
    private static ScreenFader _instance;

    [Header("References")]
    [SerializeField] private CanvasGroup _canvasGroup;

    [Header("Settings")]
    [SerializeField] private float _fadeOutDuration = 0.4f;
    [SerializeField] private float _fadeInDuration = 0.4f;

    private bool _isTransitioning;

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        DontDestroyOnLoad(gameObject);

        _canvasGroup.alpha = 0f;
        _canvasGroup.blocksRaycasts = false;
    }

    public static void LoadSceneWithFade(string sceneName)
    {
        if (_instance == null)
        {
            SceneManager.LoadScene(sceneName);
            return;
        }

        _instance.StartSceneTransition(sceneName);
    }

    private void StartSceneTransition(string sceneName)
    {
        if (_isTransitioning)
        {
            return;
        }

        _isTransitioning = true;
        TransitionRoutineAsync(sceneName);
    }

    private async void TransitionRoutineAsync(string sceneName)
    {
        try
        {
            _canvasGroup.blocksRaycasts = true;
            await FadeAsync(0f, 1f, _fadeOutDuration);

            Time.timeScale = 1f;
            await SceneManager.LoadSceneAsync(sceneName);

            await FadeAsync(1f, 0f, _fadeInDuration);
            _canvasGroup.blocksRaycasts = false;
        }
        catch (OperationCanceledException)
        {
            return;
        }
        finally
        {
            _isTransitioning = false;
        }
    }

    private async Awaitable FadeAsync(float fromAlpha, float toAlpha, float duration)
    {
        if (duration <= 0f)
        {
            _canvasGroup.alpha = toAlpha;
            return;
        }

        float elapsed = 0f;
        _canvasGroup.alpha = fromAlpha;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            _canvasGroup.alpha = Mathf.Lerp(fromAlpha, toAlpha, t);
            await Awaitable.NextFrameAsync(destroyCancellationToken);
        }

        _canvasGroup.alpha = toAlpha;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        _instance = null;
    }
}
