using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Audio;

public class EnemyAudioController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private EnemyBase _enemy;
    [SerializeField] private EnemyConfig _config;
    [SerializeField] private Health _health;
    [SerializeField] private NavMeshAgent _navMeshAgent;
    [SerializeField] private EnemyJumpController _jumpController;
    [SerializeField] private AudioSource _voiceSource;
    [SerializeField] private AudioMixerGroup _sfxGroup;

    [Header("Tuning")]
    [SerializeField] private float _stepDistance = 2f;
    [SerializeField] private float _minWalkSpeed = 0.8f;
    [SerializeField] private float _pitchVariance = 0.08f;
    [SerializeField] private float _voiceMinInterval = 6f;
    [SerializeField] private float _voiceMaxInterval = 14f;
    [SerializeField] private float _globalVoiceCooldown = 1.6f;

    private static SfxPool _sfxPool;
    private static float _nextGlobalVoiceTime;

    private float _stepAccumulator;
    private float _voiceTimer;

    private void OnEnable()
    {
        _stepAccumulator = 0f;
        ResetVoiceTimer();

        _health.Damaged += HandleDamaged;
        _enemy.Defeated += HandleDefeated;
        _enemy.Enraged += HandleEnraged;
        GameSettings.SettingsChanged += HandleSettingsChanged;

        if (_jumpController != null)
        {
            _jumpController.JumpUpStarted += HandleJumped;
            _jumpController.JumpDownStarted += HandleJumped;
            _jumpController.Landed += HandleLanded;
        }
    }

    private void Update()
    {
        if (_health.IsDead)
        {
            return;
        }

        TickFootsteps();
        TickCombatVoice();
    }

    private void OnDisable()
    {
        _health.Damaged -= HandleDamaged;
        _enemy.Defeated -= HandleDefeated;
        _enemy.Enraged -= HandleEnraged;
        GameSettings.SettingsChanged -= HandleSettingsChanged;

        if (_jumpController != null)
        {
            _jumpController.JumpUpStarted -= HandleJumped;
            _jumpController.JumpDownStarted -= HandleJumped;
            _jumpController.Landed -= HandleLanded;
        }
    }

    public static void RegisterPool(SfxPool pool)
    {
        _sfxPool = pool;
    }

    public static void ClearPool(SfxPool pool)
    {
        if (_sfxPool == pool)
        {
            _sfxPool = null;
        }
    }

    private void TickFootsteps()
    {
        if (_navMeshAgent == null || !_navMeshAgent.enabled)
        {
            return;
        }

        if (_jumpController != null && _jumpController.IsJumping)
        {
            _stepAccumulator = 0f;
            return;
        }

        float speed = _navMeshAgent.velocity.magnitude;
        if (speed < _minWalkSpeed)
        {
            _stepAccumulator = 0f;
            return;
        }

        _stepAccumulator += speed * Time.deltaTime;
        if (_stepAccumulator < _stepDistance)
        {
            return;
        }

        _stepAccumulator -= _stepDistance;
        Play3DVaried(SfxPool.PickRandom(_config.FootstepClips), 0.7f);
    }

    private void TickCombatVoice()
    {
        _voiceTimer -= Time.deltaTime;
        if (_voiceTimer > 0f)
        {
            return;
        }

        ResetVoiceTimer();
        AudioClip[] pool = _enemy.IsEnraged ? _config.EnragedVoiceClips : _config.CombatVoiceClips;
        TryPlayVoice(pool);
    }

    private void HandleDamaged(DamageInfo info)
    {
        Play3DVaried(SfxPool.PickRandom(_config.HurtClips), 0.9f);
    }

    private void HandleDefeated(EnemyBase enemy)
    {
        Play3DVaried(SfxPool.PickRandom(_config.DeathClips), 1f);
    }

    private void HandleEnraged()
    {
        TryPlayVoice(_config.EnragedVoiceClips);
    }

    private void HandleJumped()
    {
        Play3DVaried(SfxPool.PickRandom(_config.JumpClips), 0.8f);
    }

    private void HandleLanded()
    {
        Play3DVaried(SfxPool.PickRandom(_config.LandClips), 0.8f);
    }

    private void TryPlayVoice(AudioClip[] clips)
    {
        if (Time.time < _nextGlobalVoiceTime || _voiceSource.isPlaying)
        {
            return;
        }

        AudioClip clip = SfxPool.PickRandom(clips);
        if (clip == null)
        {
            return;
        }

        _voiceSource.pitch = 1f + Random.Range(-_pitchVariance, _pitchVariance);
        _voiceSource.volume = GameSettings.SfxGain;
        _voiceSource.clip = clip;
        _voiceSource.Play();
        _nextGlobalVoiceTime = Time.time + _globalVoiceCooldown;
    }

    private void Play3DVaried(AudioClip clip, float volume)
    {
        if (_sfxPool == null)
        {
            return;
        }

        float pitch = 1f + Random.Range(-_pitchVariance, _pitchVariance);
        _sfxPool.Play3DSound(clip, transform.position, volume, pitch, _sfxGroup);
    }

    private void ResetVoiceTimer()
    {
        _voiceTimer = Random.Range(_voiceMinInterval, _voiceMaxInterval);
    }

    private void HandleSettingsChanged()
    {
        _voiceSource.volume = GameSettings.SfxGain;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        _sfxPool = null;
        _nextGlobalVoiceTime = 0f;
    }
}
