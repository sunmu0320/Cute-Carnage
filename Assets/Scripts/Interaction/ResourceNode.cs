using UnityEngine;

public class ResourceNode : BaseInteractable
{
    private const string DefaultPromptAnchorName = "UIAnchor";
    private const string ExplicitPromptUIAnchorSourceLabel = "Prompt UI Anchor";
    private const string ChildPromptUIAnchorSourceLabel = "child UIAnchor";

    [Header("Resource Node")]
    [SerializeField, Tooltip("Type of resource this node provides.")]
    ResourceType resourceType = ResourceType.Wood;

    [SerializeField, Tooltip("Amount granted when gathered.")]
    int amount = 1;

    [SerializeField, Min(0), Tooltip("0 uses the resource default (Wood 6, Scrap 10, Food 4). Set a positive value to override it for this node.")]
    int maxDurability;

    int remaining = -1;
    bool collected;

    public int MaxDurability => maxDurability > 0 ? maxDurability : resourceType switch
    {
        ResourceType.Wood => 6,
        ResourceType.Scrap => 10,
        ResourceType.Food => 4,
        _ => throw new System.ArgumentOutOfRangeException(nameof(resourceType))
    };
    public int CurrentDurability => remaining < 0 ? MaxDurability : remaining;
    public float GatherProgress => 1f - (float)CurrentDurability / MaxDurability;

    [SerializeField, Tooltip("Animation style this node should use for gathering.")]
    GatherAnimationType gatherAnimationType = GatherAnimationType.Pickup;

    [SerializeField, Tooltip("Optional anchor where the world gather bar appears.")]
    Transform gatherBarAnchor;

    [SerializeField, Tooltip("Optional anchor where the screen-space [E] prompt follows. Auto-finds child named UIAnchor when empty.")]
    Transform promptUIAnchor;

    [SerializeField, Tooltip("Max distance the player can be to gather this node.")]
    float gatherDistance = 1.0f;

    [Header("Tree Effects (Logging only)")]
    [SerializeField, Tooltip("Leaves fall from the crown on each chop and burst out when the tree lands.")]
    bool dropsLeaves = true;

    [SerializeField, Tooltip("Base color of the falling leaves (each leaf varies its brightness).")]
    Color leafColor = new Color(0.36f, 0.62f, 0.22f);

    public ResourceType ResourceType => resourceType;
    public GatherAnimationType GatherAnimationType => gatherAnimationType;
    public bool DropsLeaves => dropsLeaves;
    public Color LeafColor => leafColor;
    public Transform GatherBarAnchor => gatherBarAnchor;
    public float GatherDistance => gatherDistance;

    /// <summary>Scene-instance ID used to schedule regrowth.</summary>
    public string PersistentNodeId
    {
        get
        {
            PersistentId persistentId = GetComponent<PersistentId>();
            return persistentId != null ? persistentId.Id : null;
        }
    }

    private void Awake()
    {
        AutoAssignAnchorsIfMissing();
    }

    private void OnEnable()
    {
        // Temporarily hiding a partially gathered node must not heal it.
        if (collected)
            RestoreDurability();
    }

    public void RestoreDurability() => RestoreDurability(MaxDurability);

    internal void RestoreDurability(int value)
    {
        remaining = value > 0 ? Mathf.Min(value, MaxDurability) : MaxDurability;
        collected = false;
        ResetUsage();
    }

    public bool TryApplyWork(PlayerInteractor interactor, int power)
    {
        if (power <= 0 || CurrentDurability == 0 || interactor == null ||
            interactor.ResourceManager == null || !CanInteract(interactor))
            return false;

        remaining = Mathf.Max(0, CurrentDurability - power);
        return true;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        AutoAssignAnchorsIfMissing();
    }
#endif

    public override Transform GetUIAnchor()
    {
        if (promptUIAnchor != null)
        {
            LogUIAnchorResolution(ExplicitPromptUIAnchorSourceLabel, promptUIAnchor);
            return promptUIAnchor;
        }

        if (TryFindPromptUIAnchor(out Transform childAnchor))
        {
            promptUIAnchor = childAnchor;
            LogUIAnchorResolution(ChildPromptUIAnchorSourceLabel, promptUIAnchor);
            return promptUIAnchor;
        }

        Transform fallbackAnchor = ResolveBaseUIAnchor(out string sourceLabel);
        LogUIAnchorResolution(sourceLabel, fallbackAnchor);
        return fallbackAnchor;
    }

    public override InteractablePromptData GetInteractionPromptData(PlayerInteractor interactor)
    {
        return InteractablePromptData.CreateSimple("Press E to Gather");
    }

    public override bool CanInteract(PlayerInteractor interactor)
    {
        return isActiveAndEnabled && !collected && amount > 0
            && base.CanInteract(interactor)
            && GameManager.Instance != null
            && (GameManager.Instance.IsDay ||
                (GameManager.Instance.CurrentPhase == GameManager.GamePhase.Night &&
                 interactor != null && interactor.IsGatheringNode(this)));
    }

    private void AutoAssignAnchorsIfMissing()
    {
        if (promptUIAnchor == null)
            TryFindPromptUIAnchor(out promptUIAnchor);
    }

    private bool TryFindPromptUIAnchor(out Transform anchor)
    {
        Transform[] childTransforms = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < childTransforms.Length; i++)
        {
            Transform candidate = childTransforms[i];
            if (candidate == null || candidate == transform)
                continue;

            if (candidate.name == DefaultPromptAnchorName)
            {
                anchor = candidate;
                return true;
            }
        }

        anchor = null;
        return false;
    }

    protected override bool OnInteract(PlayerInteractor interactor)
    {
        if (CurrentDurability != 0 || collected)
            return false;

        ResourceManager resourceManager = interactor != null ? interactor.ResourceManager : null;
        if (resourceManager == null)
        {
            Debug.LogWarning($"[{nameof(ResourceNode)}] No {nameof(ResourceManager)} found on {nameof(PlayerInteractor)} for {gameObject.name}.");
            return false;
        }

        collected = true;
        resourceManager.AddResource(resourceType, amount);
        int newTotal = resourceManager.GetAmount(resourceType);
        ResourcePickupFX.Play(resourceType, amount, transform.position + Vector3.up * 0.6f, interactor.transform);

        Debug.Log($"[ResourceNode] {gameObject.name} gathered {amount} {resourceType}. New total: {newTotal}");

        if (string.IsNullOrEmpty(PersistentNodeId))
        {
            Debug.LogWarning($"[{nameof(ResourceNode)}] {gameObject.name} has no PersistentId; cannot schedule regrowth.", this);
            gameObject.SetActive(false);
            return true;
        }

        GameManager.Instance.DepleteResourceNode(this);
        return true;
    }
}
