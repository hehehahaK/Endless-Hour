using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class InteractionDetector : MonoBehaviour
{
    private InterfaceInteractable interactableInRange = null;
    public GameObject interactionIcon;

    private void OnDisable()
    {
        interactableInRange = null;
        SetPrompt(false);
    }

    private void Start() => SetPrompt(false);

    private void SetPrompt(bool visible)
    {
        if (interactionIcon != null) interactionIcon.SetActive(visible);
    }

    private bool HasTarget()
    {
        return interactableInRange is Behaviour target && target != null &&
               target.isActiveAndEnabled && interactableInRange.CanInteract();
    }

    public void OnInteract(InputAction.CallbackContext context)
    {
        if (!context.performed) return;
        if (HasTarget()) interactableInRange.Interact();
        SetPrompt(HasTarget());
    }

    // Update is called once per frame
    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.TryGetComponent(out InterfaceInteractable interactable) && interactable.CanInteract())
        {
            interactableInRange = interactable;
            SetPrompt(true);
        }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (collision.TryGetComponent(out InterfaceInteractable interactable) && interactable == interactableInRange)
        {
            interactableInRange = null;
            SetPrompt(false);
        }
    }
}
