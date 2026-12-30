using UnityEngine;

[DisallowMultipleComponent]
public class TowerSlot : MonoBehaviour, IPlacedSlot
{
    public const string ArrowTowerTowerId = "ArrowTower";

    [Header("Slot State")]
    [SerializeField]
    private bool hasTower;

    [SerializeField]
    private Transform spawnPoint;

    [SerializeField]
    private Transform interactionAnchor;

    private GameObject currentTower;

    [Header("Tower Data")]
    [SerializeField, Tooltip("Tower type this slot builds. Supplies the prefab and all install/repair costs.")]
    private TowerData startingTowerData;

    [SerializeField]
    private GameObject slotVisualRoot;

    [SerializeField]
    private Transform slotMarker;

    [Header("Tower HP Bar")]
    [SerializeField]
    private WorldGatherBar towerHpBarTemplate;

    [SerializeField]
    private Transform towerHpBarParent;

    [SerializeField]
    private bool keepTowerHpBarAlwaysVisible = true;

    [SerializeField]
    private bool hideTowerHpBarWhenDestroyed = false;

    private PersistentId persistentId;
    private WorldGatherBar spawnedTowerHpBar;
    private bool hasLoggedMissingHpBarTemplate;
    private bool hasLoggedMissingHpBarParent;
    private GameObject cachedTowerObject;
    private ArrowTower cachedArrowTower;
    private bool towerReferenceCacheInitialized;
    private bool towerHpBarCacheValid;
    private bool lastTowerHpBarVisible;
    private float lastTowerHpProgress;

    private const float TowerHpProgressEpsilon = 0.0001f;
    public const float RefundRate = 0.75f;
    private readonly System.Collections.Generic.List<Collider> carriedColliders = new System.Collections.Generic.List<Collider>();

    public bool HasTower => hasTower;
    public bool HasStructure => hasTower;
    /// <summary>Prefab an empty slot installs (used to size the build smoke).</summary>
    public GameObject StartingTowerPrefab => startingTowerData != null ? startingTowerData.TowerPrefab : null;
    /// <summary>Where towers are placed (spawnPoint, or the slot itself).</summary>
    public Transform SpawnOrigin => spawnPoint != null ? spawnPoint : transform;
    /// <summary>What stands here now: the tower, or the empty pad's stand.</summary>
    public GameObject Model => currentTower != null ? currentTower : slotVisualRoot;
    public ArrowTower CurrentTower
    {
        get
        {
            TryGetCurrentTowerComponent(out ArrowTower tower);
            return tower;
        }
    }
    public int WoodBuildCost => startingTowerData != null ? Mathf.Max(0, startingTowerData.InstallWoodCost) : 0;
    public int ScrapBuildCost => startingTowerData != null ? Mathf.Max(0, startingTowerData.InstallScrapCost) : 0;
    public float RepairAmount => RepairAmountPerStep;

    public void SetRepairPreview(float extraHp, bool canAfford)
    {
        if (spawnedTowerHpBar != null && TryGetCurrentTowerComponent(out ArrowTower tower))
            spawnedTowerHpBar.SetRepairPreview(extraHp / Mathf.Max(0.01f, tower.MaxHp), canAfford);
    }

    public float RepairAmountPerStep => ActiveTowerData != null ? Mathf.Max(0f, ActiveTowerData.RepairAmount) : 0f;
    public int WoodRepairCost => ActiveTowerData != null ? Mathf.Max(0, ActiveTowerData.RepairWoodCost) : 0;
    public int ScrapRepairCost => ActiveTowerData != null ? Mathf.Max(0, ActiveTowerData.RepairScrapCost) : 0;
    public string PersistentSlotId => persistentId != null ? persistentId.Id : string.Empty;
    public string PersistentId => PersistentSlotId;

    /// <summary>One-based tier number: the installed tower's tier, or the starting tower type's tier while empty.</summary>
    public int CurrentTierNumber => ActiveTowerData != null ? ActiveTowerData.TierNumber : 1;

    /// <summary>Next tier's data for the installed tower; null while empty or at Max Tier.</summary>
    public TowerData NextTierData => hasTower && ActiveTowerData != null ? ActiveTowerData.NextTower : null;

