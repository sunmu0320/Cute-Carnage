using UnityEngine;
using UnityEngine.Serialization;

[RequireComponent(typeof(PlayerGatherController), typeof(PlayerStructureWork))]
public class PlayerInteractor : MonoBehaviour
{
    [Header("Interaction")]
    [SerializeField, Tooltip("How far the player can reach to interact.")]
    float interactionRadius = 2f;

    [SerializeField, Min(0.1f), Tooltip("Maximum horizontal distance from a structure target before its action panel closes.")]
    float structurePanelStayOpenRadius = 4f;

    [SerializeField, Tooltip("Only colliders on these layers are checked for interaction.")]
    LayerMask interactableLayerMask = ~0;

    [SerializeField, Tooltip("Press this key to interact with the nearest valid target.")]
    KeyCode interactionKey = KeyCode.E;

    [SerializeField, Tooltip("Shared resource inventory used by interactables (fences, nodes, towers, chests).")]
    ResourceManager resourceManager;

    [FormerlySerializedAs("worldPromptUI")]
    [SerializeField, Tooltip("Optional shared interaction prompt UI that follows the current target.")]
    InteractionPromptUI interactionPromptUI;

    [SerializeField, Tooltip("Shared structure action panel opened by structure slots.")]
    StructureActionPanelUI structureActionPanelUI;

    [SerializeField, Tooltip("Max colliders scanned each frame by NonAlloc overlap.")]
    int overlapBufferSize = 32;

    [Header("Gather Animation")]
    [SerializeField, Tooltip("Animator used to trigger gather animations. Auto-found in children if left empty.")]
    Animator playerAnimator;
    [SerializeField, Tooltip("Optional movement script to lock while gathering.")]
    PlayerMovement playerMovement;

    [Header("Gather Timing")]
    [SerializeField, Min(0)] float moveCancelGrace = .3f;
    [SerializeField, Min(0)] float cancelledBarDuration = 3f;
    float gatherStartedAt;
    PlayerHealth health;
    [SerializeField, Tooltip("Reusable progress bar UI prefab shown while gathering a resource.")]
    WorldGatherBar worldGatherBarPrefab;
    [SerializeField, Tooltip("Screen Space Overlay canvas RectTransform used to convert gather bar screen positions.")]
    RectTransform gatherOverlayCanvasRect;
    [SerializeField, Tooltip("Container under the overlay canvas where the temporary gather progress bar is instantiated.")]
    RectTransform gatherProgressUIRoot;

    [Header("Debug")]
    [SerializeField, Tooltip("Log blocked interaction attempts to the Console.")]
    bool logRepairState = true;

    IInteractable currentInteractable;
    PlayerGatherController gathering;
    PlayerStructureWork structures;
    PlayerWorkSession work;
    Collider[] overlapBuffer;

    public IInteractable CurrentInteractable => currentInteractable;
    public ResourceManager ResourceManager => resourceManager;

    public bool IsStructurePanelOpen => structureActionPanelUI != null && structureActionPanelUI.IsOpen;
    public bool IsAnyPanelOpen => IsStructurePanelOpen || (HomeBasePanelUI.Instance != null && HomeBasePanelUI.Instance.IsOpen)
        || (RemoveConfirmUI.Instance != null && RemoveConfirmUI.Instance.IsOpen);

    public void CloseStructureActionPanel()
    {
        if (structureActionPanelUI != null)
            structureActionPanelUI.Close();
    }

    public void OpenStructureActionPanel(TowerSlot towerSlot)
    {
        if (structureActionPanelUI != null)
        {
            structureActionPanelUI.Open(towerSlot, this);
            if (structureActionPanelUI.IsOpen && interactionPromptUI != null)
                interactionPromptUI.Hide();
        }
    }

    public void OpenStructureActionPanel(FenceSlot fenceSlot)
    {
        if (structureActionPanelUI != null)
        {
            structureActionPanelUI.Open(fenceSlot, this);
            if (structureActionPanelUI.IsOpen && interactionPromptUI != null)
                interactionPromptUI.Hide();
        }
    }

