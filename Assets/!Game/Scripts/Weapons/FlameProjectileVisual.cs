using UnityEngine;

public class FlameProjectileVisual : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Projectile _projectile;
    [SerializeField] private Transform _visualTransform;

    [Header("Scale Over Flight")]
    [SerializeField] private float _startScale = 0.32f;
    [SerializeField] private float _endScale = 1.35f;
    [SerializeField] private float _spinSpeed = 240f;

    private float _lifetime = 0.45f;
    private float _elapsed;
    private bool _isPlaying;

    private void OnEnable()
    {
        _projectile.Launched += HandleLaunched;
    }

    private void Update()
    {
        if (!_isPlaying)
        {
            return;
        }

        float deltaTime = Time.deltaTime;
        _elapsed += deltaTime;
        float t = Mathf.Clamp01(_elapsed / Mathf.Max(0.01f, _lifetime));
        float scale = Mathf.Lerp(_startScale, _endScale, Mathf.Sqrt(t));
        _visualTransform.localScale = new Vector3(scale, scale, scale);
        _visualTransform.Rotate(0f, 0f, _spinSpeed * deltaTime, Space.Self);
    }

    private void OnDisable()
    {
        _projectile.Launched -= HandleLaunched;
        _isPlaying = false;
    }

    private void HandleLaunched(float lifetime)
    {
        _lifetime = lifetime;
        _elapsed = 0f;
        _isPlaying = true;
        _visualTransform.localScale = new Vector3(_startScale, _startScale, _startScale);
        _visualTransform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
    }
}
