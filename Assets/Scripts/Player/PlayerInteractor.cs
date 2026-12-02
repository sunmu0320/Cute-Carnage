using System.Collections;
using UnityEngine;
using UnityEngine.Serialization;

public class PlayerInteractor : MonoBehaviour
{
    const string IsGatheringParameter = "IsGathering";
    const string GatherTypeParameter = "GatherType";
    const int GatherTypeNone = 0;
    const int GatherTypePickup = 1;
    const int GatherTypeLogging = 2;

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

    [SerializeField, Tooltip("Night-only repair panel opened for damaged towers.")]
    NightRepairPanelUI nightRepairPanelUI;

    [SerializeField, Tooltip("Max colliders scanned each frame by NonAlloc overlap.")]
    int overlapBufferSize = 32;

    [Header("Gather Animation")]
    [SerializeField, Tooltip("Animator used to trigger gather animations. Auto-found in children if left empty.")]
    Animator playerAnimator;
    [SerializeField, Tooltip("Optional movement script to lock while gathering.")]
    PlayerMovement playerMovement;

    [Header("Gather Timing")]
    [SerializeField, Tooltip("Time in seconds required to finish gathering a resource node.")]
    float gatherDurationSeconds = 3f;
    [SerializeField, Tooltip("Temporary gather bar UI prefab shown while gathering a resource.")]
    WorldGatherBar worldGatherBarPrefab;
    [SerializeField, Tooltip("Screen Space Overlay canvas RectTransform used to convert gather bar screen positions.")]
    RectTransform gatherOverlayCanvasRect;
    [SerializeField, Tooltip("Container under the overlay canvas where the temporary gather progress bar is instantiated.")]
    RectTransform gatherProgressUIRoot;

    [Header("Tree Chopping (Logging nodes)")]
    [SerializeField, Min(1), Tooltip("Axe hits needed to fell a tree (one per AnimationEvent_ChopHit in the logging clip). Axe upgrades lower this later.")]
    int chopsToFell = 3;
    [SerializeField, Tooltip("If no axe-contact event arrives for this long (clip missing its event), a hit is counted anyway so gathering can't hang.")]
    float chopFallbackSeconds = 2.5f;
    [SerializeField, Tooltip("Height (m) above the tree base where the axe meets the trunk.")]
    float chopHeight = 0.9f;
    [SerializeField, Tooltip("Tree tilt (degrees) on a normal chop / on the last chop.")]
    Vector2 chopWobbleAngle = new Vector2(3f, 6f);
    [SerializeField] AudioClip[] chopSounds;
    [SerializeField, Range(0f, 1f)] float chopVolume = 0.7f;
    [SerializeField] AudioClip[] treeFallSounds;
    [SerializeField, Range(0f, 1f)] float treeFallVolume = 0.9f;

    [Header("Scrap Rummaging (Scrap nodes)")]
    [SerializeField, Min(1), Tooltip("Rummage pulls ('clanks') needed to collect a scrap pile. Scrap tool upgrades lower this later.")]
    int scrapPullsToCollect = 5;
    [SerializeField, Min(0.1f), Tooltip("Seconds between pulls (fixed, so upgrades only change the count).")]
    float scrapPullInterval = 0.6f;
    [SerializeField] AudioClip[] scrapPullSounds;
    [SerializeField, Range(0f, 1f)] float scrapPullVolume = 0.7f;
    [SerializeField] AudioClip[] scrapCollectSounds;
    [SerializeField, Range(0f, 1f)] float scrapCollectVolume = 0.9f;

    [Header("Debug")]
    [SerializeField, Tooltip("Log blocked interaction attempts to the Console.")]
    bool logRepairState = true;

    IInteractable currentInteractable;
    bool isGathering;
    bool isChopping;
    int pendingChopHits;
    WorldGatherBar activeGatherBar;
    Collider[] overlapBuffer;

    public IInteractable CurrentInteractable => currentInteractable;
    public ResourceManager ResourceManager => resourceManager;