    // Night: E on a damaged fence/tower hammers the repair right away (no panel). The slot's prompt already says
    // whether the repair is affordable; repair costs are paid when work starts.
    public void StartNightRepair(Component slot, System.Func<bool> repair)
    {
        if (slot is IInteractable target && target.GetInteractionPromptData(this).canAfford)
            StartStructureWork(slot, true, repair);
    }

    public bool IsInteractableInRange(IInteractable target)
    {
        if (target == null)
            return false;

        Vector3 playerPosition = transform.position;
        Vector3 targetPosition = target.GetInteractPosition();
        playerPosition.y = 0f;
        targetPosition.y = 0f;

        return (targetPosition - playerPosition).sqrMagnitude
            <= structurePanelStayOpenRadius * structurePanelStayOpenRadius;
    }

    public bool IsBusy => work != null && work.IsBusy;
    public bool IsGathering => work != null && work.IsGathering;
    internal bool IsGatheringNode(ResourceNode node) => IsGathering && gathering.CurrentNode == node;

    internal Animator WorkAnimator => playerAnimator;

    internal void OnGatherHit(AnimationClip clip, int stateHash, int cycle)
    {
        if (IsBusy && gathering != null)
            gathering.OnGatherHit(clip, stateHash, cycle);
    }

    public bool TryStartGather(ResourceNode node)
    {
        if (!isActiveAndEnabled || IsBusy || !gathering || (health && health.IsDead) ||
            !gathering.TryStart(this, work, node)) return false;
        gatherStartedAt = Time.time;
        return true;
    }

    void InterruptGather()
    {
        if (!IsGathering) return;
        // Animation events arrive after Update. Commit an already signalled hit,
        // but never advance a timer just because an interruption arrived.
        if (gathering.HasPendingHit) work.Tick();
        if (!IsGathering) return;
        var node = gathering.CurrentNode;
        work.Cancel(true);
        work.Progress.KeepAfterCancel(node, cancelledBarDuration);
    }

    void CheckGatherMovement(float horizontal, float vertical)
    {
        if (Time.time - gatherStartedAt >= moveCancelGrace &&
            horizontal * horizontal + vertical * vertical > .01f)
            InterruptGather();
    }

    public bool StartStructureWork(Component slot, bool isRepair, System.Func<bool> finish)
    {
        return isActiveAndEnabled && !IsBusy && structures != null &&
            structures.TryStart(work, slot, isRepair, finish);
    }

    /// <summary>Hammers on open ground; finish makes the thing on the last hit and returns it.</summary>
    public bool StartSiteWork(BuildFX.Volume cover, System.Func<Transform> finish)
    {
        return isActiveAndEnabled && !IsBusy && structures != null && structures.TryStartSite(work, cover, finish);
    }

    void Awake()
    {
        if (playerAnimator == null)
            playerAnimator = GetComponentInChildren<Animator>();
        if (playerMovement == null)
            playerMovement = GetComponent<PlayerMovement>();
        gathering = GetComponent<PlayerGatherController>();
        health = GetComponent<PlayerHealth>();
        if (health) health.Hit += InterruptGather;
        structures = GetComponent<PlayerStructureWork>();
        work = new PlayerWorkSession(playerMovement, playerAnimator,
            new GatherProgressPresenter(worldGatherBarPrefab, gatherOverlayCanvasRect, gatherProgressUIRoot));
        BindResourceManagerFromActiveScene();
        if (interactionPromptUI == null)
            interactionPromptUI = FindFirstObjectByType<InteractionPromptUI>();

        if (overlapBufferSize < 4)
            overlapBufferSize = 4;
        overlapBuffer = new Collider[overlapBufferSize];
    }

    void OnDisable()
    {
        // PauseMenuUI disables input while time is frozen. Keep the current job for resume.
        bool gameEnded = GameManager.Instance != null &&
            (GameManager.Instance.IsGameOver || GameManager.Instance.IsVictory);
        if (gameObject.activeInHierarchy && Time.timeScale == 0f && !gameEnded)
            return;
        work?.Cancel(!gameEnded);
        work?.Progress.Hide();
        if (structures != null)
            structures.ShowRepairPreview(null, false);
        if (interactionPromptUI != null)
            interactionPromptUI.Hide();
    }

    void OnDestroy()
    {
        if (health) health.Hit -= InterruptGather;
        work?.Dispose();
    }

