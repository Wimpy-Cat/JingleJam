using UnityEngine;

public class WeaponLockerStation : MonoBehaviour, IInteractable
{
    [Header("References")]
    [SerializeField] private WeaponLockerStorage _storage;
    [SerializeField] private WeaponLockerUi _lockerUi;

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
    }
}