    /// <summary>Unified Upgrade button cost: install cost while empty, otherwise the installed tier's upgrade cost.</summary>
    public int UpgradeWoodCost => !hasTower ? WoodBuildCost : ActiveTowerData != null ? Mathf.Max(0, ActiveTowerData.UpgradeWoodCost) : 0;
    public int UpgradeScrapCost => !hasTower ? ScrapBuildCost : ActiveTowerData != null ? Mathf.Max(0, ActiveTowerData.UpgradeScrapCost) : 0;

    /// <summary>The built tower's own data once placed, otherwise this slot's starting data. Repair values should track the installed tower.</summary>
    private TowerData ActiveTowerData
    {
        get
        {
            ArrowTower tower = CurrentTower;
            return tower != null && tower.Data != null ? tower.Data : startingTowerData;
        }
    }

    private void Awake()
    {
        CachePersistentId();
        EnsureTowerHpBarBinding();
        RefreshSlotVisualState();
    }

    private void OnValidate()
    {
        CachePersistentId();
        RefreshSlotVisualState();
    }

    private void Update()
    {
        SyncTowerHpToBar();
    }

    private void OnDestroy()
    {
        if (spawnedTowerHpBar != null)
        {
            Destroy(spawnedTowerHpBar.gameObject);
        }
    }

    private void SyncTowerHpToBar()
    {
        if (spawnedTowerHpBar == null)
        {
            return;
        }

        if (!hasTower || currentTower == null)
        {
            if (currentTower == null && towerReferenceCacheInitialized)
                InvalidateTowerReferenceCache();

            ApplyTowerHpBarState(false, 0f);
            return;
        }

        if (TryGetCurrentTowerComponent(out ArrowTower tower))
        {
            if (hideTowerHpBarWhenDestroyed && tower.IsDestroyed)
            {
                ApplyTowerHpBarState(false, 0f);
                return;
            }

            float ratio = tower.MaxHp > 0.01f ? tower.CurrentHp / tower.MaxHp : 0f;
            
            bool isDamaged = tower.CurrentHp < tower.MaxHp - 0.01f;
            bool shouldShow = keepTowerHpBarAlwaysVisible || isDamaged;

            ApplyTowerHpBarState(shouldShow, ratio);
        }
        else
        {
            ApplyTowerHpBarState(false, 0f);
        }
    }

    private void ApplyTowerHpBarState(bool shouldShow, float progress)
    {
        bool visibilityChanged = !towerHpBarCacheValid || lastTowerHpBarVisible != shouldShow;
        if (visibilityChanged)
        {
            if (shouldShow)
                spawnedTowerHpBar.Show();
            else
                spawnedTowerHpBar.HideInstant();
        }

        float clampedProgress = Mathf.Clamp01(progress);
        if (shouldShow
            && (visibilityChanged
                || !towerHpBarCacheValid
                || Mathf.Abs(lastTowerHpProgress - clampedProgress) > TowerHpProgressEpsilon))
        {
            spawnedTowerHpBar.SetProgress(clampedProgress);
        }

        lastTowerHpBarVisible = shouldShow;
        lastTowerHpProgress = shouldShow ? clampedProgress : 0f;
        towerHpBarCacheValid = true;
    }

    private void InvalidateTowerHpBarCache()
    {
        towerHpBarCacheValid = false;
        lastTowerHpProgress = 0f;
    }

    private void InvalidateTowerReferenceCache()
    {
        cachedTowerObject = null;
        cachedArrowTower = null;
        towerReferenceCacheInitialized = false;
        InvalidateTowerHpBarCache();
    }

    private void CachePersistentId()
    {
        if (persistentId != null)
        {
            return;
        }

        persistentId = GetComponent<PersistentId>();
    }

    public Transform GetUIAnchor()
    {
        return interactionAnchor != null ? interactionAnchor : spawnPoint != null ? spawnPoint : transform;
    }

    public Vector3 GetInteractPosition()
    {
        return spawnPoint != null ? spawnPoint.position : transform.position;
    }

