using System.Threading;
using UnityEngine;

public class WeaponCabinetAnimator : MonoBehaviour
{
    [Header("Hierarchy")]
    [SerializeField] private Transform _doorTransform;

    [Header("Animation")]
    [SerializeField] private float _openAngle = 105f;
    [SerializeField] private float _duration = 0.45f;

    private Quaternion _closedRotation;
    private Quaternion _openRotation;
    private CancellationTokenSource _animCts;

    private void Awake()
    {
        _closedRotation = _doorTransform.localRotation;
        _openRotation = _closedRotation * Quaternion.Euler(0f, _openAngle, 0f);
    }

    private void OnDestroy()
    {
        CancelCurrent();
    }

    public void Open()
    {
        StartSwing(_openRotation);
    }

    public void Close()
    {
        StartSwing(_closedRotation);
    }

    private void StartSwing(Quaternion targetRotation)
    {
        CancelCurrent();
        _animCts = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
        SwingAsync(targetRotation, _animCts.Token).Forget();
    }

    private void CancelCurrent()
    {
        if (_animCts == null)
        {
            return;
        }

        _animCts.Cancel();
        _animCts.Dispose();
        _animCts = null;
    }

    private async Awaitable SwingAsync(Quaternion targetRotation, CancellationToken ct)
    {
        Quaternion startRotation = _doorTransform.localRotation;
        float elapsed = 0f;

        while (elapsed < _duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / _duration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            _doorTransform.localRotation = Quaternion.Slerp(startRotation, targetRotation, eased);
            await Awaitable.NextFrameAsync(ct);
        }

        _doorTransform.localRotation = targetRotation;
    }
}

internal static class AwaitableExtensions
{
    public static async void Forget(this Awaitable awaitable)
    {
        try
        {
            await awaitable;
        }
        catch (System.OperationCanceledException)
        {
        }
    }
}
