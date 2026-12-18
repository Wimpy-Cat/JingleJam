using UnityEngine;

public interface IInteractable
{
    bool CanInteract(GameObject interactor);
    string GetPromptText();
    void Interact(GameObject interactor);
}
