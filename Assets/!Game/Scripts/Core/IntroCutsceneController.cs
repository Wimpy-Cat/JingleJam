using System;
using UnityEngine;
using UnityEngine.Playables;

public class IntroCutsceneController : MonoBehaviour
{
    [Header("Timeline")]
    [SerializeField] private PlayableDirector _director;

    [Header("Player Control")]
    [SerializeField] private PlayerInputReader _inputReader;
    [SerializeField] private PlayerCameraController _cameraController;
    [SerializeField] private PlayerWeaponController _weaponController;
    [SerializeField] private PlayerMeleeAttacker _meleeAttacker;
    [SerializeField] private PlayerInteractor _interactor;
    [SerializeField] private Camera _playerCamera;

    [Header("Gameplay & Visuals")]
    [SerializeField] private WaveController _waveController;
    [SerializeField] private GameObject _playerSpriteObject;
    [SerializeField] private GameObject _hudRoot;

    public event Action CutsceneStarted;
    public event Action CutsceneFinished;

    private static bool s_hasPlayed;

    private bool _isPlaying;
    private bool _isDestroyed;

    public static bool HasPlayed => s_hasPlayed;
    public bool IsPlaying => _isPlaying;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        s_hasPlayed = false;
    }

    private void Awake()
    {
        if (s_hasPlayed)
        {
            _director.playOnAwake = false;
            _director.Stop();

            if (_playerSpriteObject != null)
            {
                _playerSpriteObject.SetActive(false);
            }

            return;
        }

        if (_director.playOnAwake)
        {
            s_hasPlayed = true;
            BeginCutsceneState();
        }
    }

    private void OnEnable()
    {
        _director.stopped += HandleDirectorStopped;
    }

    private void OnDisable()
    {
        _director.stopped -= HandleDirectorStopped;
    }

    private void OnDestroy()
    {
        _isDestroyed = true;
        _director.stopped -= HandleDirectorStopped;
    }

    public void StartCutscene()
    {
        if (_isPlaying)
        {
            return;
        }

        s_hasPlayed = true;
        BeginCutsceneState();
        _director.time = 0d;
        _director.Play();
    }

    private void BeginCutsceneState()
    {
        _isPlaying = true;

        _inputReader.enabled = false;
        _cameraController.enabled = false;
        _playerCamera.enabled = false;

        _weaponController.SetUiBlocked(true);
        _meleeAttacker.SetUiBlocked(true);
        _interactor.SetUiBlocked(true);

        if (_waveController != null)
        {
            _waveController.SetPaused(true);
        }

        if (_playerSpriteObject != null)
        {
            _playerSpriteObject.SetActive(true);
        }

        if (_hudRoot != null)
        {
            _hudRoot.SetActive(false);
        }

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        CutsceneStarted?.Invoke();
    }

    private void HandleDirectorStopped(PlayableDirector director)
    {
        if (!_isPlaying || _isDestroyed || _playerCamera == null)
        {
            return;
        }

        _isPlaying = false;

        _playerCamera.enabled = true;
        _cameraController.enabled = true;
        _inputReader.enabled = true;

        _weaponController.SetUiBlocked(false);
        _meleeAttacker.SetUiBlocked(false);
        _interactor.SetUiBlocked(false);

        if (_playerSpriteObject != null)
        {
            _playerSpriteObject.SetActive(false);
        }

        if (_waveController != null)
        {
            _waveController.SetPaused(false);
        }

        if (_hudRoot != null)
        {
            _hudRoot.SetActive(true);
        }

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        CutsceneFinished?.Invoke();
    }
}
