using UnityEngine;
using UnityEngine.Audio;

public class SfxPool : MonoBehaviour
{
    [Header("Pool Settings")]
    [SerializeField] private int _poolSize = 24;
    [SerializeField] private AudioMixerGroup _defaultOutputGroup;
    [SerializeField] private float _defaultMinDistance = 2f;
    [SerializeField] private float _defaultMaxDistance = 35f;

    private AudioSource[] _sources;
    private float[] _baseVolumes;
    private int _nextIndex;

    private void Awake()
    {
        _sources = new AudioSource[_poolSize];
        _baseVolumes = new float[_poolSize];

        for (int i = 0; i < _poolSize; i++)
        {
            GameObject child = new GameObject($"aud_pool_{i:00}");
            child.transform.SetParent(transform, false);

            AudioSource source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.outputAudioMixerGroup = _defaultOutputGroup;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = _defaultMinDistance;
            source.maxDistance = _defaultMaxDistance;
            _sources[i] = source;
        }

        EnemyAudioController.RegisterPool(this);
    }

    private void OnEnable()
    {
        GameSettings.SettingsChanged += HandleSettingsChanged;
    }

    private void OnDisable()
    {
        GameSettings.SettingsChanged -= HandleSettingsChanged;
    }

    private void OnDestroy()
    {
        EnemyAudioController.ClearPool(this);
    }

    public static AudioClip PickRandom(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0)
        {
            return null;
        }

        if (clips.Length == 1)
        {
            return clips[0];
        }

        return clips[Random.Range(0, clips.Length)];
    }

    public void Play3DSound(
        AudioClip clip,
        Vector3 position,
        float volume = 1f,
        float pitch = 1f,
        AudioMixerGroup outputGroup = null,
        float minDistance = -1f,
        float maxDistance = -1f)
    {
        if (clip == null)
        {
            return;
        }

        AudioSource source = AcquireSource(out int index);
        _baseVolumes[index] = volume;
        source.transform.position = position;
        source.spatialBlend = 1f;
        source.minDistance = minDistance > 0f ? minDistance : _defaultMinDistance;
        source.maxDistance = maxDistance > 0f ? maxDistance : _defaultMaxDistance;
        source.outputAudioMixerGroup = outputGroup != null ? outputGroup : _defaultOutputGroup;
        source.pitch = pitch;
        source.volume = volume * GameSettings.SfxGain;
        source.clip = clip;
        source.Play();
    }

    public void Play2DSound(
        AudioClip clip,
        float volume = 1f,
        float pitch = 1f,
        AudioMixerGroup outputGroup = null)
    {
        if (clip == null)
        {
            return;
        }

        AudioSource source = AcquireSource(out int index);
        _baseVolumes[index] = volume;
        source.spatialBlend = 0f;
        source.outputAudioMixerGroup = outputGroup != null ? outputGroup : _defaultOutputGroup;
        source.pitch = pitch;
        source.volume = volume * GameSettings.SfxGain;
        source.clip = clip;
        source.Play();
    }

    private AudioSource AcquireSource(out int acquiredIndex)
    {
        int count = _sources.Length;
        for (int i = 0; i < count; i++)
        {
            int index = (_nextIndex + i) % count;
            if (!_sources[index].isPlaying)
            {
                _nextIndex = (index + 1) % count;
                acquiredIndex = index;
                return _sources[index];
            }
        }

        int fallbackIndex = _nextIndex;
        _nextIndex = (_nextIndex + 1) % count;
        acquiredIndex = fallbackIndex;
        return _sources[fallbackIndex];
    }

    private void HandleSettingsChanged()
    {
        float gain = GameSettings.SfxGain;
        for (int i = 0; i < _sources.Length; i++)
        {
            if (_sources[i].isPlaying)
            {
                _sources[i].volume = _baseVolumes[i] * gain;
            }
        }
    }
}