    public bool CanInteract(PlayerInteractor interactor)
    {
        if (GameManager.Instance == null)
        {
            return false;
        }

        if (GameManager.Instance.IsDay)
        {
            return true;
        }

        return hasTower
            && TryGetCurrentTowerComponent(out ArrowTower tower)
            && tower.CurrentHp < tower.MaxHp - 0.01f;
    }

    public InteractablePromptData GetInteractionPromptData(PlayerInteractor interactor)
    {
        if (GameManager.Instance != null && !GameManager.Instance.IsDay)
        {
            ArrowTower tower = CurrentTower;
            if (!hasTower || tower == null || tower.CurrentHp >= tower.MaxHp - 0.01f)
            {
                return default;
            }

            ResourceManager nightResourceManager = interactor != null ? interactor.ResourceManager : null;
            bool canAffordRepair = nightResourceManager != null
                && nightResourceManager.HasResource(ResourceType.Wood, WoodRepairCost)
                && nightResourceManager.HasResource(ResourceType.Scrap, ScrapRepairCost);
            return new InteractablePromptData
            {
                actionText = "Press E to repair Tower",
                isRepair = true,
                woodCost = WoodRepairCost,
                scrapCost = ScrapRepairCost,
                canAfford = canAffordRepair
            };
        }

        if (hasTower)
        {
            return InteractablePromptData.CreateSimple("Tower Installed");
        }

        ResourceManager resourceManager = interactor != null ? interactor.ResourceManager : null;
        int wood = WoodBuildCost;
        int scrap = ScrapBuildCost;
        bool canAfford = HasRequiredBuildResources(resourceManager);
        return new InteractablePromptData
        {
            actionText = "Press E to build Tower",
            woodCost = wood,
            scrapCost = scrap,
            canAfford = canAfford
        };
    }

    public void Interact(PlayerInteractor interactor)
    {
        if (interactor == null || GameManager.Instance == null)
        {
            return;
        }

        if (GameManager.Instance.IsDay)
        {
            interactor.OpenStructureActionPanel(this);
        }
        else
        {
            interactor.StartNightRepair(this, () => TryRepairTower(interactor));
        }
    }

    public bool TryBuildTower(PlayerInteractor interactor)
    {
        if (hasTower)
        {
            return false;
        }

        if (startingTowerData == null || startingTowerData.TowerPrefab == null)
        {
            Debug.LogWarning("[TowerSlot] startingTowerData (or its TowerPrefab) is not assigned.", this);
            return false;
        }

        ResourceManager resourceManager = interactor != null ? interactor.ResourceManager : null;
        if (resourceManager == null)
        {
            Debug.LogWarning($"[TowerSlot] slot id='{PersistentId}' cannot build: missing ResourceManager.", this);
            return false;
        }

        int reqWood = WoodBuildCost;
        int reqScrap = ScrapBuildCost;

        if (!HasRequiredBuildResources(resourceManager))
        {
            Debug.Log(
                $"[TowerSlot] Build failed slot id='{PersistentId}'. Need wood={reqWood} scrap={reqScrap}. " +
                $"Current {resourceManager.GetDebugSummary()}",
                this);
            return false;
        }

        if (reqWood > 0 && !resourceManager.TrySpendResource(ResourceType.Wood, reqWood))
        {
            Debug.LogWarning($"[TowerSlot] slot id='{PersistentId}' failed to spend wood={reqWood}.", this);
            return false;
        }

        if (reqScrap > 0 && !resourceManager.TrySpendResource(ResourceType.Scrap, reqScrap))
        {
            if (reqWood > 0)
            {
                resourceManager.AddResource(ResourceType.Wood, reqWood);
            }

            Debug.LogWarning($"[TowerSlot] slot id='{PersistentId}' failed to spend scrap={reqScrap}.", this);
            return false;
        }

        PlaceTowerInternal(ArrowTowerTowerId);
        Debug.Log(
            $"[TowerSlot] Build success slot id='{PersistentId}'. Spent wood={reqWood} scrap={reqScrap}. After {resourceManager.GetDebugSummary()}",
            this);
        return true;
    }

