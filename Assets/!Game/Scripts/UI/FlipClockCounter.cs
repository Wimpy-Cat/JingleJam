using UnityEngine;

public class FlipClockCounter : MonoBehaviour
{
    [Header("Digits (Left to Right)")]
    [SerializeField] private FlipClockDigit[] _digits;

    private bool _hasInitialValue;

    public void SetValue(int value)
    {
        int clamped = Mathf.Max(0, value);
        int divisor = 1;
        for (int i = 1; i < _digits.Length; i++)
        {
            divisor *= 10;
        }

        for (int i = 0; i < _digits.Length; i++)
        {
            int digit = (clamped / divisor) % 10;
            divisor /= 10;

            if (_hasInitialValue)
            {
                _digits[i].FlipToDigit(digit);
            }
            else
            {
                _digits[i].SetDigitImmediate(digit);
            }
        }

        _hasInitialValue = true;
    }

    public void SetInfinite()
    {
        for (int i = 0; i < _digits.Length; i++)
        {
            bool isLast = i == _digits.Length - 1;
            if (_hasInitialValue)
            {
                _digits[i].FlipToSpecial(isLast);
            }
            else
            {
                _digits[i].SetSpecialImmediate(isLast);
            }
        }

        _hasInitialValue = true;
    }

    public void SetAlertState(bool isAlert)
    {
        for (int i = 0; i < _digits.Length; i++)
        {
            _digits[i].SetAlertState(isAlert);
        }
    }
}
