using UnityEngine;
using UnityEngine.Audio;

public class UiAudioController : MonoBehaviour
{
    [Header("Audio References")]
    [SerializeField] private SfxPool _sfxPool;
    [SerializeField] private AudioMixerGroup _uiGroup;

    [Header("Optional Gameplay References")]
    [SerializeField] private PauseMenuUi _pauseMenu;
    [SerializeField] private WeaponLockerUi _lockerUi;
    [SerializeField] private WeaponLockerStorage _lockerStorage;

    [Header("Clips")]
    [SerializeField] private AudioClip _buttonClickClip;
    [SerializeField] private AudioClip _pauseOpenClip;
    [SerializeField] private AudioClip _pauseCloseClip;
    [SerializeField] private AudioClip _lockerOpenClip;
    [SerializeField] private AudioClip _lockerCloseClip;
    [SerializeField] private AudioClip _lockerWeaponTakenClip;

    private void OnEnable()
    {
        if (_pauseMenu != null)
        {
            _pauseMenu.PauseStateChanged += HandlePauseStateChanged;
        }

        if (_lockerUi != null)
        {
            _lockerUi.LockerOpenChanged += HandleLockerOpenChanged;
        }

        if (_lockerStorage != null)
        {
            _lockerStorage.WeaponTaken += HandleWeaponTaken;
        }
    }

    private void OnDisable()
    {
        if (_pauseMenu != null)
        {
            _pauseMenu.PauseStateChanged -= HandlePauseStateChanged;
        }

        if (_lockerUi != null)
        {
            _lockerUi.LockerOpenChanged -= HandleLockerOpenChanged;
        }

        if (_lockerStorage != null)
        {
            _lockerStorage.WeaponTaken -= HandleWeaponTaken;
        }
    }

    public void PlayButtonClick()
    {
        _sfxPool.Play2DSound(_buttonClickClip, 1f, 1f, _uiGroup);
    }

    private void HandlePauseStateChanged(bool isPaused)
    {
        AudioClip clip = isPaused ? _pauseOpenClip : _pauseCloseClip;
        _sfxPool.Play2DSound(clip, 1f, 1f, _uiGroup);
    }

    private void HandleLockerOpenChanged(bool isOpen)
    {
        AudioClip clip = isOpen ? _lockerOpenClip : _lockerCloseClip;
        _sfxPool.Play2DSound(clip, 1f, 1f, _uiGroup);
    }

    private void HandleWeaponTaken(WeaponConfig weapon)
    {
        _sfxPool.Play2DSound(_lockerWeaponTakenClip, 1f, 1f, _uiGroup);
    }
}
