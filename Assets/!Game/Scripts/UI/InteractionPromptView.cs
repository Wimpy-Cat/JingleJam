using TMPro;
using UnityEngine;

public class InteractionPromptView : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerInteractor _interactor;
    [SerializeField] private TMP_Text _promptText;

    private void OnEnable()
    {
        _interactor.PromptChanged += HandlePromptChanged;
        HandlePromptChanged(string.Empty);
    }

    private void OnDisable()
    {
        _interactor.PromptChanged -= HandlePromptChanged;
    }

    private void HandlePromptChanged(string prompt)
    {
        bool hasPrompt = !string.IsNullOrEmpty(prompt);
        _promptText.gameObject.SetActive(hasPrompt);

        if (hasPrompt)
        {
            _promptText.SetText(prompt);
        }
    }
}