    void OnEnable()
    {
        if (resourceManager == null)
            BindResourceManagerFromActiveScene();
    }

    void Start()
    {
        BindResourceManagerFromActiveScene();
    }

    void BindResourceManagerFromActiveScene()
    {
        ResourceManager found = ResourceManager.ResolveForRunStateTransfer();
        if (found != null)
        {
            resourceManager = found;
        }
    }

    void Update()
    {
        if (Time.timeScale <= 0f) return;
        if (IsBusy)
        {
            if (interactionPromptUI != null)
                interactionPromptUI.Hide();
            if (IsGathering)
                CheckGatherMovement(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            if (IsBusy) work.Tick();
            return;
        }

        if (BuildModeController.IsActive) // E and prompts are off while placing or carrying
        {
            currentInteractable = null;
            work.Progress.UpdatePreview(null);
            RefreshPrompt();
            return;
        }

        currentInteractable = FindNearestInteractable();
        // The gauge follows the [E] prompt range, not the shorter gather reach.
        var nearby = currentInteractable as ResourceNode;
        if (nearby && IsAnyPanelOpen) nearby = null;
        work.Progress.UpdatePreview(nearby);

        if (logRepairState
            && Input.GetKeyDown(interactionKey)
            && currentInteractable == null)
        {
            Debug.Log("[PlayerInteractor] No interactable in range.", this);
        }

        RefreshPrompt();
        HandleInteractInput();
    }

    IInteractable FindNearestInteractable()
    {
        int hitCount = Physics.OverlapSphereNonAlloc(
            transform.position,
            interactionRadius,
            overlapBuffer,
            interactableLayerMask);

        IInteractable nearestInteractable = null;
        float nearestDistanceSqr = float.MaxValue;

        for (int i = 0; i < hitCount; i++)
        {
            Collider candidateCollider = overlapBuffer[i];
            if (candidateCollider == null)
                continue;

            IInteractable candidateInteractable = ResolveInteractable(candidateCollider);

            if (candidateInteractable == null)
                continue;

            if (!candidateInteractable.CanInteract(this))
                continue;

            float distanceSqr = (candidateInteractable.GetInteractPosition() - transform.position).sqrMagnitude;
            if (distanceSqr < nearestDistanceSqr)
            {
                nearestDistanceSqr = distanceSqr;
                nearestInteractable = candidateInteractable;
            }
        }

        return nearestInteractable;
    }

    void RefreshPrompt()
    {
        if (interactionPromptUI == null)
            return;

        if (IsAnyPanelOpen)
        {
            interactionPromptUI.Hide();
            structures?.ShowRepairPreview(null, false);
            return;
        }

        bool shouldHide = currentInteractable == null;
        InteractablePromptData promptData = default;

        if (!shouldHide)
        {
            promptData = currentInteractable.GetInteractionPromptData(this);
            shouldHide = string.IsNullOrWhiteSpace(promptData.actionText);
        }

        if (shouldHide)
            interactionPromptUI.Hide();
        else
            interactionPromptUI.Show(currentInteractable, promptData);

        structures?.ShowRepairPreview(!shouldHide && promptData.isRepair ? currentInteractable as Component : null, promptData.canAfford);
    }

    void HandleInteractInput()
    {
        if (!Input.GetKeyDown(interactionKey))
            return;

        // While a structure or home base panel is open, E is its Upgrade hotkey - don't re-open it.
        if (IsAnyPanelOpen)
            return;

        if (currentInteractable == null)
            return;

        if (!currentInteractable.CanInteract(this))
            return;

        if (currentInteractable is ResourceNode node)
        {
            TryStartGather(node);
            return;
        }

        currentInteractable.Interact(this);
    }

    IInteractable ResolveInteractable(Collider candidateCollider)
    {
        // Prioritize ResourceNode in parent hierarchy or on the collider itself.
        ResourceNode parentNode = candidateCollider.GetComponentInParent<ResourceNode>();
        if (parentNode != null)
            return parentNode;

        // First, try the same object as the collider.
        IInteractable interactable = candidateCollider.GetComponent<IInteractable>();
        if (interactable != null)
            return interactable;

        // If the collider is on a child, try parents as a fallback.
        return candidateCollider.GetComponentInParent<IInteractable>();
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, interactionRadius);
    }
}