    /// <summary>Unified Upgrade button entry point. Empty: installs T1 (same as TryBuildTower). Installed: spends the
    /// current tier's upgrade cost and swaps in NextTower's prefab, keeping the HP ratio (same as FenceSlot).
    /// (TowerUpgradeConfirmPanel for T1->T2 is still an approved design, not built.)</summary>
    public bool TryUpgradeTower(PlayerInteractor interactor)
    {
        if (!hasTower)
            return TryBuildTower(interactor);

        TowerData next = NextTierData;
        ResourceManager resourceManager = interactor != null ? interactor.ResourceManager : null;
        if (next == null || next.TowerPrefab == null || resourceManager == null || !TryGetCurrentTowerComponent(out ArrowTower tower))
            return false;

        int wood = UpgradeWoodCost;
        int scrap = UpgradeScrapCost;
        if (!resourceManager.HasResource(ResourceType.Wood, wood) || !resourceManager.HasResource(ResourceType.Scrap, scrap))
            return false;
        if (wood > 0 && !resourceManager.TrySpendResource(ResourceType.Wood, wood))
            return false;
        if (scrap > 0 && !resourceManager.TrySpendResource(ResourceType.Scrap, scrap))
        {
            if (wood > 0) resourceManager.AddResource(ResourceType.Wood, wood);
            return false;
        }

        float hpRatio = tower.MaxHp > 0f ? Mathf.Clamp01(tower.CurrentHp / tower.MaxHp) : 1f;
        SpawnTower(next.TowerPrefab);
        if (TryGetCurrentTowerComponent(out ArrowTower upgraded))
            upgraded.SetCurrentHp(upgraded.MaxHp * hpRatio);
        Debug.Log($"[TowerSlot] Upgraded tower in slot id='{PersistentId}' to T{next.TierNumber}.", this);
        return true;
    }

    /// <summary>Walks this slot's tier chain (startingTowerData -> NextTower ...) to the given tier; null if absent.</summary>
    public TowerData TowerDataForTier(int tier)
    {
        for (TowerData d = startingTowerData; d != null; d = d.NextTower)
            if (d.TierNumber == tier) return d;
        return null;
    }

    /// <summary>75% of the install cost plus every upgrade paid so far (repairs not counted), rounded per resource.</summary>
    public void GetRefund(out int wood, out int scrap)
    {
        wood = scrap = 0;
        if (!hasTower) return;
        int spentWood = WoodBuildCost, spentScrap = ScrapBuildCost;
        for (TowerData d = startingTowerData; d != null && d.TierNumber < CurrentTierNumber; d = d.NextTower)
        {
            spentWood += d.UpgradeWoodCost;
            spentScrap += d.UpgradeScrapCost;
        }
        wood = Mathf.RoundToInt(spentWood * RefundRate);
        scrap = Mathf.RoundToInt(spentScrap * RefundRate);
    }

    /// <summary>Moves the slot and the tower on it (the tower is a separate scene object).</summary>
    public void SetPose(Vector3 position, Quaternion rotation)
    {
        transform.SetPositionAndRotation(position, rotation);
        if (currentTower != null)
            currentTower.transform.SetPositionAndRotation(SpawnOrigin.position, SpawnOrigin.rotation);
    }

    /// <summary>While carried, nothing collides with the slot or its tower.</summary>
    public void SetCarried(bool carried)
    {
        if (carried)
        {
            carriedColliders.Clear();
            carriedColliders.AddRange(GetComponentsInChildren<Collider>());
            if (currentTower != null)
                carriedColliders.AddRange(currentTower.GetComponentsInChildren<Collider>());
            carriedColliders.RemoveAll(c => !c.enabled); // a destroyed tower's colliders must stay off
        }
        foreach (Collider c in carriedColliders)
            if (c != null) c.enabled = !carried;
    }

    // Replaces whatever stands on the slot with a fresh instance of prefab (HP bar re-bound to the new tower).
    private void SpawnTower(GameObject prefab)
    {
        if (currentTower != null)
            Destroy(currentTower);
        if (spawnedTowerHpBar != null)
        {
            Destroy(spawnedTowerHpBar.gameObject);
            spawnedTowerHpBar = null;
        }

        Transform origin = spawnPoint != null ? spawnPoint : transform;
        currentTower = Instantiate(prefab, origin.position, origin.rotation);
        InvalidateTowerReferenceCache();
        hasTower = true;
        EnsureTowerHpBarBinding();
        RefreshSlotVisualState();
    }

