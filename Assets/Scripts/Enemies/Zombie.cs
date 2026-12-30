using UnityEngine;
using UnityEngine.SceneManagement;

public class Zombie : MonoBehaviour
{
    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int AttackHash = Animator.StringToHash("Attack");
    private static readonly int DieHash = Animator.StringToHash("Die");
    private static readonly int WalkSpeedMulHash = Animator.StringToHash("WalkSpeedMul");
    private static readonly int EmergeStateHash = Animator.StringToHash("Emerge");
    private static readonly int ScreamStateHash = Animator.StringToHash("Scream");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private const float AttackRangeTolerance = 0.01f;

    /// <summary>Prototype: zombies not yet dead (OnEnable increments; Die(), or OnDestroy without a death, decrements).</summary>
    public static int AliveZombieCount { get; private set; }

    /// <summary>Fires once per real death (Die()). Destroy without dying (retry cleanup, scene unload) does not fire it.</summary>
    public static event System.Action<Zombie> Died;

    private static readonly Vector2 GroanGapSeconds = new Vector2(3f, 7f);
    private static float nextGroanTime;
    private static float nextDeathSoundTime;

    private static readonly System.Collections.Generic.List<Zombie> active = new System.Collections.Generic.List<Zombie>();

    /// <summary>Enabled zombies, so callers avoid FindObjectsByType. Includes dead ones still playing their
    /// death animation; filter with IsDead.</summary>
    public static System.Collections.Generic.IReadOnlyList<Zombie> Active => active;

    [Header("Data (optional)")]
    [SerializeField] private ZombieData zombieData;

    [Header("Animation")]
    [SerializeField] private Animator animator;

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 2f;
    [SerializeField] private float attackRange = 1.4f;
    [SerializeField, Min(0.05f), Tooltip("Personal space for ZombieCrowd spacing (× bodyScale). Capsule is 0.32.")]
    private float crowdRadius = 0.4f;

    [Header("Attack")]
    [SerializeField] private float attackDamage = 8f;
    [SerializeField] private float fenceDamageMultiplier = 1f;
    [SerializeField] private float attackInterval = 1f;

    [Header("Targeting")]
    [SerializeField] private float targetRefreshInterval = 1f;

    [SerializeField] private float forwardDetectRange = 1.6f;
    [SerializeField] private float forwardDetectRadius = 0.6f;
    [SerializeField] private float forwardDetectStartOffset = 0.2f;
    [SerializeField] private LayerMask forwardDetectMask = ~0;
    [SerializeField] private string[] baseCoreNameCandidates = { "BaseCore", "Base Core", "Core", "HomeBase", "Base" };
    [SerializeField] private bool enableFrontTargetDebugLogs = false;

    [Header("Debug Gizmos")]
    [SerializeField] private bool drawDetectGizmoAlways = false;
    [SerializeField] private Color detectGizmoColor = new Color(0.2f, 1f, 0.4f, 0.8f);
    [SerializeField] private Color attackRangeGizmoColor = new Color(1f, 0.4f, 0.3f, 0.6f);

    [Header("Health (Prototype)")]
    [SerializeField] private float maxHp = 30f;
    [SerializeField] private KeyCode debugDamageKey = KeyCode.K;
    [SerializeField] private float debugDamageAmount = 10f;
    [SerializeField, Min(0f)] private float deathDestroyDelay = 5f;

    [Header("Hit Flash")]
    [Tooltip("Drawn over every renderer for hitFlashSeconds when damaged (empty = no flash); its Base Color alpha is the flash strength.")]
    [SerializeField] private Material hitFlashMaterial;
    [SerializeField, Min(0f)] private float hitFlashSeconds = 0.1f;

    [Header("Knockback")]
    [Tooltip("Metres a hit pushes the zombie (× ZombieData.knockbackMultiplier); it can't move or attack meanwhile.")]
    [SerializeField, Min(0f)] private float knockbackDistance = 0.3f;
    [SerializeField, Min(0.01f)] private float knockbackSeconds = 0.15f;
    private Vector3 knockbackVelocity;
    private float knockbackTimer;
    [Tooltip("Seconds a killed zombie slides while falling; the distance is killPushDistance on WeaponData / TowerData.")]
    [SerializeField, Min(0.05f)] private float killPushSeconds = 0.25f;
    private Vector3 killPushVelocity; // starting speed; eases to 0 over killPushSeconds
    private float killPushTimer;

    [Header("Hit Reaction")]
    [Tooltip("Total upper-body tilt (degrees, split over spine/chest/neck/head) toward where the hit pushes.")]
    [SerializeField, Range(0f, 60f)] private float hitLeanAngle = 20f;
    [Tooltip("Seconds from the hit until the upper body is back upright.")]
    [SerializeField, Min(0.05f)] private float hitLeanSeconds = 0.5f;
    private Transform[] leanBones;
    private Vector3 leanAxis;
    private float leanTimer;

    private enum TargetKind
    {
        None,
        Fence,
        Tower,
        Player,
        BaseCore
    }

    private Renderer[] flashRenderers;
    private Material[][] originalMaterials;
    private Material[][] flashMaterials;

    private TargetKind currentTargetKind;
    private FenceSegment currentTargetFence;
    private ArrowTower currentTargetTower;
    private PlayerHealth currentTargetPlayer;
    private BaseCore currentTargetBaseCore;
    private Transform currentTargetTransform;
    private Collider currentTargetCollider;
    private bool hasDetectedCombatTarget;
    private Transform cachedBaseCoreTransform;
    private readonly Collider[] forwardHitBuffer = new Collider[64];
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private bool hasWarnedForwardHitBufferSaturated;
#endif

    private float attackTimer;
    private float targetRefreshTimer;
    private TargetKind pendingAttackKind;
    private FenceSegment pendingAttackFence;
    private ArrowTower pendingAttackTower;
    private PlayerHealth pendingAttackPlayer;
    private BaseCore pendingAttackBaseCore;
    private Collider pendingAttackCollider;
    private bool attackHitAvailable;

    [Header("Emerge (ground intro)")]
    [SerializeField, Min(0.1f), Tooltip("No moving/attacking for this long: Getting Up + Scream at their state speeds.")]
    private float emergeDuration = 4.5f;
    [SerializeField, Min(0f), Tooltip("Starts this far under the ground...")]
    private float emergeSinkDepth = 0.6f;
    [SerializeField, Min(0.05f), Tooltip("...and rises to the surface over this many seconds.")]
    private float emergeRiseSeconds = 1.2f;

