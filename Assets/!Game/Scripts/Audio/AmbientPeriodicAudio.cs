using UnityEngine;
using UnityEngine.Audio;

public class AmbientPeriodicAudio : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private SfxPool _sfxPool;
    [SerializeField] private AudioMixerGroup _ambientGroup;
    [SerializeField] private AudioClip[] _clips;

    [Header("Timing")]
    [SerializeField] private float _minInterval = 6f;
    [SerializeField] private float _maxInterval = 16f;
    [SerializeField] private float _volume = 0.6f;
    [SerializeField] private float _pitchVariance = 0.08f;
    [SerializeField] private float _minDistance = 4f;
    [SerializeField] private float _maxDistance = 40f;

    private float _timer;

    private void OnEnable()
    {
        ResetTimer();
    }

    private void Update()
    {
        _timer -= Time.deltaTime;
        if (_timer > 0f)
        {
            return;
        }

        AudioClip clip = SfxPool.PickRandom(_clips);
        float pitch = 1f + Random.Range(-_pitchVariance, _pitchVariance);
        _sfxPool.Play3DSound(clip, transform.position, _volume, pitch, _ambientGroup, _minDistance, _maxDistance);
        ResetTimer();
    }

    private void ResetTimer()
    {
        _timer = Random.Range(_minInterval, _maxInterval);
    }
}
