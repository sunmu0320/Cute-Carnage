using UnityEngine;

/// <summary>E next to the home base (day only) opens the base panel. Sits on its own trigger on the Interactable layer.</summary>
[RequireComponent(typeof(Collider))]
public class HomeBaseInteractable : BaseInteractable
{
    private Collider zone;

    private void Awake() => zone = GetComponent<Collider>();

    /// <summary>Horizontal distance from the player to the edge of the zone.</summary>
    public float DistanceTo(Vector3 position)
    {
        Vector3 offset = zone.ClosestPoint(position) - position;
        offset.y = 0f;
        return offset.magnitude;
    }

    public override bool CanInteract(PlayerInteractor interactor) =>
        base.CanInteract(interactor) && GameManager.Instance != null && GameManager.Instance.IsDay;

    public override InteractablePromptData GetInteractionPromptData(PlayerInteractor interactor) =>
        InteractablePromptData.CreateSimple("Press E to open Home Base");

    protected override bool OnInteract(PlayerInteractor interactor)
    {
        if (HomeBasePanelUI.Instance == null) return false;
        HomeBasePanelUI.Instance.Open(this, interactor);
        return true;
    }
}