    private float currentHp;
    private bool hasDied;
    private bool isFrozen;
    private float emergeTimer;
    private float emergeBaseY;
    private bool emergeScreamed;
    private string lastFrontTargetLogKey;

    // Cached from ZombieData
    private ZombieType zombieType;
    private ZombieTargetPreference targetPreference;
    private RuntimeAnimatorController animatorController;

    public float CurrentHp => currentHp;
    public float MaxHp => maxHp;
    public bool IsDead => currentHp <= 0f;

    public float CrowdRadius => crowdRadius * transform.localScale.x;

    /// <summary>Attacking, emerging or frozen: ZombieCrowd never pushes this one, walkers yield around it.</summary>
    public bool IsCrowdAnchored { get; private set; }

    /// <summary>+1/-1, fixed per zombie: which way it slides around a blocking attacker to find a gap.</summary>
    public float CrowdSlideSign { get; private set; } = 1f;

    /// <summary>Walking but stuck in the queue (same test as the idle anim): rows behind it slide around it too.</summary>
    public bool IsCrowdWaiting => !IsCrowdAnchored && smoothedPlanarSpeed <= moveSpeed * 0.3f;

    private Vector3 lastFramePosition;
    private float smoothedPlanarSpeed;

    /// <summary>Wave this zombie was spawned for; -1 = the continuous stream (or not from the spawner).</summary>
    public int WaveIndex { get; private set; } = -1;

    /// <summary>Rising out of the ground: can be hit, but doesn't move, attack or re-target.</summary>
    public bool IsEmerging => emergeTimer > 0f;

    /// <summary>Called by the spawner right after Instantiate (after Awake, before Start). Null data keeps the
    /// prefab's own ZombieData. emerge = play the Getting Up intro from under the ground first.</summary>
    public void Initialize(ZombieData data, float hpMultiplier, int waveIndex, bool emerge)
    {
        if (data != null)
        {
            zombieData = data;
            ApplyZombieData();
        }

        WaveIndex = waveIndex;
        maxHp = Mathf.Max(0.1f, maxHp * Mathf.Max(0.01f, hpMultiplier));
        currentHp = maxHp;
        ApplyLook();
        ApplyWalkAnimSpeed();

        if (emerge)
        {
            emergeTimer = emergeDuration;
            emergeScreamed = false;
            emergeBaseY = transform.position.y;
            transform.position += Vector3.down * emergeSinkDepth;
            if (animator != null)
            {
                animator.Play(EmergeStateHash, 0, 0f);
            }
        }
    }

