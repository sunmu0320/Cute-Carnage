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

    [SerializeField, Tooltip("Max colliders scanned each frame by NonAlloc overlap.")]
    int overlapBufferSize = 32;

    [Header("Gather Animation")]
    [SerializeField, Tooltip("Animator used to trigger gather animations. Auto-found in children if left empty.")]
    Animator playerAnimator;
    [SerializeField, Tooltip("Optional movement script to lock while gathering.")]
    PlayerMovement playerMovement;

    [Header("Gather Timing")]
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

    [Header("Food Pickup (Food nodes)")]
    [SerializeField, Min(1), Tooltip("Rattles needed to pick up a food can. Upgrades could lower this later.")]
    int foodPullsToCollect = 2;
    [SerializeField, Min(0.1f), Tooltip("Seconds between rattles.")]
    float foodPullInterval = 0.5f;
    [SerializeField, Tooltip("Can tilt (degrees) on each rattle.")]
    float foodWobbleAngle = 10f;
    [SerializeField] AudioClip[] foodPullSounds;
    [SerializeField, Range(0f, 1f)] float foodPullVolume = 0.6f;
    [SerializeField] AudioClip[] foodCollectSounds;
    [SerializeField, Range(0f, 1f)] float foodCollectVolume = 0.8f;

    [Header("Building (Fence/Tower install, upgrade, repair)")]
    [SerializeField, Min(0.1f), Tooltip("Seconds to install/upgrade a fence. Hammer hits are spread evenly over this time.")]
    float fenceBuildSeconds = 2f;
    [SerializeField, Min(1), Tooltip("Hammer hits to install/upgrade a fence. Hammer upgrades can lower this later.")]
    int fenceBuildHits = 3;
    [SerializeField, Min(0.1f), Tooltip("Seconds to install/upgrade a tower.")]
    float towerBuildSeconds = 3f;
    [SerializeField, Min(1), Tooltip("Hammer hits to install/upgrade a tower.")]
    int towerBuildHits = 4;
    [SerializeField, Min(0.1f), Tooltip("Seconds to repair a fence or tower (day panel and night repair). HP fills gradually over this time.")]
    float repairSeconds = 3f;
    [SerializeField, Min(1), Tooltip("Hammer sounds during a repair (repairs have no per-hit smoke bursts, just steady smoke).")]
    int repairHits = 4;
    [SerializeField, Tooltip("Height (m) above the slot where the progress bar floats.")]
    float buildBarHeight = 2.2f;    [SerializeField] AudioClip[] hammerSounds;
    [SerializeField, Range(0f, 1f)] float hammerVolume = 0.7f;
    [SerializeField] AudioClip[] buildCompleteSounds;
    [SerializeField, Range(0f, 1f)] float buildCompleteVolume = 0.9f;

    [Header("Debug")]
    [SerializeField, Tooltip("Log blocked interaction attempts to the Console.")]
    bool logRepairState = true;

    IInteractable currentInteractable;
    bool isGathering;
    bool isChopping;
    int pendingChopHits;
    WorldGatherBar activeGatherBar;
    Transform buildBarAnchor;
    Collider[] overlapBuffer;

    public IInteractable CurrentInteractable => currentInteractable;
    public ResourceManager ResourceManager => resourceManager;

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
    // whether the repair is affordable; resources are spent by repair() on the last hit.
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

    // Scrap and food: a pull every interval (scrap: bits/sparks/dust + pile jolt; food: the can tips + a little dust);
    // the last pull pops the pile away / makes the can jump and vanish.
    IEnumerator RummageNode(ResourceNode pile)
    {
        bool food = pile.ResourceType == ResourceType.Food;
        int pullsNeeded = food ? foodPullsToCollect : scrapPullsToCollect;
        float interval = food ? foodPullInterval : scrapPullInterval;

        isGathering = true;
        BeginGatherState(pile);
        CreateGatherBar(pile);
        if (activeGatherBar != null)
            activeGatherBar.SetProgress(0f);

        SimpleShake shake = pile.GetComponentInChildren<SimpleShake>();
        int pulls = 0;
        float timer = 0f;
        while (pulls < pullsNeeded)
        {
            if (!StillGathering(pile))
            {
                EndGatherState();
                yield break;
            }

            timer += Time.deltaTime;
            if (timer >= interval)
            {
                timer -= interval;
                pulls++;
                if (activeGatherBar != null)
                    activeGatherBar.SetProgress((float)pulls / pullsNeeded);

                Bounds bounds = ScrapFX.BoundsOf(pile);
                Vector3 toPlayer = transform.position - bounds.center;
                bool last = pulls >= pullsNeeded;
                if (food)
                {
                    if (shake != null && !last)
                        shake.Wobble(Random.insideUnitSphere, foodWobbleAngle, 0.4f);
                    FoodFX.PlayPull(bounds);
                    SfxPlayer.Play(foodPullSounds, bounds.center, foodPullVolume);
                }
                else
                {
                    if (shake != null && !last)
                        shake.Shake(0.2f, 0.06f);
                    ScrapFX.PlayPull(bounds, toPlayer);
                    SfxPlayer.Play(scrapPullSounds, bounds.center, scrapPullVolume);
                }
            }

            yield return null;
        }

        if (pile.CanInteract(this))
        {
            if (food)
                FoodFX.PlayCollect(pile, foodCollectSounds, foodCollectVolume);
            else
                ScrapFX.PlayCollect(pile, scrapCollectSounds, scrapCollectVolume);
            pile.Interact(this);
        }

        EndGatherState();
    }

    /// <summary>
    /// Hammers on a fence/tower slot (install, upgrade or repair): movement locked facing the slot, a progress bar,
    /// evenly spaced hammer hits with sparks/smoke, then <paramref name="finish"/> runs the real action (which spends
    /// the resources) on the last hit. Repairs instead pay up front and fill HP over the repair time (steady smoke,
    /// one burst at the end). Cancelled if the phase changes or the player is disabled (builds spend nothing;
    /// a cancelled repair keeps the HP healed so far).
    /// Returns false if already busy.
    /// </summary>
    public bool StartStructureWork(Component slot, bool isRepair, System.Func<bool> finish)
    {
        if (isGathering || slot == null || finish == null || !isActiveAndEnabled)
            return false;
        StartCoroutine(HammerStructure(slot, isRepair, finish));
        return true;
    }

    IEnumerator HammerStructure(Component slot, bool isRepair, System.Func<bool> finish)
    {
        bool tower = slot is TowerSlot;
        float seconds = isRepair ? repairSeconds : tower ? towerBuildSeconds : fenceBuildSeconds;
        int hitsNeeded = isRepair ? repairHits : tower ? towerBuildHits : fenceBuildHits;
        float interval = seconds / hitsNeeded;
        GameManager gm = GameManager.Instance;
        GameManager.GamePhase startPhase = gm != null ? gm.CurrentPhase : default;

        isGathering = true;
        repairPreviewSlot = null; // the work below owns the slot's preview; the prompt re-applies it afterwards
        BeginGatherState(slot.transform.position - transform.position, GatherTypeLogging);
        buildBarAnchor = new GameObject("BuildBarAnchor").transform;
        buildBarAnchor.position = slot.transform.position + Vector3.up * buildBarHeight;
        CreateGatherBar(buildBarAnchor);

        Component existing = tower ? ((TowerSlot)slot).CurrentTower : ((FenceSlot)slot).CurrentFence;
        BuildFX.Volume cover = SmokeVolume(slot, tower, isRepair, existing);

        // Repair: pay and heal up front through the normal repair call, then roll HP back and hand the healed
        // amount out over the repair time, so the HP bar fills while hammering.
        float healLeft = 0f;
        if (isRepair)
        {
            float before = StructureHp(existing);
            if (!finish())
            {
                EndGatherState();
                yield break;
            }
            healLeft = StructureHp(existing) - before;
            SetStructureHp(existing, before);
        }
        // Fixed speed (one full repair per repairSeconds); a nearly-full structure just finishes sooner.
        float healTotal = healLeft;
        float healPerSecond = Mathf.Max(SlotRepairAmount(slot), healTotal) / seconds;

        int hits = 0;
        float timer = 0f;
        while (isRepair ? healLeft > 0f && existing != null : hits < hitsNeeded)
        {
            if (slot == null || !isActiveAndEnabled || (gm != null && gm.CurrentPhase != startPhase))
            {
                if (isRepair)
                    SetSlotRepairPreview(slot, 0f, false);
                EndGatherState();
                yield break;
            }

            BuildFX.Tick(cover, Time.deltaTime); // decorative: keeps the cloud boiling only while hammering
            if (healLeft > 0f && existing != null)
            {
                float step = Mathf.Min(healLeft, healPerSecond * Time.deltaTime);
                healLeft -= step;
                SetStructureHp(existing, StructureHp(existing) + step);
                SetSlotRepairPreview(slot, healLeft, true); // goal line stays put while HP grows into it
            }
            timer += Time.deltaTime;
            if (timer >= interval)
            {
                timer -= interval;
                hits++;
                if (activeGatherBar != null && !isRepair)
                    activeGatherBar.SetProgress((float)hits / hitsNeeded);
                if (hits < hitsNeeded) // the last hit's effects come with the finish burst below
                {
                    if (!isRepair) // repair smoke stays steady; only the finish bursts
                        BuildFX.PlayHit(cover, existing != null ? existing.transform : null);
                    SfxPlayer.Play(hammerSounds, cover.Center, hammerVolume);
                }
            }

            if (isRepair && activeGatherBar != null)
                activeGatherBar.SetProgress(healTotal > 0f ? 1f - healLeft / healTotal : 1f);
            yield return null;
        }

        if (isRepair && existing != null)
            SetStructureHp(existing, StructureHp(existing) + healLeft); // frame-time rounding leftovers
        if (isRepair)
            SetSlotRepairPreview(slot, 0f, false);

        if (isRepair || finish())
        {
            Component built = isRepair ? null
                : tower ? ((TowerSlot)slot).CurrentTower
                : ((FenceSlot)slot).CurrentFence;
            BuildFX.PlayFinish(cover, built != null ? built.transform : null);
            SfxPlayer.Play(buildCompleteSounds, cover.Center, buildCompleteVolume);
        }

        EndGatherState();
    }

    static float StructureHp(Component s) =>
        s is FenceSegment f ? f.CurrentHp : s is ArrowTower t ? t.CurrentHp : 0f;

    static void SetStructureHp(Component s, float hp)
    {
        if (s is FenceSegment f) f.SetCurrentHp(hp);
        else if (s is ArrowTower t) t.SetCurrentHp(hp);
    }

    // Smoke volume fitted to what stands (or will stand) on the slot: the prefab being built/upgraded to and the
    // current structure, at the slot's spawn point and facing - so it follows each slot's size, direction and height.
    BuildFX.Volume SmokeVolume(Component slot, bool tower, bool isRepair, Component existing)
    {
        GameObject next = null;
        Transform origin;
        if (tower)
        {
            TowerSlot t = (TowerSlot)slot;
            origin = t.SpawnOrigin;
            if (!isRepair)
                next = existing == null ? t.StartingTowerPrefab : t.NextTierData != null ? t.NextTierData.TowerPrefab : null;
        }
        else
        {
            FenceSlot f = (FenceSlot)slot;
            origin = f.SpawnPoint;
            if (!isRepair && f.NextTierData != null)
                next = f.NextTierData.FencePrefab;
        }
        BuildFX.Volume v = BuildFX.Measure(origin, next, existing != null ? existing.gameObject : null);
        v.isTower = tower;
        return v;
    }

    void CreateGatherBar(ResourceNode resourceNode)
    {
        if (resourceNode != null)
            CreateGatherBar(resourceNode.GatherBarAnchor != null ? resourceNode.GatherBarAnchor : resourceNode.transform);
    }

    void CreateGatherBar(Transform anchor)
    {
        CleanupGatherBar();

        if (worldGatherBarPrefab == null || anchor == null)
            return;

        if (gatherOverlayCanvasRect == null || gatherProgressUIRoot == null)
        {
            Debug.LogWarning("[PlayerInteractor] Gather bar UI references are missing. Assign overlay canvas and GatherProgressUIRoot.", this);
            return;
        }

        activeGatherBar = Instantiate(worldGatherBarPrefab, gatherProgressUIRoot);
        if (activeGatherBar == null)
            return;

        activeGatherBar.Initialize(gatherOverlayCanvasRect, anchor);
        activeGatherBar.SetProgress(0f);
        activeGatherBar.Show();
    }

    void CleanupGatherBar()
    {
        if (buildBarAnchor != null)
        {
            Destroy(buildBarAnchor.gameObject);
            buildBarAnchor = null;
        }

        if (activeGatherBar == null)
            return;

        Destroy(activeGatherBar.gameObject);
        activeGatherBar = null;
    }

    void BeginGatherState(ResourceNode resourceNode)
    {
        int gatherType = GatherTypeNone;
        if (resourceNode != null)
        {
            gatherType = resourceNode.GatherAnimationType == GatherAnimationType.Logging
                ? GatherTypeLogging
                : GatherTypePickup;
        }
        BeginGatherState(
            resourceNode != null ? resourceNode.transform.position - transform.position : Vector3.zero, gatherType);
    }

    // Hammering reuses the logging swing (GatherTypeLogging) until a real hammer clip exists.
    void BeginGatherState(Vector3 face, int gatherType)
    {
        if (playerMovement != null)
            playerMovement.SetMovementLocked(true, face);

        if (playerAnimator == null)
            return;

        playerAnimator.SetInteger(GatherTypeParameter, gatherType);
        playerAnimator.SetBool(IsGatheringParameter, true);
    }

    void EndGatherState()
    {
        // When GameManager disabled us (GameOver) it also locked movement - don't undo that lock.
        if (playerMovement != null && enabled)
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

        if (isGathering)
        {
            interactionPromptUI.Hide(); // a repair in progress drives its own preview
            return;
        }

        if (structureActionPanelUI != null && structureActionPanelUI.IsOpen)
        {
            interactionPromptUI.Hide();
            ShowRepairPreview(null, false);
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

        ShowRepairPreview(!shouldHide && promptData.isRepair ? currentInteractable as Component : null, promptData.canAfford);
    }

    Component repairPreviewSlot;
    bool repairPreviewCanAfford;

    // Repair preview on the night-repair target's HP bar; only touches the bars when the target/affordability changes.
    void ShowRepairPreview(Component slot, bool canAfford)
    {
        if (slot == repairPreviewSlot && canAfford == repairPreviewCanAfford)
            return;
        SetSlotRepairPreview(repairPreviewSlot, 0f, false);
        SetSlotRepairPreview(slot, SlotRepairAmount(slot), canAfford);
        repairPreviewSlot = slot;
        repairPreviewCanAfford = canAfford;
    }

    static float SlotRepairAmount(Component slot) =>
        slot is FenceSlot f ? f.RepairAmount : slot is TowerSlot t ? t.RepairAmount : 0f;

    static void SetSlotRepairPreview(Component slot, float extraHp, bool canAfford)
    {
        if (slot is FenceSlot f) f.SetRepairPreview(extraHp, canAfford);
        else if (slot is TowerSlot t) t.SetRepairPreview(extraHp, canAfford);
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
                    : RummageNode(resourceNode));
            }
            return;
        }

        if (!isGathering) // no panels while hammering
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