    public void OpenStructureActionPanel(TowerSlot towerSlot)
    {
        if (nightRepairPanelUI != null)
            nightRepairPanelUI.Close();

        if (structureActionPanelUI != null)
        {
            structureActionPanelUI.Open(towerSlot, this);
            if (structureActionPanelUI.IsOpen && interactionPromptUI != null)
                interactionPromptUI.Hide();
        }
    }

    public void OpenStructureActionPanel(FenceSlot fenceSlot)
    {
        if (nightRepairPanelUI != null)
            nightRepairPanelUI.Close();

        if (structureActionPanelUI != null)
        {
            structureActionPanelUI.Open(fenceSlot, this);
            if (structureActionPanelUI.IsOpen && interactionPromptUI != null)
                interactionPromptUI.Hide();
        }
    }

    public void OpenNightRepairPanel(TowerSlot towerSlot)
    {
        if (structureActionPanelUI != null)
            structureActionPanelUI.Close();

        if (nightRepairPanelUI != null)
        {
            nightRepairPanelUI.Open(towerSlot, this);
            if (nightRepairPanelUI.IsOpen && interactionPromptUI != null)
                interactionPromptUI.Hide();
        }
    }

    public void OpenNightRepairPanel(FenceSlot fenceSlot)
    {
        if (structureActionPanelUI != null)
            structureActionPanelUI.Close();

        if (nightRepairPanelUI != null)
        {
            nightRepairPanelUI.Open(fenceSlot, this);
            if (nightRepairPanelUI.IsOpen && interactionPromptUI != null)
                interactionPromptUI.Hide();
        }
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

    void Awake()
    {
        if (playerAnimator == null)
            playerAnimator = GetComponentInChildren<Animator>();
        if (playerMovement == null)
            playerMovement = GetComponent<PlayerMovement>();
        BindResourceManagerFromActiveScene();
        if (interactionPromptUI == null)
            interactionPromptUI = FindObjectOfType<InteractionPromptUI>();

        if (overlapBufferSize < 4)
            overlapBufferSize = 4;
        overlapBuffer = new Collider[overlapBufferSize];
    }

    void OnEnable()
    {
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
        RefreshCurrentInteractable();

        if (logRepairState
            && Input.GetKeyDown(interactionKey)
            && currentInteractable == null)
        {
            Debug.Log("[PlayerInteractor] No interactable in range.", this);
        }

        RefreshPrompt();
        HandleInteractInput();
    }

    /// <summary>Called by PlayerChopEventRelay when the axe meets the trunk in the logging clip.</summary>
    public void OnChopHit()
    {
        if (isChopping)
            pendingChopHits++;
    }

    bool StillGathering(ResourceNode resourceNode)
    {
        if (resourceNode == null || !resourceNode.CanInteract(this))
            return false;

        Vector3 pPos = transform.position;
        Vector3 nPos = resourceNode.transform.position;
        pPos.y = 0f;
        nPos.y = 0f;
        return Vector3.Distance(pPos, nPos) <= resourceNode.GatherDistance + 0.5f;
    }

    // Trees: each axe-contact event is one chop (shake + chips/leaves/dust); the last one fells the tree.
    IEnumerator ChopTree(ResourceNode tree)
    {
        isGathering = true;
        isChopping = true;
        pendingChopHits = 0;
        BeginGatherState(tree);
        CreateGatherBar(tree);
        if (activeGatherBar != null)
            activeGatherBar.SetProgress(0f);

        SimpleShake wobble = tree.GetComponentInChildren<SimpleShake>();
        Renderer treeRenderer = tree.GetComponentInChildren<Renderer>();
        Collider trunk = wobble != null ? wobble.GetComponent<Collider>() : null;

        int hits = 0;
        float sinceLastHit = 0f;
        while (hits < chopsToFell)
        {
            if (!StillGathering(tree))
            {
                EndGatherState();
                yield break;
            }

            sinceLastHit += Time.deltaTime;
            if (sinceLastHit >= chopFallbackSeconds)
                pendingChopHits++;

            while (pendingChopHits > 0 && hits < chopsToFell)
            {
                pendingChopHits--;
                hits++;
                sinceLastHit = 0f;
                if (activeGatherBar != null)
                    activeGatherBar.SetProgress((float)hits / chopsToFell);

                Vector3 basePos = tree.transform.position;
                Vector3 toPlayer = transform.position - basePos;
                toPlayer.y = 0f;
                Vector3 aimFrom = basePos + toPlayer + Vector3.up * chopHeight;
                Vector3 impact = trunk != null ? trunk.ClosestPoint(aimFrom) : basePos + Vector3.up * chopHeight;
                impact.y = basePos.y + chopHeight;

                bool last = hits >= chopsToFell;
                if (wobble != null && !last)
                    wobble.Wobble(-toPlayer, chopWobbleAngle.x, 0.6f);
                TreeChopFX.PlayChop(impact, toPlayer,
                    treeRenderer != null ? treeRenderer.bounds : new Bounds(basePos, Vector3.one),
                    tree.DropsLeaves, tree.LeafColor);
                SfxPlayer.Play(chopSounds, impact, chopVolume);
            }

            yield return null;
        }

        if (tree.CanInteract(this))
        {
            Vector3 fallDirection = tree.transform.position - transform.position;
            TreeChopFX.PlayFall(tree, fallDirection, treeFallSounds, treeFallVolume);
            tree.Interact(this);
        }

        EndGatherState();
    }

    // Scrap: a pull every scrapPullInterval (bits/sparks/dust + pile jolt); the last pull pops the pile away.
    IEnumerator RummageScrap(ResourceNode pile)
    {
        isGathering = true;
        BeginGatherState(pile);
        CreateGatherBar(pile);
        if (activeGatherBar != null)
            activeGatherBar.SetProgress(0f);

        SimpleShake shake = pile.GetComponentInChildren<SimpleShake>();
        int pulls = 0;
        float timer = 0f;
        while (pulls < scrapPullsToCollect)
        {
            if (!StillGathering(pile))
            {
                EndGatherState();
                yield break;
            }

            timer += Time.deltaTime;
            if (timer >= scrapPullInterval)
            {
                timer -= scrapPullInterval;
                pulls++;
                if (activeGatherBar != null)
                    activeGatherBar.SetProgress((float)pulls / scrapPullsToCollect);

                Bounds bounds = ScrapFX.BoundsOf(pile);
                if (shake != null && pulls < scrapPullsToCollect)
                    shake.Shake(0.2f, 0.06f);
                ScrapFX.PlayPull(bounds, transform.position - bounds.center);
                SfxPlayer.Play(scrapPullSounds, bounds.center, scrapPullVolume);
            }

            yield return null;
        }

        if (pile.CanInteract(this))
        {
            ScrapFX.PlayCollect(pile, scrapCollectSounds, scrapCollectVolume);
            pile.Interact(this);
        }

        EndGatherState();
    }

    IEnumerator GatherResourceOverTime(ResourceNode resourceNode)
    {
        isGathering = true;
        BeginGatherState(resourceNode);
        CreateGatherBar(resourceNode);

        SimpleShake shake = resourceNode.GetComponentInChildren<SimpleShake>();
        float shakeTimer = 0f;

        float elapsed = 0f;
        while (elapsed < gatherDurationSeconds)
        {
            if (!StillGathering(resourceNode))
            {
                EndGatherState();
                yield break;
            }

            elapsed += Time.deltaTime;
            float progress = gatherDurationSeconds > 0f ? elapsed / gatherDurationSeconds : 1f;
            if (activeGatherBar != null)
                activeGatherBar.SetProgress(progress);

            shakeTimer -= Time.deltaTime;
            if (shake != null && shakeTimer <= 0f)
            {
                shake.Shake(0.1f, 0.05f);
                shakeTimer = 0.15f;
            }


            yield return null;
        }
        

        if (resourceNode != null && resourceNode.CanInteract(this))
            resourceNode.Interact(this);

        EndGatherState();
    }

    void CreateGatherBar(ResourceNode resourceNode)
    {
        CleanupGatherBar();

        if (worldGatherBarPrefab == null || resourceNode == null)
            return;

        if (gatherOverlayCanvasRect == null || gatherProgressUIRoot == null)
        {
            Debug.LogWarning("[PlayerInteractor] Gather bar UI references are missing. Assign overlay canvas and GatherProgressUIRoot.", this);
            return;
        }

        Transform anchor = resourceNode.GatherBarAnchor != null ? resourceNode.GatherBarAnchor : resourceNode.transform;
        activeGatherBar = Instantiate(worldGatherBarPrefab, gatherProgressUIRoot);
        if (activeGatherBar == null)
            return;

        activeGatherBar.Initialize(gatherOverlayCanvasRect, anchor);
        activeGatherBar.SetProgress(0f);
        activeGatherBar.Show();
    }

    void CleanupGatherBar()
    {
        if (activeGatherBar == null)
            return;

        Destroy(activeGatherBar.gameObject);
        activeGatherBar = null;
    }

    void BeginGatherState(ResourceNode resourceNode)
    {
        if (playerMovement != null)
            playerMovement.SetMovementLocked(true);

        if (playerAnimator == null)
            return;

        int gatherType = GatherTypeNone;
        if (resourceNode != null)
        {
            gatherType = resourceNode.GatherAnimationType == GatherAnimationType.Logging
                ? GatherTypeLogging
                : GatherTypePickup;
        }

        playerAnimator.SetInteger(GatherTypeParameter, gatherType);
        playerAnimator.SetBool(IsGatheringParameter, true);
    }

    void EndGatherState()
    {
        if (playerMovement != null)
            playerMovement.SetMovementLocked(false);

        if (playerAnimator != null)
        {
            playerAnimator.SetBool(IsGatheringParameter, false);
            playerAnimator.SetInteger(GatherTypeParameter, GatherTypeNone);
        }

        CleanupGatherBar();
        isGathering = false;
        isChopping = false;
    }

    void RefreshCurrentInteractable()
    {
        IInteractable nearestInteractable = FindNearestInteractable();
        currentInteractable = nearestInteractable;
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

        if ((structureActionPanelUI != null && structureActionPanelUI.IsOpen)
            || (nightRepairPanelUI != null && nightRepairPanelUI.IsOpen))
        {
            interactionPromptUI.Hide();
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
    }

    void HandleInteractInput()
    {
        if (!Input.GetKeyDown(interactionKey))
            return;

        // While StructureActionPanel is open, E is its Upgrade hotkey - don't re-open it.
        if (structureActionPanelUI != null && structureActionPanelUI.IsOpen)
            return;

        if (currentInteractable == null)
            return;

        if (!currentInteractable.CanInteract(this))
            return;

        ResourceNode resourceNode = currentInteractable as ResourceNode;
        if (resourceNode != null)
        {
            Vector3 playerPos = transform.position;
            Vector3 nodePos = resourceNode.transform.position;
            playerPos.y = 0f;
            nodePos.y = 0f;
            float horizontalDistance = Vector3.Distance(playerPos, nodePos);
            if (horizontalDistance > resourceNode.GatherDistance)
            {
                if (logRepairState)
                {
                    Debug.Log($"[PlayerInteractor] Too far to gather {resourceNode.gameObject.name}. Distance: {horizontalDistance:F2}, GatherDistance: {resourceNode.GatherDistance:F2}");
                }
                return;
            }

            if (!isGathering)
            {
                StartCoroutine(resourceNode.GatherAnimationType == GatherAnimationType.Logging ? ChopTree(resourceNode)
                    : resourceNode.ResourceType == ResourceType.Scrap ? RummageScrap(resourceNode)
                    : GatherResourceOverTime(resourceNode));
            }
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
