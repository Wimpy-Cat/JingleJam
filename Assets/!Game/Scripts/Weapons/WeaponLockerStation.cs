using UnityEngine;

public class WeaponLockerStation : MonoBehaviour, IInteractable
{
    [Header("References")]
    [SerializeField] private WeaponLockerStorage _storage;
    [SerializeField] private WeaponLockerUi _lockerUi;
    [SerializeField] private WeaponCabinetAnimator _cabinetAnimator;

    private bool _isDoorOpen;

    private void Update()
    {
        if (!_isDoorOpen || _lockerUi.IsOpen)
        {
            return;
        }

        _isDoorOpen = false;
        _cabinetAnimator.Close();
    }

    public bool CanInteract(GameObject interactor)
    {
        return !_lockerUi.IsOpen;
    }

    public string GetPromptText()
    {
        return "[E] Оружейный шкафчик";
    }

    public void Interact(GameObject interactor)
    {
        _lockerUi.Open(_storage);
        _isDoorOpen = true;
        _cabinetAnimator.Open();
    }
}
