using System.Text;
using TMPro;
using UnityEngine;

public class WaveHudView : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private WaveController _waveController;
    [SerializeField] private TMP_Text _waveTitleText;
    [SerializeField] private TMP_Text _waveTimerText;

    private readonly StringBuilder _titleBuilder = new StringBuilder(24);
    private readonly StringBuilder _timerBuilder = new StringBuilder(12);

    private WavePhase _lastPhase = (WavePhase)(-1);
    private int _lastWave = -1;
    private int _lastSeconds = -1;

    private void OnEnable()
    {
        _waveController.OnStateTicked += HandleStateTicked;
    }

    private void Start()
    {
        HandleStateTicked(_waveController.CurrentPhase, _waveController.CurrentWave, _waveController.PhaseTimer);
    }

    private void OnDisable()
    {
        _waveController.OnStateTicked -= HandleStateTicked;
    }

    private void HandleStateTicked(WavePhase phase, int waveNumber, float remainingSeconds)
    {
        int totalSeconds = Mathf.Max(0, Mathf.CeilToInt(remainingSeconds));

        if (phase != _lastPhase || waveNumber != _lastWave)
        {
            _lastPhase = phase;
            _lastWave = waveNumber;
            UpdateTitleText(phase, waveNumber);
        }

        if (totalSeconds != _lastSeconds || phase == WavePhase.OvertimeEnrage)
        {
            _lastSeconds = totalSeconds;
            UpdateTimerText(phase, totalSeconds);
        }
    }

    private void UpdateTitleText(WavePhase phase, int waveNumber)
    {
        _titleBuilder.Clear();

        if (phase == WavePhase.Intermission)
        {
            _titleBuilder.Append(waveNumber == 0 ? "ПРИГОТОВЬТЕСЬ" : "ПЕРЕРЫВ");
        }
        else if (phase == WavePhase.OvertimeEnrage)
        {
            _titleBuilder.Append("ВОЛНА ");
            _titleBuilder.Append(waveNumber);
            _titleBuilder.Append(" - ЗАЧИСТКА!");
        }
        else
        {
            _titleBuilder.Append("ВОЛНА ");
            _titleBuilder.Append(waveNumber);
        }

        _waveTitleText.SetText(_titleBuilder);
    }

    private void UpdateTimerText(WavePhase phase, int totalSeconds)
    {
        _timerBuilder.Clear();

        if (phase == WavePhase.OvertimeEnrage)
        {
            _timerBuilder.Append("ЯРОСТЬ");
            _waveTimerText.SetText(_timerBuilder);
            return;
        }

        int minutes = totalSeconds / 60;
        int seconds = totalSeconds % 60;

        if (minutes < 10)
        {
            _timerBuilder.Append('0');
        }

        _timerBuilder.Append(minutes);
        _timerBuilder.Append(':');

        if (seconds < 10)
        {
            _timerBuilder.Append('0');
        }

        _timerBuilder.Append(seconds);
        _waveTimerText.SetText(_timerBuilder);
    }
}
