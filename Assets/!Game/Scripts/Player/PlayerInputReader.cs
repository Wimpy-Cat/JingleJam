using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInputReader : MonoBehaviour
{
    [Header("Input Actions")]
    [SerializeField] private InputActionReference _moveAction;
    [SerializeField] private InputActionReference _lookAction;
    [SerializeField] private InputActionReference _jumpAction;
    [SerializeField] private InputActionReference _slideAction;
    [SerializeField] private InputActionReference _attackAction;

    public event Action JumpPressed;
    public event Action SlidePressed;
    public event Action SlideReleased;
    public event Action AttackPressed;

    private Vector2 _moveInput;
    private Vector2 _lookInput;
    private bool _isSlideHeld;
    private bool _isAttackHeld;

    public Vector2 MoveInput => _moveInput;
    public Vector2 LookInput => _lookInput;
    public bool IsSlideHeld => _isSlideHeld;
    public bool IsAttackHeld => _isAttackHeld;

    private void OnEnable()
    {
        _moveAction.action.Enable();
        _moveAction.action.performed += HandleMovePerformed;
        _moveAction.action.canceled += HandleMoveCanceled;

        _lookAction.action.Enable();
        _lookAction.action.performed += HandleLookPerformed;
        _lookAction.action.canceled += HandleLookCanceled;

        _jumpAction.action.Enable();
        _jumpAction.action.performed += HandleJumpPerformed;

        _slideAction.action.Enable();
        _slideAction.action.performed += HandleSlidePerformed;
        _slideAction.action.canceled += HandleSlideCanceled;

        _attackAction.action.Enable();
        _attackAction.action.performed += HandleAttackPerformed;
        _attackAction.action.canceled += HandleAttackCanceled;
    }

    private void OnDisable()
    {
        _moveAction.action.performed -= HandleMovePerformed;
        _moveAction.action.canceled -= HandleMoveCanceled;

        _lookAction.action.performed -= HandleLookPerformed;
        _lookAction.action.canceled -= HandleLookCanceled;

        _jumpAction.action.performed -= HandleJumpPerformed;

        _slideAction.action.performed -= HandleSlidePerformed;
        _slideAction.action.canceled -= HandleSlideCanceled;

        _attackAction.action.performed -= HandleAttackPerformed;
        _attackAction.action.canceled -= HandleAttackCanceled;
    }

    private void HandleMovePerformed(InputAction.CallbackContext context)
    {
        _moveInput = context.ReadValue<Vector2>();
    }

    private void HandleMoveCanceled(InputAction.CallbackContext context)
    {
        _moveInput = Vector2.zero;
    }

    private void HandleLookPerformed(InputAction.CallbackContext context)
    {
        _lookInput = context.ReadValue<Vector2>();
    }

    private void HandleLookCanceled(InputAction.CallbackContext context)
    {
        _lookInput = Vector2.zero;
    }

    private void HandleJumpPerformed(InputAction.CallbackContext context)
    {
        JumpPressed?.Invoke();
    }

    private void HandleSlidePerformed(InputAction.CallbackContext context)
    {
        _isSlideHeld = true;
        SlidePressed?.Invoke();
    }

    private void HandleSlideCanceled(InputAction.CallbackContext context)
    {
        _isSlideHeld = false;
        SlideReleased?.Invoke();
    }

    private void HandleAttackPerformed(InputAction.CallbackContext context)
    {
        _isAttackHeld = true;
        AttackPressed?.Invoke();
    }

    private void HandleAttackCanceled(InputAction.CallbackContext context)
    {
        _isAttackHeld = false;
    }
}
