using System;
using UnityEngine;
using UnityEngine.Audio;

public static class GameSettings
{
    private const string MasterVolumeKey = "settings_master_volume";
    private const string MusicVolumeKey = "settings_music_volume";
    private const string SfxVolumeKey = "settings_sfx_volume";
    private const string SensitivityKey = "settings_mouse_sensitivity";
    private const string InvertYKey = "settings_invert_y";

    private const float MinSensitivity = 0.1f;
    private const float MaxSensitivity = 3f;

    public static event Action SettingsChanged;

    private static bool _isLoaded;
    private static bool _hasActiveMixer;
    private static float _masterVolume = 1f;
    private static float _musicVolume = 1f;
    private static float _sfxVolume = 1f;
    private static float _mouseSensitivity = 1f;
    private static bool _invertY;

    public static bool HasActiveMixer => _hasActiveMixer;

    public static float SfxGain => _hasActiveMixer ? 1f : SfxVolume;
    public static float MusicGain => _hasActiveMixer ? 1f : MusicVolume;

    public static float MasterVolume
    {
        get
        {
            EnsureLoaded();
            return _masterVolume;
        }
    }

    public static float MusicVolume
    {
        get
        {
            EnsureLoaded();
            return _musicVolume;
        }
    }

    public static float SfxVolume
    {
        get
        {
            EnsureLoaded();
            return _sfxVolume;
        }
    }

    public static float MouseSensitivity
    {
        get
        {
            EnsureLoaded();
            return _mouseSensitivity;
        }
    }

    public static bool InvertY
    {
        get
        {
            EnsureLoaded();
            return _invertY;
        }
    }

    public static void EnsureLoaded()
    {
        if (_isLoaded)
        {
            return;
        }

        _masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MasterVolumeKey, 1f));
        _musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicVolumeKey, 1f));
        _sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxVolumeKey, 1f));
        _mouseSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(SensitivityKey, 1f), MinSensitivity, MaxSensitivity);
        _invertY = PlayerPrefs.GetInt(InvertYKey, 0) == 1;
        _isLoaded = true;

        ApplyAudio(null);
    }

    public static void SetMasterVolume(float value, AudioMixer mixer = null)
    {
        EnsureLoaded();
        _masterVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(MasterVolumeKey, _masterVolume);
        ApplyAudio(mixer);
        SettingsChanged?.Invoke();
    }

    public static void SetMusicVolume(float value, AudioMixer mixer = null)
    {
        EnsureLoaded();
        _musicVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(MusicVolumeKey, _musicVolume);
        ApplyAudio(mixer);
        SettingsChanged?.Invoke();
    }

    public static void SetSfxVolume(float value, AudioMixer mixer = null)
    {
        EnsureLoaded();
        _sfxVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(SfxVolumeKey, _sfxVolume);
        ApplyAudio(mixer);
        SettingsChanged?.Invoke();
    }

    public static void SetMouseSensitivity(float value)
    {
        EnsureLoaded();
        _mouseSensitivity = Mathf.Clamp(value, MinSensitivity, MaxSensitivity);
        PlayerPrefs.SetFloat(SensitivityKey, _mouseSensitivity);
        SettingsChanged?.Invoke();
    }

    public static void SetInvertY(bool invert)
    {
        EnsureLoaded();
        _invertY = invert;
        PlayerPrefs.SetInt(InvertYKey, _invertY ? 1 : 0);
        SettingsChanged?.Invoke();
    }

    public static void ResetToDefaults(AudioMixer mixer = null)
    {
        _masterVolume = 1f;
        _musicVolume = 1f;
        _sfxVolume = 1f;
        _mouseSensitivity = 1f;
        _invertY = false;
        _isLoaded = true;

        PlayerPrefs.SetFloat(MasterVolumeKey, _masterVolume);
        PlayerPrefs.SetFloat(MusicVolumeKey, _musicVolume);
        PlayerPrefs.SetFloat(SfxVolumeKey, _sfxVolume);
        PlayerPrefs.SetFloat(SensitivityKey, _mouseSensitivity);
        PlayerPrefs.SetInt(InvertYKey, 0);
        PlayerPrefs.Save();

        ApplyAudio(mixer);
        SettingsChanged?.Invoke();
    }

    public static void Save()
    {
        PlayerPrefs.Save();
    }

    public static void ApplyAudio(AudioMixer mixer)
    {
        AudioListener.volume = _masterVolume;

        if (mixer == null)
        {
            _hasActiveMixer = false;
            return;
        }

        _hasActiveMixer = true;
        mixer.SetFloat("MasterVolume", LinearToDecibels(_masterVolume));
        mixer.SetFloat("MusicVolume", LinearToDecibels(_musicVolume));
        mixer.SetFloat("SfxVolume", LinearToDecibels(_sfxVolume));
    }

    private static float LinearToDecibels(float linear)
    {
        return Mathf.Log10(Mathf.Max(0.0001f, linear)) * 20f;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        SettingsChanged = null;
        _isLoaded = false;
        _hasActiveMixer = false;
        _masterVolume = 1f;
        _musicVolume = 1f;
        _sfxVolume = 1f;
        _mouseSensitivity = 1f;
        _invertY = false;
    }
}