    /// <summary>Per-type scale and tint (Breaker/Tank share the Basic model). Untinted zombies keep no property
    /// block so they stay SRP-batcher compatible.</summary>
    private void ApplyLook()
    {
        if (zombieData == null)
        {
            return;
        }

        transform.localScale = Vector3.one * zombieData.bodyScale;
        if (zombieData.tint == Color.white)
        {
            return;
        }

        var block = new MaterialPropertyBlock();
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            Material m = r.sharedMaterial;
            if (m == null || !m.HasProperty(BaseColorId))
            {
                continue;
            }

            r.GetPropertyBlock(block);
            block.SetColor(BaseColorId, m.GetColor(BaseColorId) * zombieData.tint);
            r.SetPropertyBlock(block);
        }
    }

    /// <summary>Rise out of the ground over emergeRiseSeconds, finish Getting Up, scream (sound once), then walk.</summary>
    private void UpdateEmerge()
    {
        emergeTimer = Mathf.Max(0f, emergeTimer - Time.deltaTime);
        float rise = Mathf.Clamp01((emergeDuration - emergeTimer) / emergeRiseSeconds);
        Vector3 p = transform.position;
        p.y = emergeBaseY - emergeSinkDepth * (1f - rise);
        transform.position = p;

        if (!emergeScreamed && animator != null && animator.GetCurrentAnimatorStateInfo(0).shortNameHash == ScreamStateHash)
        {
            emergeScreamed = true;
            PlayEmergeScream();
        }
    }

    private void PlayEmergeScream()
    {
        if (zombieData != null)
        {
            // Gap so a burst of emerging zombies doesn't stack 20 screams in one frame.
            SfxPlayer.Play(SfxCategory.ZombieVoice, zombieData.emergeScreams, transform.position, zombieData.emergeScreamVolume, 0.15f);
        }
    }

    /// <summary>Set once per zombie (not per frame): the walk clip is authored for walkAnimReferenceSpeed.</summary>
    private void ApplyWalkAnimSpeed()
    {
        if (animator == null || zombieData == null)
        {
            return;
        }

        // A bigger body takes longer strides, so the clip's reference speed scales with it.
        float reference = zombieData.walkAnimReferenceSpeed * Mathf.Max(0.1f, zombieData.bodyScale);
        animator.SetFloat(WalkSpeedMulHash, moveSpeed / Mathf.Max(0.01f, reference));
    }

    /// <summary>Stops movement/attacking/re-targeting while frozen (e.g. GameOver) without disabling the
    /// component or its Animator, so the zombie stays alive and visibly idles in place.</summary>
    public void SetFrozen(bool frozen)
    {
        isFrozen = frozen;
    }

    private void OnEnable()
    {
        AliveZombieCount++;
        active.Add(this);
    }

    private void OnDisable()
    {
        active.Remove(this);
        ClearPendingAttack();
    }

    private void OnDestroy()
    {
        // Retry/scene unload destroys live zombies without Die(); without this the count stays > 0
        // and the next night's first wave never clears.
        if (!hasDied)
        {
            AliveZombieCount = Mathf.Max(0, AliveZombieCount - 1);
        }
    }

    private void Awake()
    {
        ApplyZombieData();

        // Other zombies are never targets; with crowds they only filled the 64-slot hit buffer.
        forwardDetectMask &= ~LayerMask.GetMask("Zombie");

        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>(true);
        }

        if (animator != null)
        {
            if (animator.runtimeAnimatorController == null)
            {
                animator.runtimeAnimatorController = animatorController;
            }

            animator.applyRootMotion = false;
        }

        maxHp = Mathf.Max(0.1f, maxHp);
        currentHp = Mathf.Clamp(maxHp, 0f, maxHp);
        hasDied = false;
        ApplyWalkAnimSpeed();
    }

    private void ApplyZombieData()
    {
        if (zombieData == null)
        {
            return; // Use serialized fallbacks
        }

        maxHp = zombieData.maxHp;
        moveSpeed = zombieData.moveSpeed;
        attackDamage = zombieData.attackDamage;
        attackRange = zombieData.attackRange;
        attackInterval = zombieData.attackInterval;
        targetRefreshInterval = zombieData.targetRefreshInterval;
        forwardDetectRange = zombieData.forwardDetectRange;
        forwardDetectRadius = zombieData.forwardDetectRadius;
        fenceDamageMultiplier = zombieData.fenceDamageMultiplier;

        zombieType = zombieData.zombieType;
        targetPreference = zombieData.targetPreference;
        animatorController = zombieData.animatorController;
    }

    private void Start()
    {
        attackTimer = 0f;
        targetRefreshTimer = 0f;
        lastFramePosition = transform.position;
        CrowdSlideSign = Random.value < 0.5f ? -1f : 1f;
        EnsureBaseCoreCached();
        SelectFrontTarget();
        // Zombies spawned in the same frame would otherwise all re-target in the same later frame.
        targetRefreshTimer = Random.Range(0f, Mathf.Max(0.1f, targetRefreshInterval));
    }

    private void Update()
    {
        if (IsDead)
        {
            UpdateKillPush();
            return;
        }

        UpdateWalkAnim();
        IsCrowdAnchored = isFrozen || IsEmerging; // HandleMovement sets it when in attack range

        if (Input.GetKeyDown(debugDamageKey))
        {
            TakeDamage(debugDamageAmount);
        }

        if (isFrozen)
        {
            return;
        }

        if (IsEmerging)
        {
            UpdateEmerge();
            return;
        }

        if (knockbackTimer > 0f)
        {
            knockbackTimer -= Time.deltaTime;
            transform.position += knockbackVelocity * Time.deltaTime;
            return;
        }

        RefreshTargetIfNeeded();

        if (currentTargetTransform == null)
        {
            return;
        }

        HandleMovement();
        HandleAttack();
    }

    private void LateUpdate()
    {
        ZombieCrowd.ResolveOncePerFrame();
        ApplyHitLean();
    }

    /// <summary>Walk anim from actual net movement (after last frame's crowd push), so a walker blocked by
    /// the front line idles instead of walking in place.</summary>
    private void UpdateWalkAnim()
    {
        Vector3 p = transform.position;
        float dt = Time.deltaTime;
        if (dt > 0f)
        {
            Vector3 d = p - lastFramePosition;
            d.y = 0f;
            smoothedPlanarSpeed = Mathf.Lerp(smoothedPlanarSpeed, d.magnitude / dt, Mathf.Clamp01(10f * dt));
        }

        lastFramePosition = p;
        if (animator != null)
        {
            bool walking = !isFrozen && !IsEmerging && smoothedPlanarSpeed > moveSpeed * 0.3f;
            animator.SetFloat(SpeedHash, walking ? 1f : 0f);
        }
    }

    private void RefreshTargetIfNeeded()
    {
        bool targetInvalid = IsCurrentTargetInvalid();

        targetRefreshTimer -= Time.deltaTime;
        if (targetInvalid || targetRefreshTimer <= 0f)
        {
            SelectFrontTarget();
            targetRefreshTimer = Mathf.Max(0.1f, targetRefreshInterval);
        }
    }

    void EnsureBaseCoreCached()
    {
        if (cachedBaseCoreTransform == null)
        {
            cachedBaseCoreTransform = ResolveBaseCoreTransform();
        }
    }

    Transform ResolveBaseCoreTransform()
    {
        Scene scene = gameObject.scene;
        if (!scene.IsValid() || !scene.isLoaded)
        {
            return null;
        }

        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i] == null)
            {
                continue;
            }

            // Prefer the same "HomeBase + PersistentId" rule as GameManager, when present.
            if (roots[i].name == "HomeBase")
            {
                PersistentId rootPersistentId = roots[i].GetComponent<PersistentId>();
                if (rootPersistentId != null)
                {
                    return roots[i].transform;
                }

                PersistentId[] childPersistentIds = roots[i].GetComponentsInChildren<PersistentId>(true);
                if (childPersistentIds.Length > 0 && childPersistentIds[0] != null)
                {
                    return childPersistentIds[0].transform;
                }
            }
        }

        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i] == null)
            {
                continue;
            }

            GameObject found = FindBaseObjectByNameRecursive(roots[i].transform);
            if (found != null)
            {
                return found.transform;
            }
        }

        return null;
    }

    GameObject FindBaseObjectByNameRecursive(Transform root)
    {
        if (root == null)
        {
            return null;
        }

        if (baseCoreNameCandidates != null)
        {
            for (int i = 0; i < baseCoreNameCandidates.Length; i++)
            {
                if (root.name == baseCoreNameCandidates[i])
                {
                    return root.gameObject;
                }
            }
        }

        for (int c = 0; c < root.childCount; c++)
        {
            GameObject childFound = FindBaseObjectByNameRecursive(root.GetChild(c));
            if (childFound != null)
            {
                return childFound;
            }
        }

        return null;
    }

    bool IsCurrentTargetInvalid()
    {
        // Idling with no target is valid; re-pick on interval only (avoids OverlapCapsule every frame).
        if (currentTargetKind == TargetKind.None)
        {
            return false;
        }

        if (currentTargetTransform == null)
        {
            return true;
        }

        if (!currentTargetTransform.gameObject.activeInHierarchy)
        {
            return true;
        }

        if (hasDetectedCombatTarget && !IsCurrentTargetColliderValid(currentTargetCollider))
        {
            return true;
        }

        switch (currentTargetKind)
        {
            case TargetKind.Fence:
                return currentTargetFence == null || !currentTargetFence.isActiveAndEnabled || currentTargetFence.IsDestroyed;
            case TargetKind.Tower:
                return currentTargetTower == null || !currentTargetTower.isActiveAndEnabled || currentTargetTower.IsDestroyed;
            case TargetKind.Player:
                return currentTargetPlayer == null || !currentTargetPlayer.isActiveAndEnabled || currentTargetPlayer.IsDead;
            case TargetKind.BaseCore:
                if (cachedBaseCoreTransform == null)
                {
                    return true;
                }

                if (!cachedBaseCoreTransform)
                {
                    return true;
                }

                if (!cachedBaseCoreTransform.gameObject.activeInHierarchy)
                {
                    return true;
                }

                if (currentTargetBaseCore == null)
                {
                    currentTargetBaseCore = cachedBaseCoreTransform.GetComponentInParent<BaseCore>();
                    if (currentTargetBaseCore == null)
                    {
                        currentTargetBaseCore = cachedBaseCoreTransform.GetComponentInChildren<BaseCore>();
                    }
                }

                return currentTargetBaseCore != null &&
                    (!currentTargetBaseCore.isActiveAndEnabled || currentTargetBaseCore.IsDestroyed);
        }

        return true;
    }

    void SelectFrontTarget()
    {
        ClearTargetSelection();

        if (cachedBaseCoreTransform == null || !cachedBaseCoreTransform)
        {
            cachedBaseCoreTransform = null;
        }

        EnsureBaseCoreCached();

        Vector3 forward = GetPlanarForward();
        float range = Mathf.Max(0.01f, forwardDetectRange);
        float radius = Mathf.Max(0.01f, forwardDetectRadius);
        float startOff = forwardDetectStartOffset;
        Vector3 fFlat = new Vector3(forward.x, 0f, forward.z).normalized;

        Vector3 p0 = transform.position + fFlat * startOff;
        Vector3 p1 = transform.position + fFlat * (startOff + range);
        p0.y = transform.position.y;
        p1.y = transform.position.y;

        int count = Physics.OverlapCapsuleNonAlloc(
            p0,
            p1,
            radius,
            forwardHitBuffer,
            forwardDetectMask,
            QueryTriggerInteraction.Collide);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (count == forwardHitBuffer.Length && !hasWarnedForwardHitBufferSaturated)
        {
            hasWarnedForwardHitBufferSaturated = true;
            Debug.LogWarning("[Zombie] Forward target detection buffer is full; some Colliders may not have been evaluated.", this);
        }
#endif

        TargetKind bestKind = TargetKind.None;
        float bestTargetSqr = float.MaxValue;
        FenceSegment bestFence = null;
        ArrowTower bestTower = null;
        PlayerHealth bestPlayer = null;
        BaseCore bestBaseCore = null;
        Transform bestTransform = null;
        Collider bestCollider = null;
        for (int i = 0; i < count; i++)
        {
            Collider col = forwardHitBuffer[i];
            if (col == null)
            {
                continue;
            }

            // Terrain: TerrainCollider.ClosestPoint cost ~0.3ms per zombie and terrain is never a target.
            if (col is TerrainCollider || col.GetComponentInParent<Zombie>() != null)
            {
                continue;
            }

            Vector3 closestPoint = col.ClosestPoint(transform.position);
            closestPoint.y = transform.position.y;
            float surfaceSqr = HorizontalDistanceSqr(transform.position, closestPoint);

            FenceSegment fence = col.GetComponentInParent<FenceSegment>();
            if (fence != null)
            {
                if (fence.isActiveAndEnabled && !fence.IsDestroyed && surfaceSqr < bestTargetSqr)
                {
                    bestKind = TargetKind.Fence;
                    bestTargetSqr = surfaceSqr;
                    bestFence = fence;
                    bestTower = null;
                    bestPlayer = null;
                    bestBaseCore = null;
                    bestTransform = fence.transform;
                    bestCollider = col;
                }

                continue;
            }

            ArrowTower tower = col.GetComponentInParent<ArrowTower>();
            if (tower != null)
            {
                if (tower.isActiveAndEnabled && !tower.IsDestroyed && surfaceSqr < bestTargetSqr)
                {
                    bestKind = TargetKind.Tower;
                    bestTargetSqr = surfaceSqr;
                    bestFence = null;
                    bestTower = tower;
                    bestPlayer = null;
                    bestBaseCore = null;
                    bestTransform = tower.transform;
                    bestCollider = col;
                }

                continue;
            }

            PlayerHealth ph = col.GetComponentInParent<PlayerHealth>();
            if (ph != null)
            {
                if (ph.isActiveAndEnabled && !ph.IsDead && surfaceSqr < bestTargetSqr)
                {
                    bestKind = TargetKind.Player;
                    bestTargetSqr = surfaceSqr;
                    bestFence = null;
                    bestTower = null;
                    bestPlayer = ph;
                    bestBaseCore = null;
                    bestTransform = ph.transform;
                    bestCollider = col;
                }

                continue;
            }

            BaseCore core = col.GetComponentInParent<BaseCore>();
            if (core != null)
            {
                if (core.isActiveAndEnabled &&
                    !core.IsDestroyed &&
                    core.AttackCollider != null &&
                    col == core.AttackCollider &&
                    col.enabled &&
                    col.gameObject.activeInHierarchy &&
                    surfaceSqr < bestTargetSqr)
                {
                    bestKind = TargetKind.BaseCore;
                    bestTargetSqr = surfaceSqr;
                    bestFence = null;
                    bestTower = null;
                    bestPlayer = null;
                    bestBaseCore = core;
                    bestTransform = core.transform;
                    bestCollider = col;
                }
            }
        }

        if (bestKind == TargetKind.Fence && bestFence != null)
        {
            currentTargetKind = TargetKind.Fence;
            currentTargetFence = bestFence;
            currentTargetTransform = bestFence.transform;
            currentTargetCollider = bestCollider;
            hasDetectedCombatTarget = true;
            if (enableFrontTargetDebugLogs) // skip building the strings when logs are off (per-frame GC)
                LogFrontTargetChange($"front:{currentTargetKind}:{bestFence.GetInstanceID()}", $"Front target selected: {currentTargetKind} {bestFence.name}");
            return;
        }

        if (bestKind == TargetKind.Tower && bestTower != null)
        {
            currentTargetKind = TargetKind.Tower;
            currentTargetTower = bestTower;
            currentTargetTransform = bestTower.transform;
            currentTargetCollider = bestCollider;
            hasDetectedCombatTarget = true;
            if (enableFrontTargetDebugLogs) // skip building the strings when logs are off (per-frame GC)
                LogFrontTargetChange($"front:{currentTargetKind}:{bestTower.GetInstanceID()}", $"Front target selected: {currentTargetKind} {bestTower.name}");
            return;
        }

        if (bestKind == TargetKind.Player && bestPlayer != null)
        {
            currentTargetKind = TargetKind.Player;
            currentTargetPlayer = bestPlayer;
            currentTargetTransform = bestPlayer.transform;
            currentTargetCollider = bestCollider;
            hasDetectedCombatTarget = true;
            if (enableFrontTargetDebugLogs) // skip building the strings when logs are off (per-frame GC)
                LogFrontTargetChange($"front:{currentTargetKind}:{bestPlayer.GetInstanceID()}", $"Front target selected: {currentTargetKind} {bestPlayer.name}");
            return;
        }

        if (bestKind == TargetKind.BaseCore && bestBaseCore != null)
        {
            currentTargetKind = TargetKind.BaseCore;
            currentTargetBaseCore = bestBaseCore;
            currentTargetTransform = bestTransform != null ? bestTransform : bestBaseCore.transform;
            currentTargetCollider = bestBaseCore.AttackCollider;
            hasDetectedCombatTarget = true;
            if (enableFrontTargetDebugLogs) // skip building the strings when logs are off (per-frame GC)
                LogFrontTargetChange($"front:{currentTargetKind}:{bestBaseCore.GetInstanceID()}", $"Front target selected: {currentTargetKind} {bestBaseCore.name}");
            return;
        }

        if (cachedBaseCoreTransform != null)
        {
            currentTargetKind = TargetKind.None;
            currentTargetTransform = cachedBaseCoreTransform;
            LogFrontTargetChange("fallback:basecore", "No front target, moving to BaseCore");
            return;
        }

        currentTargetKind = TargetKind.None;
        LogFrontTargetChange("fallback:none", "No front target, moving to BaseCore");
    }

    private void LogFrontTargetChange(string key, string message)
    {
        if (!enableFrontTargetDebugLogs)
        {
            return;
        }

        if (lastFrontTargetLogKey == key)
        {
            return;
        }

        lastFrontTargetLogKey = key;
        Debug.Log($"[Zombie] {message}", this);
    }

    void ClearTargetSelection()
    {
        currentTargetKind = TargetKind.None;
        currentTargetFence = null;
        currentTargetTower = null;
        currentTargetPlayer = null;
        currentTargetBaseCore = null;
        currentTargetTransform = null;
        currentTargetCollider = null;
        hasDetectedCombatTarget = false;
    }

    private static float HorizontalDistanceSqr(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return (b - a).sqrMagnitude;
    }

    private Vector3 GetPlanarForward()
    {
        Vector3 f = transform.forward;
        f.y = 0f;
        if (f.sqrMagnitude < 0.0001f)
        {
            f = Vector3.forward;
        }
        else
        {
            f.Normalize();
        }

        return f;
    }

    private void HandleMovement()
    {
        if (currentTargetTransform == null)
        {
            return;
        }

        if (!hasDetectedCombatTarget)
        {
            MoveTowardBaseFallback();
            return;
        }

        if (currentTargetKind == TargetKind.Fence && (currentTargetFence == null || currentTargetFence.IsDestroyed))
        {
            return;
        }

        if (currentTargetKind == TargetKind.Tower && (currentTargetTower == null || currentTargetTower.IsDestroyed))
        {
            return;
        }

        if (currentTargetKind == TargetKind.Player && (currentTargetPlayer == null || currentTargetPlayer.IsDead))
        {
            return;
        }

        if (currentTargetKind == TargetKind.BaseCore)
        {
            if (cachedBaseCoreTransform == null)
            {
                return;
            }

            if (!cachedBaseCoreTransform)
            {
                return;
            }

            if (currentTargetBaseCore != null && currentTargetBaseCore.IsDestroyed)
            {
                return;
            }
        }

        Vector3 currentPos = transform.position;
        Collider targetCollider = ResolveCurrentTargetCollider();
        if (targetCollider == null)
        {
            return;
        }

        Vector3 closestPoint = targetCollider.ClosestPoint(currentPos);
        closestPoint.y = currentPos.y;

        Vector3 toSurface = closestPoint - currentPos;
        float surfaceDistance = toSurface.magnitude;
        if (surfaceDistance <= AttackRangeTolerance && TryMoveOutsideTarget(targetCollider, currentPos))
        {
            IsCrowdAnchored = true;
            return;
        }

        if (surfaceDistance <= attackRange + AttackRangeTolerance)
        {
            IsCrowdAnchored = true;
            return;
        }

        Vector3 moveDirection = toSurface / surfaceDistance;
        Vector3 desiredPos = closestPoint - moveDirection * attackRange;
        transform.position = Vector3.MoveTowards(currentPos, desiredPos, moveSpeed * Time.deltaTime);

        if (moveDirection.sqrMagnitude > 0.0001f)
        {
            transform.rotation = Quaternion.LookRotation(moveDirection, Vector3.up);
        }
    }

    private void HandleAttack()
    {
        if (!hasDetectedCombatTarget)
        {
            return;
        }

        if (currentTargetTransform == null)
        {
            return;
        }

        if (currentTargetKind == TargetKind.Fence)
        {
            if (currentTargetFence == null || currentTargetFence.IsDestroyed)
            {
                return;
            }
        }
        else if (currentTargetKind == TargetKind.Tower)
        {
            if (currentTargetTower == null || currentTargetTower.IsDestroyed)
            {
                return;
            }
        }
        else if (currentTargetKind == TargetKind.Player)
        {
            if (currentTargetPlayer == null || currentTargetPlayer.IsDead)
            {
                return;
            }
        }
        else if (currentTargetKind == TargetKind.BaseCore)
        {
            if (cachedBaseCoreTransform == null)
            {
                return;
            }

            if (currentTargetBaseCore == null && currentTargetTransform != null)
            {
                currentTargetBaseCore = currentTargetTransform.GetComponentInParent<BaseCore>();
                if (currentTargetBaseCore == null)
                {
                    currentTargetBaseCore = currentTargetTransform.GetComponentInChildren<BaseCore>();
                }
            }

            if (currentTargetBaseCore == null || currentTargetBaseCore.IsDestroyed)
            {
                return;
            }
        }

        Vector3 myPos = transform.position;

        float distanceToTarget = GetPlanarDistanceToCurrentTargetSurface(myPos);
        if (distanceToTarget > attackRange + AttackRangeTolerance)
        {
            return;
        }

        attackTimer -= Time.deltaTime;
        if (attackTimer > 0f)
        {
            return;
        }

        TryStartAttack();
    }

    private void TryStartAttack()
    {
        ClearPendingAttack();

        if (!IsCurrentTargetColliderValid(currentTargetCollider))
        {
            return;
        }

        pendingAttackKind = currentTargetKind;
        switch (currentTargetKind)
        {
            case TargetKind.Fence:
                pendingAttackFence = currentTargetFence;
                break;
            case TargetKind.Tower:
                pendingAttackTower = currentTargetTower;
                break;
            case TargetKind.Player:
                pendingAttackPlayer = currentTargetPlayer;
                break;
            case TargetKind.BaseCore:
                pendingAttackBaseCore = currentTargetBaseCore;
                break;
        }

        pendingAttackCollider = currentTargetCollider;
        attackHitAvailable = true;

        if (animator != null)
        {
            animator.SetTrigger(AttackHash);
        }

        attackTimer = Mathf.Max(0.05f, attackInterval);
    }

    public void AnimationEvent_ApplyAttackHit()
    {
        if (isFrozen)
        {
            ClearPendingAttack();
            return;
        }

        if (!attackHitAvailable)
        {
            return;
        }

        attackHitAvailable = false;

        if (IsDead || !IsPendingAttackValid())
        {
            ClearPendingAttack();
            return;
        }

        Vector3 zombiePosition = transform.position;
        Vector3 closestPoint = pendingAttackCollider.ClosestPoint(zombiePosition);
        closestPoint.y = zombiePosition.y;
        float surfaceDistance = Vector3.Distance(zombiePosition, closestPoint);
        if (surfaceDistance > attackRange + AttackRangeTolerance)
        {
            ClearPendingAttack();
            return;
        }

        if (pendingAttackKind == TargetKind.Fence)
        {
            pendingAttackFence.TakeDamage(attackDamage * fenceDamageMultiplier, transform.position);
        }
        else if (pendingAttackKind == TargetKind.Tower)
        {
            pendingAttackTower.TakeDamage(attackDamage, transform.position);
        }
        else if (pendingAttackKind == TargetKind.Player)
        {
            int damage = Mathf.Max(1, Mathf.CeilToInt(attackDamage));
            pendingAttackPlayer.TakeDamage(damage);
        }
        else if (pendingAttackKind == TargetKind.BaseCore)
        {
            pendingAttackBaseCore.TakeDamage(attackDamage, transform.position);
        }

        if (zombieData != null)
        {
            SfxPlayer.Play(SfxCategory.Combat, zombieData.attackSounds, transform.position, zombieData.attackImpactVolume);
        }

        ClearPendingAttack();
    }

    private bool IsPendingAttackValid()
    {
        if (pendingAttackCollider == null ||
            !pendingAttackCollider.enabled ||
            !pendingAttackCollider.gameObject.activeInHierarchy)
        {
            return false;
        }

        switch (pendingAttackKind)
        {
            case TargetKind.Fence:
                return pendingAttackFence != null &&
                    pendingAttackFence.isActiveAndEnabled &&
                    !pendingAttackFence.IsDestroyed &&
                    pendingAttackCollider.GetComponentInParent<FenceSegment>() == pendingAttackFence;
            case TargetKind.Tower:
                return pendingAttackTower != null &&
                    pendingAttackTower.isActiveAndEnabled &&
                    !pendingAttackTower.IsDestroyed &&
                    pendingAttackCollider.GetComponentInParent<ArrowTower>() == pendingAttackTower;
            case TargetKind.Player:
                return pendingAttackPlayer != null &&
                    pendingAttackPlayer.isActiveAndEnabled &&
                    !pendingAttackPlayer.IsDead &&
                    pendingAttackCollider.GetComponentInParent<PlayerHealth>() == pendingAttackPlayer;
            case TargetKind.BaseCore:
                return pendingAttackBaseCore != null &&
                    pendingAttackBaseCore.isActiveAndEnabled &&
                    !pendingAttackBaseCore.IsDestroyed &&
                    pendingAttackBaseCore.AttackCollider != null &&
                    pendingAttackCollider == pendingAttackBaseCore.AttackCollider;
            default:
                return false;
        }
    }

    private void ClearPendingAttack()
    {
        attackHitAvailable = false;
        pendingAttackKind = TargetKind.None;
        pendingAttackFence = null;
        pendingAttackTower = null;
        pendingAttackPlayer = null;
        pendingAttackBaseCore = null;
        pendingAttackCollider = null;
    }

    private float GetPlanarDistanceToCurrentTargetSurface(Vector3 fromPosition)
    {
        Collider targetCollider = ResolveCurrentTargetCollider();
        if (targetCollider == null)
        {
            return float.MaxValue;
        }

        Vector3 closestPoint = targetCollider.ClosestPoint(fromPosition);
        closestPoint.y = fromPosition.y;
        return Vector3.Distance(fromPosition, closestPoint);
    }

    private Collider ResolveCurrentTargetCollider()
    {
        if (IsCurrentTargetColliderValid(currentTargetCollider))
        {
            return currentTargetCollider;
        }

        if (currentTargetKind == TargetKind.BaseCore)
        {
            currentTargetCollider = currentTargetBaseCore != null
                ? currentTargetBaseCore.AttackCollider
                : null;
            return IsCurrentTargetColliderValid(currentTargetCollider)
                ? currentTargetCollider
                : null;
        }

        Transform targetRoot = GetCurrentTargetRoot();
        if (targetRoot == null)
        {
            currentTargetCollider = null;
            return null;
        }

        currentTargetCollider = FindPreferredTargetCollider(targetRoot);
        return currentTargetCollider;
    }

    private bool IsCurrentTargetColliderValid(Collider candidate)
    {
        if (candidate == null || !candidate.enabled || !candidate.gameObject.activeInHierarchy)
        {
            return false;
        }

        switch (currentTargetKind)
        {
            case TargetKind.Fence:
                return candidate.GetComponentInParent<FenceSegment>() == currentTargetFence;
            case TargetKind.Tower:
                return candidate.GetComponentInParent<ArrowTower>() == currentTargetTower;
            case TargetKind.Player:
                return candidate.GetComponentInParent<PlayerHealth>() == currentTargetPlayer;
            case TargetKind.BaseCore:
                return currentTargetBaseCore != null &&
                    currentTargetBaseCore.AttackCollider != null &&
                    candidate == currentTargetBaseCore.AttackCollider;
            default:
                return false;
        }
    }

    private Transform GetCurrentTargetRoot()
    {
        switch (currentTargetKind)
        {
            case TargetKind.Fence:
                return currentTargetFence != null ? currentTargetFence.transform : null;
            case TargetKind.Tower:
                return currentTargetTower != null ? currentTargetTower.transform : null;
            case TargetKind.Player:
                return currentTargetPlayer != null ? currentTargetPlayer.transform : null;
            case TargetKind.BaseCore:
                return currentTargetBaseCore != null ? currentTargetBaseCore.transform : null;
            default:
                return null;
        }
    }

    private static Collider FindPreferredTargetCollider(Transform targetRoot)
    {
        Collider fallback = null;
        Collider[] colliders = targetRoot.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            Collider candidate = colliders[i];
            if (candidate == null ||
                !candidate.enabled ||
                !candidate.gameObject.activeInHierarchy)
            {
                continue;
            }

            if (!candidate.isTrigger)
            {
                return candidate;
            }

            if (fallback == null)
            {
                fallback = candidate;
            }
        }

        return fallback;
    }

    private void MoveTowardBaseFallback()
    {
        if (cachedBaseCoreTransform == null || !cachedBaseCoreTransform.gameObject.activeInHierarchy)
        {
            return;
        }

        Vector3 currentPosition = transform.position;
        Vector3 destination = cachedBaseCoreTransform.position;
        destination.y = currentPosition.y;

        Vector3 toDestination = destination - currentPosition;
        if (toDestination.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        Vector3 moveDirection = toDestination.normalized;
        transform.position = Vector3.MoveTowards(
            currentPosition,
            destination,
            moveSpeed * Time.deltaTime);

        transform.rotation = Quaternion.LookRotation(moveDirection, Vector3.up);
    }

    private bool TryMoveOutsideTarget(Collider targetCollider, Vector3 currentPosition)
    {
        Collider zombieCollider = GetComponent<Collider>();
        if (zombieCollider == null || !zombieCollider.enabled)
        {
            return false;
        }

        if (!Physics.ComputePenetration(
                zombieCollider,
                zombieCollider.transform.position,
                zombieCollider.transform.rotation,
                targetCollider,
                targetCollider.transform.position,
                targetCollider.transform.rotation,
                out Vector3 separationDirection,
                out float separationDistance))
        {
            return false;
        }

        separationDirection.y = 0f;
        if (separationDirection.sqrMagnitude <= 0.0001f)
        {
            return false;
        }

        separationDirection.Normalize();
        Vector3 outsidePosition = currentPosition +
            separationDirection * (separationDistance + AttackRangeTolerance);
        outsidePosition.y = currentPosition.y;
        transform.position = Vector3.MoveTowards(
            currentPosition,
            outsidePosition,
            moveSpeed * Time.deltaTime);

        transform.rotation = Quaternion.LookRotation(separationDirection, Vector3.up);
        return true;
    }

    public void TakeDamage(float amount)
    {
        TakeDamage(amount, Vector3.zero, transform.position);
    }

    /// <summary>knockDirection (flattened) pushes the zombie back knockbackDistance; zero = no knockback.
    /// A directional hit also bursts blood at hitPoint and stains the ground. killPushDistance only matters on the
    /// killing hit: how far the body slides along knockDirection while it falls.</summary>
    public void TakeDamage(float amount, Vector3 knockDirection, Vector3 hitPoint, float killPushDistance = 0f)
    {
        if (amount <= 0f || IsDead)
        {
            return;
        }

        currentHp = Mathf.Clamp(currentHp - amount, 0f, maxHp);
        FlashWhite();
        if (zombieData != null)
        {
            SfxPlayer.Play(SfxCategory.Combat, zombieData.hitSound, transform.position, zombieData.hitVolume, 0.05f);
        }

        if (knockDirection != Vector3.zero)
        {
            bool killed = currentHp <= 0f;
            if (killed)
                BloodHitFX.PlayDeath(hitPoint, knockDirection);
            else
                BloodHitFX.Play(hitPoint, knockDirection);
            BloodGroundStains.Spray(transform.position, knockDirection, killed);
        }

        if (currentHp <= 0f)
        {
            Die();
            StartKillPush(knockDirection, killPushDistance);
            return;
        }

        TryGroan();
        if (isFrozen || IsEmerging)
        {
            return;
        }

        StartHitLean(knockDirection);

        if (knockDirection.sqrMagnitude > 0.0001f)
        {
            knockDirection.y = 0f;
            float distance = knockbackDistance * (zombieData != null ? zombieData.knockbackMultiplier : 1f);
            knockbackVelocity = knockDirection.normalized * (distance / knockbackSeconds);
            knockbackTimer = distance > 0f ? knockbackSeconds : 0f;
        }
    }

    private void StartKillPush(Vector3 direction, float distance)
    {
        direction.y = 0f;
        distance *= zombieData != null ? zombieData.knockbackMultiplier : 1f;
        if (direction.sqrMagnitude < 0.0001f || distance <= 0f)
        {
            return;
        }

        // Speed falls linearly to 0, so the average is half the starting speed.
        killPushVelocity = direction.normalized * (2f * distance / killPushSeconds);
        killPushTimer = killPushSeconds;
    }

    private void UpdateKillPush()
    {
        if (killPushTimer <= 0f)
        {
            return;
        }

        // Midpoint speed of this step, so the total distance is the same at any frame rate.
        float dt = Mathf.Min(Time.deltaTime, killPushTimer);
        transform.position += killPushVelocity * ((killPushTimer - dt * 0.5f) / killPushSeconds * dt);
        killPushTimer -= dt;
    }

    /// <summary>Tilt the upper body the way the hit pushes (no direction = from the front). Done on top of the
    /// Animator pose in LateUpdate, so it works for any hit direction without extra clips or layers.</summary>
    private void StartHitLean(Vector3 pushDirection)
    {
        if (animator == null || hitLeanAngle <= 0f)
        {
            return;
        }

        if (leanBones == null)
        {
            leanBones = System.Array.FindAll(new[]
            {
                animator.GetBoneTransform(HumanBodyBones.Spine),
                animator.GetBoneTransform(HumanBodyBones.Chest),
                animator.GetBoneTransform(HumanBodyBones.Neck),
                animator.GetBoneTransform(HumanBodyBones.Head),
            }, t => t != null);
        }

        pushDirection.y = 0f;
        if (pushDirection.sqrMagnitude < 0.0001f)
        {
            pushDirection = -transform.forward;
        }

        leanAxis = Vector3.Cross(Vector3.up, pushDirection.normalized);
        leanTimer = hitLeanSeconds;
    }

    /// <summary>Only while leaning: snap out over the first 15%, ease back upright over the rest.</summary>
    private void ApplyHitLean()
    {
        if (leanTimer <= 0f || leanBones.Length == 0)
        {
            return;
        }

        leanTimer = Mathf.Max(0f, leanTimer - Time.deltaTime);
        float t = 1f - leanTimer / hitLeanSeconds;
        float amount = t < 0.15f ? t / 0.15f : 1f - Mathf.SmoothStep(0f, 1f, (t - 0.15f) / 0.85f);
        Quaternion step = Quaternion.AngleAxis(hitLeanAngle * amount / leanBones.Length, leanAxis);
        foreach (Transform bone in leanBones)
        {
            bone.rotation = step * bone.rotation;
        }
    }

    /// <summary>Only some deaths cry out (deathSoundChance), and never within deathSoundGap of the last one.</summary>
    private void TryDeathSound()
    {
        if (zombieData == null || zombieData.deathSounds == null || zombieData.deathSounds.Length == 0 || Random.value >= zombieData.deathSoundChance)
        {
            return;
        }

        // Second check: a leftover static from a previous Play session (Time.time restarted) must not block it.
        if (Time.time < nextDeathSoundTime && nextDeathSoundTime - Time.time <= zombieData.deathSoundGap)
        {
            return;
        }

        nextDeathSoundTime = Time.time + zombieData.deathSoundGap;
        SfxPlayer.Play(SfxCategory.ZombieVoice, zombieData.deathSounds, transform.position, zombieData.deathVolume);
    }

    /// <summary>One groan at a time across all zombies, then a random GroanGapSeconds cooldown.</summary>
    private void TryGroan()
    {
        if (zombieData == null || zombieData.groanSounds == null || zombieData.groanSounds.Length == 0)
        {
            return;
        }

        // Second check: a leftover static from a previous Play session (Time.time restarted) must not block groans.
        if (Time.time < nextGroanTime && nextGroanTime - Time.time <= GroanGapSeconds.y)
        {
            return;
        }

        nextGroanTime = Time.time + Random.Range(GroanGapSeconds.x, GroanGapSeconds.y);
        SfxPlayer.Play(SfxCategory.ZombieVoice, zombieData.groanSounds, transform.position, zombieData.groanVolume);
    }

    /// <summary>Every renderer shows hitFlashMaterial for hitFlashSeconds; a hit during the flash restarts it.</summary>
    private void FlashWhite()
    {
        if (hitFlashMaterial == null || hitFlashSeconds <= 0f)
        {
            return;
        }

        if (flashRenderers == null)
        {
            flashRenderers = GetComponentsInChildren<Renderer>();
            originalMaterials = new Material[flashRenderers.Length][];
            flashMaterials = new Material[flashRenderers.Length][];
            for (int i = 0; i < flashRenderers.Length; i++)
            {
                // Extra slot = the mesh drawn again on top with the (transparent) flash material; its alpha is
                // the flash strength. ponytail: only the last submesh gets the overlay (zombie meshes have one).
                originalMaterials[i] = flashRenderers[i].sharedMaterials;
                flashMaterials[i] = new Material[originalMaterials[i].Length + 1];
                originalMaterials[i].CopyTo(flashMaterials[i], 0);
                flashMaterials[i][originalMaterials[i].Length] = hitFlashMaterial;
            }
        }

        if (!IsInvoking(nameof(EndFlash)))
        {
            for (int i = 0; i < flashRenderers.Length; i++)
            {
                flashRenderers[i].sharedMaterials = flashMaterials[i];
                flashRenderers[i].SetPropertyBlock(null); // the tint block would recolor the flash
            }
        }

        CancelInvoke(nameof(EndFlash));
        Invoke(nameof(EndFlash), hitFlashSeconds);
    }

    private void EndFlash()
    {
        for (int i = 0; i < flashRenderers.Length; i++)
        {
            flashRenderers[i].sharedMaterials = originalMaterials[i];
        }

        ApplyLook(); // restores the tint block
    }

    private void Die()
    {
        if (hasDied)
        {
            return;
        }

        hasDied = true;
        leanTimer = 0f;
        emergeTimer = 0f; // dies where it is; the Death trigger overrides the Emerge clip
        AliveZombieCount = Mathf.Max(0, AliveZombieCount - 1);
        Died?.Invoke(this);
        TryDeathSound();

        ClearPendingAttack();
        ClearTargetSelection();
        cachedBaseCoreTransform = null;

        if (animator != null)
        {
            animator.SetFloat(SpeedHash, 0f);
            animator.SetTrigger(DieHash);
        }

        CapsuleCollider rootCollider = GetComponent<CapsuleCollider>();
        if (rootCollider != null)
        {
            rootCollider.enabled = false;
        }

        Destroy(gameObject, deathDestroyDelay);
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        DrawDetectGizmo();
    }

    private void OnDrawGizmos()
    {
        if (drawDetectGizmoAlways)
        {
            DrawDetectGizmo();
        }
    }

    private void DrawDetectGizmo()
    {
        if (!isActiveAndEnabled)
        {
            return;
        }

        Vector3 origin = transform.position;
        Vector3 forward = GetPlanarForward();
        float startOff = forwardDetectStartOffset;
        float range = Mathf.Max(0.01f, forwardDetectRange);
        float radius = Mathf.Max(0.01f, forwardDetectRadius);
        Vector3 p0 = origin + forward * startOff;
        Vector3 p1 = origin + forward * (startOff + range);
        p0.y = origin.y;
        p1.y = origin.y;

        Gizmos.color = detectGizmoColor;
        Gizmos.DrawWireSphere(p0, radius);
        Gizmos.DrawWireSphere(p1, radius);

        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        Vector3 up = Vector3.up;
        if (right.sqrMagnitude < 0.0001f)
        {
            right = transform.right;
        }

        Gizmos.DrawLine(p0 + right * radius, p1 + right * radius);
        Gizmos.DrawLine(p0 - right * radius, p1 - right * radius);
        Gizmos.DrawLine(p0 + up * radius, p1 + up * radius);
        Gizmos.DrawLine(p0 - up * radius, p1 - up * radius);

        Gizmos.DrawLine(origin, p0);
        Gizmos.DrawLine(p0, p1);

        Gizmos.color = attackRangeGizmoColor;
        DrawHorizontalCircle(origin, Mathf.Max(0.01f, attackRange), 32);
    }

    private static void DrawHorizontalCircle(Vector3 center, float radius, int segments)
    {
        if (segments < 3)
        {
            segments = 3;
        }

        Vector3 prev = center + new Vector3(radius, 0f, 0f);
        for (int i = 1; i <= segments; i++)
        {
            float t = i / (float)segments * Mathf.PI * 2f;
            Vector3 next = center + new Vector3(Mathf.Cos(t) * radius, 0f, Mathf.Sin(t) * radius);
            Gizmos.DrawLine(prev, next);
            prev = next;
        }
    }
#endif
}
