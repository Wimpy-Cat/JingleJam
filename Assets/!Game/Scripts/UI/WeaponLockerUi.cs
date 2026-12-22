using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class WeaponLockerUi : MonoBehaviour
{
    [Header("Player Controls")]
    [SerializeField] private PlayerCameraController _cameraController;
    [SerializeField] private PlayerWeaponController _weaponController;
    [SerializeField] private PlayerMeleeAttacker _meleeAttacker;
    [SerializeField] private PlayerInteractor _interactor;

    [Header("UI References")]
    [SerializeField] private GameObject _panelRoot;
    [SerializeField] private TMP_Text _activeSlotText;
    [SerializeField] private TMP_Text _emptyText;
    [SerializeField] private Button _closeButton;
    [SerializeField] private ScrollRect _scrollRect;
    [SerializeField] private Transform _slotsContent;
    [SerializeField] private WeaponLockerSlotButton _slotButtonPrefab;

    public event Action<bool> LockerOpenChanged;

    private readonly StringBuilder _sb = new StringBuilder(48);
    private readonly List<WeaponLockerSlotButton> _spawnedButtons = new List<WeaponLockerSlotButton>(16);

    private WeaponLockerStorage _activeStorage;
    private bool _isOpen;
    private int _openedFrame = -1;

    public bool IsOpen => _isOpen;

    private void Awake()
    {
        _panelRoot.SetActive(false);
        _isOpen = false;
    }

    private void OnEnable()
    {
        _closeButton.onClick.AddListener(Close);
    }

    private void Update()
    {
        if (!_isOpen || Time.frameCount == _openedFrame)
        {
            return;
        }

        if (Keyboard.current != null &&
            (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.eKey.wasPressedThisFrame))
        {
            Close();
        }
    }

    private void OnDisable()
    {
        _closeButton.onClick.RemoveListener(Close);

        if (_activeStorage != null)
        {
            _activeStorage.ContentsChanged -= RefreshView;
        }

        if (_isOpen)
        {
            _isOpen = false;
            Time.timeScale = 1f;
        }
    }

    public void Open(WeaponLockerStorage storage)
    {
        if (_activeStorage != null)
        {
            _activeStorage.ContentsChanged -= RefreshView;
        }

        _activeStorage = storage;
        _activeStorage.ContentsChanged += RefreshView;

        _isOpen = true;
        _openedFrame = Time.frameCount;
        _panelRoot.SetActive(true);
        Time.timeScale = 0f;

        SetPlayerUiBlocked(true);
        RefreshView();

        if (_scrollRect != null)
        {
            _scrollRect.verticalNormalizedPosition = 1f;
        }

        LockerOpenChanged?.Invoke(true);
    }

    public void Close()
    {
        if (!_isOpen)
        {
            return;
        }

        if (_activeStorage != null)
        {
            _activeStorage.ContentsChanged -= RefreshView;
            _activeStorage = null;
        }

        _isOpen = false;
        _panelRoot.SetActive(false);
        Time.timeScale = 1f;

        SetPlayerUiBlocked(false);
        LockerOpenChanged?.Invoke(false);
    }

    private void RefreshView()
    {
        UpdateActiveSlotHeader();

        int count = _activeStorage.StoredCount;
        _emptyText.gameObject.SetActive(count == 0);

        while (_spawnedButtons.Count < count)
        {
            WeaponLockerSlotButton button = Instantiate(_slotButtonPrefab, _slotsContent);
            _spawnedButtons.Add(button);
        }

        for (int i = 0; i < _spawnedButtons.Count; i++)
        {
            bool active = i < count;
            _spawnedButtons[i].gameObject.SetActive(active);

            if (active)
            {
                _spawnedButtons[i].Bind(i, _activeStorage.GetEntry(i), HandleSlotClicked);
            }
        }
    }

    private void UpdateActiveSlotHeader()
    {
        _sb.Clear();
        _sb.Append("Слот 2: ");

        if (_weaponController.HasBonusWeapon)
        {
            _sb.Append(_weaponController.BonusWeapon.WeaponName);
            _sb.Append(" (");
            _sb.Append(_weaponController.BonusAmmo);
            _sb.Append(')');
        }
        else
        {
            _sb.Append("Пусто");
        }

        _activeSlotText.SetText(_sb);
    }

    private void HandleSlotClicked(int index)
    {
        if (_activeStorage == null)
        {
            return;
        }

        _activeStorage.TrySwapWithPlayerSlot(index, _weaponController);
    }

    private void SetPlayerUiBlocked(bool isBlocked)
    {
        _cameraController.SetUiBlocked(isBlocked);
        _weaponController.SetUiBlocked(isBlocked);
        _meleeAttacker.SetUiBlocked(isBlocked);
        _interactor.SetUiBlocked(isBlocked);
    }
}