    public bool TryRepairTower(PlayerInteractor interactor)
    {
        if (!hasTower || interactor == null)
        {
            return false;
        }

        if (!TryGetCurrentTowerComponent(out ArrowTower tower))
        {
            Debug.LogWarning($"[TowerSlot] Repair failed: tower reference is missing. Slot='{name}'.", this);
            return false;
        }

        if (tower.CurrentHp >= tower.MaxHp)
        {
            return false;
        }

        ResourceManager resourceManager = interactor.ResourceManager;
        if (resourceManager == null)
        {
            Debug.LogWarning($"[TowerSlot] Repair failed: ResourceManager is missing. Slot='{name}'.", this);
            return false;
        }

        int requiredWood = WoodRepairCost;
        int requiredScrap = ScrapRepairCost;
        bool canAfford =
            resourceManager.HasResource(ResourceType.Wood, requiredWood) &&
            resourceManager.HasResource(ResourceType.Scrap, requiredScrap);

        if (!canAfford)
        {
            Debug.Log(
                $"[TowerSlot] Repair failed: insufficient resources. Need wood={requiredWood}, scrap={requiredScrap}. " +
                $"Current {resourceManager.GetDebugSummary()}",
                this);
            return false;
        }

        if (requiredWood > 0 && !resourceManager.TrySpendResource(ResourceType.Wood, requiredWood))
        {
            return false;
        }

        if (requiredScrap > 0 && !resourceManager.TrySpendResource(ResourceType.Scrap, requiredScrap))
        {
            if (requiredWood > 0)
            {
                resourceManager.AddResource(ResourceType.Wood, requiredWood);
            }
            return false;
        }

        if (!tower.Repair(RepairAmountPerStep))
        {
            if (requiredWood > 0)
            {
                resourceManager.AddResource(ResourceType.Wood, requiredWood);
            }
            if (requiredScrap > 0)
            {
                resourceManager.AddResource(ResourceType.Scrap, requiredScrap);
            }
            return false;
        }

        Debug.Log(
            $"[TowerSlot] Repair success. Slot='{PersistentId}', HP={tower.CurrentHp:0.##}/{tower.MaxHp:0.##}, " +
            $"spent wood={requiredWood}, scrap={requiredScrap}.",
            this);
        return true;
    }

    /// <summary>Gameplay convenience: places the configured ArrowTower prefab after resources were spent elsewhere.</summary>
    public void PlaceTowerInternal()
    {
        PlaceTowerInternal(ArrowTowerTowerId);
    }

    /// <summary>Spawns the tower without spending resources (runtime restore / internal).</summary>
    public void PlaceTowerInternal(string towerId)
    {
        if (hasTower)
        {
            return;
        }

        GameObject prefab = ResolveTowerPrefab(towerId);
        if (prefab == null)
        {
            Debug.LogWarning($"[TowerSlot] slot id='{PersistentId}' cannot place towerId='{towerId}' (no prefab).", this);
            return;
        }

        Transform origin = spawnPoint != null ? spawnPoint : transform;
        currentTower = Instantiate(prefab, origin.position, origin.rotation);
        InvalidateTowerReferenceCache();
        hasTower = true;
        EnsureTowerHpBarBinding();
        RefreshSlotVisualState();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log($"[TowerSlot] PlaceTowerInternal slot id='{PersistentId}' towerId='{towerId}' placed '{currentTower.name}'.", this);
#endif
    }

    /// <summary>Restores this slot directly to the given occupied/empty state and HP, bypassing resource costs
    /// (day-checkpoint restore).</summary>
    public void RestoreTowerInternal(bool hasTowerSnapshot, int tier, float hp)
    {
        if (!hasTowerSnapshot)
        {
            if (currentTower != null)
            {
                currentTower.SetActive(false); // Destroy waits for the end of the frame
                Destroy(currentTower);
            }

            currentTower = null;
            hasTower = false;
            InvalidateTowerReferenceCache();
            RefreshSlotVisualState();
            return;
        }

        TowerData data = TowerDataForTier(tier) ?? startingTowerData;
        if (!hasTower || currentTower == null || CurrentTower == null || CurrentTower.Data != data)
        {
            if (data != null && data.TowerPrefab != null)
                SpawnTower(data.TowerPrefab);
        }

        if (TryGetCurrentTowerComponent(out ArrowTower tower))
        {
            tower.SetCurrentHp(hp);
        }
    }

