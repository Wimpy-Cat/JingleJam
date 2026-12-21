using System;
using UnityEngine;

public class PlayerInteractor : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerInputReader _inputReader;
    [SerializeField] private Transform _cameraTransform;
    [SerializeField] private GameObject _playerRoot;

    [Header("Detection")]
    [SerializeField] private float _interactDistance = 3.8f;
    [SerializeField] private float _interactRadius = 0.35f;
    [SerializeField] private LayerMask _interactMask = ~0;

    public event Action<string> PromptChanged;

    private readonly RaycastHit[] _hitBuffer = new RaycastHit[16];

    private IInteractable _currentInteractable;
    private string _lastPrompt = string.Empty;
    private bool _isUiBlocked;

    private void OnEnable()
    {
        _inputReader.InteractPressed += HandleInteractPressed;
    }

    private void Update()
    {
        if (_isUiBlocked)
        {
            SetPrompt(string.Empty);
            _currentInteractable = null;
            return;
        }

        ScanForInteractable();
    }

    private void OnDisable()
    {
        _inputReader.InteractPressed -= HandleInteractPressed;
    }

    public void SetUiBlocked(bool isBlocked)
    {
        _isUiBlocked = isBlocked;
    }

    private void ScanForInteractable()
    {
        Vector3 origin = _cameraTransform.position;
        Vector3 direction = _cameraTransform.forward;

        int hitCount = Physics.SphereCastNonAlloc(
            origin,
            _interactRadius,
            direction,
            _hitBuffer,
            _interactDistance,
            _interactMask,
            QueryTriggerInteraction.Collide);

        IInteractable found = FindClosestInteractable(hitCount);
        _currentInteractable = found;

        if (found != null && found.CanInteract(_playerRoot))
        {
            SetPrompt(found.GetPromptText());
        }
        else
        {
            SetPrompt(string.Empty);
        }
    }

    private IInteractable FindClosestInteractable(int hitCount)
    {
        IInteractable best = null;
        float bestDistance = float.MaxValue;

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit = _hitBuffer[i];
            if (hit.collider.gameObject == _playerRoot)
            {
                continue;
            }

            IInteractable interactable = hit.collider.GetComponentInParent<IInteractable>();
            if (interactable != null && interactable.CanInteract(_playerRoot) && hit.distance < bestDistance)
            {
                bestDistance = hit.distance;
                best = interactable;
            }
        }

        return best;
    }

    private void HandleInteractPressed()
    {
        if (_isUiBlocked || Cursor.lockState != CursorLockMode.Locked)
        {
            return;
        }

        if (_currentInteractable != null && _currentInteractable.CanInteract(_playerRoot))
        {
            _currentInteractable.Interact(_playerRoot);
        }
    }

    private void SetPrompt(string nextPrompt)
    {
        if (_lastPrompt == nextPrompt)
        {
            return;
        }

        _lastPrompt = nextPrompt;
        PromptChanged?.Invoke(_lastPrompt);
    }
}
