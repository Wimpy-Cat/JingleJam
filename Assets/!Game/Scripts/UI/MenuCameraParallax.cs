using UnityEngine;
using UnityEngine.InputSystem;

public class MenuCameraParallax : MonoBehaviour
{
    [Header("Parallax Settings")]
    [SerializeField] private Vector2 _maxPositionOffset = new Vector2(0.35f, 0.2f);
    [SerializeField] private Vector2 _maxRotationAngles = new Vector2(2.5f, 3.5f);
    [SerializeField] private float _smoothSpeed = 5f;

    private Vector3 _initialLocalPosition;
    private Quaternion _initialLocalRotation;

    private void Awake()
    {
        _initialLocalPosition = transform.localPosition;
        _initialLocalRotation = transform.localRotation;
    }

    private void Update()
    {
        Vector2 normalizedMouse = GetNormalizedMouseOffset();

        Vector3 targetPosition = _initialLocalPosition + new Vector3(
            normalizedMouse.x * _maxPositionOffset.x,
            normalizedMouse.y * _maxPositionOffset.y,
            0f);

        Quaternion targetRotation = _initialLocalRotation * Quaternion.Euler(
            -normalizedMouse.y * _maxRotationAngles.x,
            normalizedMouse.x * _maxRotationAngles.y,
            0f);

        float t = 1f - Mathf.Exp(-_smoothSpeed * Time.unscaledDeltaTime);
        transform.localPosition = Vector3.Lerp(transform.localPosition, targetPosition, t);
        transform.localRotation = Quaternion.Slerp(transform.localRotation, targetRotation, t);
    }

    private Vector2 GetNormalizedMouseOffset()
    {
        if (Mouse.current == null || Screen.width <= 0 || Screen.height <= 0)
        {
            return Vector2.zero;
        }

        Vector2 mousePos = Mouse.current.position.ReadValue();
        float nx = (mousePos.x / Screen.width) * 2f - 1f;
        float ny = (mousePos.y / Screen.height) * 2f - 1f;

        return new Vector2(Mathf.Clamp(nx, -1f, 1f), Mathf.Clamp(ny, -1f, 1f));
    }
}