    private GameObject ResolveTowerPrefab(string towerId)
    {
        if (string.IsNullOrWhiteSpace(towerId) || towerId == ArrowTowerTowerId)
        {
            return startingTowerData != null ? startingTowerData.TowerPrefab : null;
        }

        Debug.LogWarning($"[TowerSlot] slot id='{PersistentId}' unsupported towerId='{towerId}'.", this);
        return null;
    }

    private bool HasRequiredBuildResources(ResourceManager resourceManager)
    {
        if (resourceManager == null)
        {
            return false;
        }

        int requiredWood = WoodBuildCost;
        int requiredScrap = ScrapBuildCost;
        return resourceManager.HasResource(ResourceType.Wood, requiredWood) &&
               resourceManager.HasResource(ResourceType.Scrap, requiredScrap);
    }

    private void RefreshSlotVisualState()
    {
        if (slotVisualRoot != null)
        {
            slotVisualRoot.SetActive(!hasTower);
        }

        if (slotMarker != null)
        {
            slotMarker.gameObject.SetActive(!hasTower);
        }
    }

    private bool TryGetCurrentTowerComponent(out ArrowTower tower)
    {
        tower = null;
        if (currentTower == null)
        {
            if (towerReferenceCacheInitialized)
                InvalidateTowerReferenceCache();

            return false;
        }

        if (!towerReferenceCacheInitialized || cachedTowerObject != currentTower)
        {
            cachedTowerObject = currentTower;
            cachedArrowTower = currentTower.GetComponentInChildren<ArrowTower>(true);
            towerReferenceCacheInitialized = true;
            InvalidateTowerHpBarCache();
        }

        tower = cachedArrowTower;
        return tower != null;
    }

    private void EnsureTowerHpBarBinding()
    {
        if (!TryGetCurrentTowerComponent(out ArrowTower tower))
        {
            return;
        }

        if (towerHpBarTemplate == null)
        {
            if (!hasLoggedMissingHpBarTemplate)
            {
                hasLoggedMissingHpBarTemplate = true;
                Debug.LogWarning($"[TowerSlot] slot id='{PersistentId}' missing Tower HP bar template. Assign 'towerHpBarTemplate'.", this);
            }
            return;
        }

        if (spawnedTowerHpBar == null)
        {
            Transform parent = towerHpBarParent != null ? towerHpBarParent : towerHpBarTemplate.transform.parent;
            if (parent == null)
            {
                Canvas fallbackCanvas = FindFirstObjectByType<Canvas>(FindObjectsInactive.Exclude);
                if (fallbackCanvas != null)
                {
                    parent = fallbackCanvas.transform;
                }
            }

            if (parent == null)
            {
                if (!hasLoggedMissingHpBarParent)
                {
                    hasLoggedMissingHpBarParent = true;
                    Debug.LogWarning(
                        $"[TowerSlot] slot id='{PersistentId}' has no HP bar parent/canvas. Assign 'towerHpBarParent' or place template under a Canvas.",
                        this);
                }
                return;
            }

            spawnedTowerHpBar = Instantiate(towerHpBarTemplate, parent);
            spawnedTowerHpBar.name = $"{towerHpBarTemplate.name}_{PersistentId}_TowerHp";

            RectTransform overlayRect = parent as RectTransform;
            if (overlayRect == null)
            {
                Debug.LogWarning(
                    $"[TowerSlot] HP bar parent must be a RectTransform. Slot id='{PersistentId}'.",
                    this);
                Destroy(spawnedTowerHpBar.gameObject);
                spawnedTowerHpBar = null;
                return;
            }

            spawnedTowerHpBar.Initialize(overlayRect, tower.HpAnchorTransform);
            InvalidateTowerHpBarCache();
        }
    }
}
