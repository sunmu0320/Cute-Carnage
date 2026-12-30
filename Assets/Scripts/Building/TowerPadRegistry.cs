using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Owns every player-placed tower pad and fence (a TowerSlot/FenceSlot made at runtime with its own
/// PersistentId) and the base level that caps the towers. The only place they are created, removed, captured and restored.</summary>
public class TowerPadRegistry : MonoBehaviour
{
    [Serializable]
    public struct BaseLevel
    {
        [Min(0)] public int maxTowers;
        [Min(0), Tooltip("Cost to reach this level.")] public int woodCost;
        [Min(0), Tooltip("Cost to reach this level.")] public int scrapCost;
    }

    private const float TestPadRadius = 11f;

    public static TowerPadRegistry Instance { get; private set; }

    [SerializeField] private TowerSlot padPrefab;
    [SerializeField, Tooltip("Inactive group with the old fixed tower slots. Only read to place towers from saves made before free placement.")]
    private Transform legacySlots;
    [SerializeField] private FenceSlot fencePrefab;
    [SerializeField, Tooltip("Inactive group with the old fixed fence slots. Same use as Legacy Slots.")] private Transform legacyFences;
    [SerializeField, Min(0)] private int maxFences = 17;
    [SerializeField, Tooltip("Index 0 = level 1.")] private BaseLevel[] levels;

    [Header("Placement Rules")]
    [SerializeField, Min(1f), Tooltip("Pads must be inside this distance from the base centre. Keep below the spawner's minSpawnRadius.")]
    private float buildRadius = 18.1f;
    [SerializeField, Min(0f), Tooltip("Minimum distance between pad centres.")] private float minSpacing = 2.5f;
    [SerializeField, Min(0.5f), Tooltip("Side length of the square a pad needs (a tower's collider is 2.4 m wide). Two towers never overlap in it.")] private float padSide = 2.4f;
    [SerializeField, Min(0.5f), Tooltip("Side length that must be free of fences and props. Smaller than Pad Side = towers may stand closer to them, with less red ground.")]
    private float clearSide = 2f;
    [SerializeField, Min(0f), Tooltip("Largest ground height difference under one pad.")] private float maxGroundStep = 0.6f;
    [SerializeField, Tooltip("Pad root height above the ground (the prefab's SpawnPoint sits below its root).")] private float padHeight = 0.285f;
    [SerializeField, Tooltip("Spots that must stay free, such as the player respawn point.")] private Transform[] keepClear;
    [SerializeField, Min(0f)] private float keepClearDistance = 3f;

    [Header("Fences")]
    [SerializeField, Tooltip("Fence root height above the ground (its planks start lower than the root).")] private float fenceHeight = 0.14f;
    [SerializeField, Min(0f), Tooltip("Metres from the mouse to a fence's free end that still joins the new fence to it.")] private float snapDistance = 4.5f;
    [SerializeField, Range(0f, 2f), Tooltip("Metres at each end of a fence that may cross another fence, so rings can be closed.")] private float fenceEndOverlap = 0.6f;
    [SerializeField, Min(0f)] private float fenceKeepClearDistance = 1f;

    // Ground a fence stands on. The slots' own triggers reach metres further in, so they can't be used for this.
    // FenceBack: the planks stand a little behind the root. A fence's front (+Z) faces the base.
    public const float FenceHalfLength = 3f, FenceHalfWidth = 0.15f, FenceBack = 0.16f;
    private const float FencePointGap = 0.25f;
    private readonly List<TowerSlot> pads = new List<TowerSlot>();
    private readonly List<FenceSlot> fences = new List<FenceSlot>();
    private readonly Collider[] overlaps = new Collider[64];

    /// <summary>Pads or fences placed/removed or the base level changed.</summary>
    public event Action OnChanged;

    public int Count => pads.Count;
    public float BuildRadius => buildRadius;
    public float PadSide => padSide;
    public float PadHeight => padHeight;
    public TowerSlot PadPrefab => padPrefab;
    public FenceSlot FencePrefab => fencePrefab;
    public int FenceCount => fences.Count;
    public int MaxFences => maxFences;
    public float FenceHeight => fenceHeight;
    public Vector3 Center => transform.position;
    public int MaxLevel => levels.Length;
    public int Level => Mathf.Clamp(BaseState != null ? BaseState.baseLevel : 1, 1, levels.Length);
    public int MaxTowers => levels[Level - 1].maxTowers;
    /// <summary>The next level's cap and cost; null at the highest level.</summary>
    public BaseLevel? NextLevel => Level < levels.Length ? levels[Level] : (BaseLevel?)null;

    private static BaseRuntimeState BaseState => GameManager.Instance != null ? GameManager.Instance.CurrentBaseState : null;

    private void OnEnable() => Instance = this;

    private void OnDisable()
    {
        if (Instance == this) Instance = null;
    }

    public bool Owns(IPlacedSlot slot) => slot is TowerSlot pad ? pads.Contains(pad) : slot is FenceSlot fence && fences.Contains(fence);

    public bool TryUpgradeBase(ResourceManager resources)
    {
        BaseLevel? next = NextLevel;
        if (next == null || resources == null || BaseState == null
            || !resources.HasResource(ResourceType.Wood, next.Value.woodCost)
            || !resources.HasResource(ResourceType.Scrap, next.Value.scrapCost))
            return false;

        if (next.Value.woodCost > 0) resources.TrySpendResource(ResourceType.Wood, next.Value.woodCost);
        if (next.Value.scrapCost > 0) resources.TrySpendResource(ResourceType.Scrap, next.Value.scrapCost);
        BaseState.baseLevel = Level + 1;
        OnChanged?.Invoke();
        return true;
    }

    // ---------- placement ----------

    public bool InRange(Vector3 position) => HorizontalDistance(position, Center) <= buildRadius;

    /// <summary>Puts a point on the terrain at pad-root height.</summary>
    public Vector3 Ground(Vector3 position)
    {
        position.y = GroundHeight(position) + padHeight;
        return position;
    }

    /// <summary>The point on the terrain itself.</summary>
    public Vector3 GroundPoint(Vector3 position)
    {
        position.y = GroundHeight(position);
        return position;
    }

    public const string TowerInTheWay = "ANOTHER TOWER IS TOO CLOSE  ·  MOVE IT WITH G";
    public const string FenceInTheWay = "A FENCE IS IN THE WAY  ·  MOVE IT WITH G";
    private const string OutOfRange = "OUTSIDE THE BUILD AREA", RespawnHere = "YOU RESPAWN HERE  ·  KEEP IT CLEAR",
        TooSteep = "GROUND IS TOO STEEP", ObjectInTheWay = "THIS OBJECT IS IN THE WAY";

    /// <summary>The spot is only blocked by something the player can carry away.</summary>
    public static bool IsMovable(string reason) => reason == TowerInTheWay || reason == FenceInTheWay;

    public string BlockReason(Vector3 position, Quaternion rotation, TowerSlot moving = null) => BlockReason(position, rotation, moving, out _);

    /// <summary>Why a pad can't stand here, or null when it can. <paramref name="moving"/> = the pad being carried,
    /// <paramref name="blocker"/> = the object in the way, if it is one.</summary>
    public string BlockReason(Vector3 position, Quaternion rotation, TowerSlot moving, out GameObject blocker)
    {
        blocker = null;
        if (moving == null && pads.Count >= MaxTowers) return "TOWER LIMIT REACHED  ·  UPGRADE THE HOME BASE";
        return SpotReason(position, rotation, moving, out blocker);
    }

    /// <summary>Same as BlockReason, for the spot alone (ignores the tower limit).</summary>
    public string SpotReason(Vector3 position, Quaternion rotation, TowerSlot moving, out GameObject blocker)
    {
        blocker = null;
        if (!InRange(position)) return OutOfRange;

        foreach (TowerSlot pad in pads)
            if (pad != moving && HorizontalDistance(pad.transform.position, position) < minSpacing)
            {
                blocker = pad.Model;
                return TowerInTheWay;
            }
        foreach (Transform spot in keepClear)
            if (spot != null && HorizontalDistance(spot.position, position) < keepClearDistance)
                return RespawnHere;

        foreach (FenceSlot fence in fences)
            if (HorizontalDistance(fence.transform.position, position) < FenceHalfLength + clearSide
                && FenceTouchesPad(fence.transform.position, fence.transform.rotation, position, rotation))
            {
                blocker = fence.Model;
                return FenceInTheWay;
            }

        float half = padSide * 0.5f, ground = GroundHeight(position), low = ground, high = ground;
        for (int i = 0; i < 4; i++)
        {
            float h = GroundHeight(position + rotation * new Vector3((i & 1) == 0 ? -half : half, 0f, (i & 2) == 0 ? -half : half));
            low = Mathf.Min(low, h);
            high = Mathf.Max(high, h);
        }
        if (high - low > maxGroundStep) return TooSteep;

        Vector3 center = new Vector3(position.x, high + 1.15f, position.z);
        int count = Physics.OverlapBoxNonAlloc(center, new Vector3(half, 0.85f, half), overlaps, rotation, ~0, QueryTriggerInteraction.Collide);
        if (count == overlaps.Length) return "SOMETHING IS IN THE WAY"; // buffer full: can't tell, so refuse
        for (int i = 0; i < count; i++)
        {
            Collider hit = overlaps[i];
            if (IsNoObstacle(hit)) continue;
            TowerSlot tower = hit.GetComponentInParent<TowerSlot>();
            if (moving != null && tower == moving) continue;
            if (hit.isTrigger && tower == null) continue; // zones: fog, gather range, fence interaction...
            bool isTower = tower != null || hit.GetComponentInParent<ArrowTower>() != null;
            if (!isTower && !Touches(hit, center, new Vector3(clearSide * 0.5f, 0.85f, clearSide * 0.5f), rotation)) continue;
            blocker = tower != null ? tower.Model : hit.gameObject;
            return isTower ? TowerInTheWay : ObjectInTheWay;
        }
        return null;
    }

    // Fences have their own rule: they are thin lines that may join at the ends.
    private static bool IsNoObstacle(Collider hit) => hit is TerrainCollider || hit.GetComponentInParent<FenceSegment>() != null
        || (hit.attachedRigidbody != null && hit.attachedRigidbody.GetComponent<PlayerMovement>() != null); // walks out of the way

    private readonly Collider[] closeOverlaps = new Collider[64];

    private bool Touches(Collider target, Vector3 center, Vector3 halfExtents, Quaternion rotation)
    {
        int count = Physics.OverlapBoxNonAlloc(center, halfExtents, closeOverlaps, rotation, ~0, QueryTriggerInteraction.Ignore);
        return count == closeOverlaps.Length || Array.IndexOf(closeOverlaps, target, 0, count) >= 0;
    }

    // ---------- fences ----------

    /// <summary>Middle of the planks on the ground plan (the fence root stands a little in front of it).</summary>
    private static Vector3 PlankCenter(Vector3 root, Quaternion rotation) => root - rotation * Vector3.forward * FenceBack;

    private bool FenceTouchesPad(Vector3 fence, Quaternion fenceRotation, Vector3 pad, Quaternion padRotation)
    {
        Vector3 middle = PlankCenter(fence, fenceRotation), along = fenceRotation * Vector3.right;
        Quaternion toPad = Quaternion.Inverse(padRotation);
        float reach = clearSide * 0.5f + FenceHalfWidth;
        for (float d = -FenceHalfLength; d <= FenceHalfLength; d += FencePointGap)
        {
            Vector3 p = toPad * (middle + along * d - pad);
            if (Mathf.Abs(p.x) < reach && Mathf.Abs(p.z) < reach) return true;
        }
        return false;
    }

    private static float DistanceToPlanks(Vector3 point, Vector3 fence, Quaternion fenceRotation, float halfLength)
    {
        Vector3 middle = PlankCenter(fence, fenceRotation), along = fenceRotation * Vector3.right;
        float d = Mathf.Clamp(Vector3.Dot(point - middle, along), -halfLength, halfLength);
        return HorizontalDistance(point, middle + along * d);
    }

    /// <summary>Where a fence goes for a mouse point. Near a free end of another fence it joins that end and swings toward
    /// the mouse; otherwise it stands at the point, facing the base, turned by <paramref name="turn"/> degrees.</summary>
    public void FencePose(Vector3 point, float turn, bool join, FenceSlot moving, out Vector3 position, out Quaternion rotation)
    {
        float best = snapDistance;
        Vector3 end = default, outward = default;
        if (join)
            foreach (FenceSlot fence in fences)
            {
                if (fence == moving) continue;
                Transform t = fence.transform;
                Vector3 middle = PlankCenter(t.position, t.rotation);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 tip = middle + t.right * (side * FenceHalfLength);
                    float distance = HorizontalDistance(tip, point);
                    if (distance >= best || IsJoined(tip, fence, moving)) continue;
                    best = distance;
                    end = tip;
                    outward = t.right * side;
                }
            }

        Vector3 facing;
        if (best < snapDistance)
        {
            Vector3 along = point - end;
            along.y = 0f;
            along = best > 0.5f ? along.normalized : outward; // too close to the end to tell a direction
            Vector3 middle = end + along * FenceHalfLength;
            facing = Vector3.Cross(along, Vector3.up);
            if (Vector3.Dot(facing, Center - middle) < 0f) facing = -facing;
            point = middle + facing * FenceBack;
        }
        else
        {
            facing = Center - point;
            facing.y = 0f;
            if (facing.sqrMagnitude < 0.01f) facing = Vector3.forward;
            facing = Quaternion.Euler(0f, turn, 0f) * facing;
        }
        rotation = Quaternion.LookRotation(facing, Vector3.up);
        position = GroundPoint(point) + Vector3.up * fenceHeight;
    }

    private bool IsJoined(Vector3 tip, FenceSlot owner, FenceSlot moving)
    {
        foreach (FenceSlot other in fences)
            if (other != owner && other != moving
                && DistanceToPlanks(tip, other.transform.position, other.transform.rotation, FenceHalfLength) < 0.5f) return true;
        return false;
    }

    /// <summary>Why a fence can't stand here, or null when it can.</summary>
    public string FenceBlockReason(Vector3 position, Quaternion rotation, FenceSlot moving, ResourceManager resources, out GameObject blocker)
    {
        blocker = null;
        if (moving == null)
        {
            if (fences.Count >= maxFences) return "FENCE LIMIT REACHED";
            if (resources == null || !resources.HasResource(ResourceType.Wood, fencePrefab.WoodBuildCost)
                || !resources.HasResource(ResourceType.Scrap, fencePrefab.ScrapBuildCost)) return "NOT ENOUGH RESOURCES";
        }

        Vector3 middle = PlankCenter(position, rotation), along = rotation * Vector3.right;
        Vector3 left = middle - along * FenceHalfLength, right = middle + along * FenceHalfLength;
        if (!InRange(left) || !InRange(right)) return OutOfRange;

        float inner = FenceHalfLength - fenceEndOverlap;
        foreach (FenceSlot fence in fences)
        {
            if (fence == moving || HorizontalDistance(fence.transform.position, position) > 2f * FenceHalfLength + 1f) continue;
            for (float d = -inner; d <= inner; d += FencePointGap)
                if (DistanceToPlanks(middle + along * d, fence.transform.position, fence.transform.rotation, inner) < 2f * FenceHalfWidth)
                {
                    blocker = fence.Model;
                    return FenceInTheWay;
                }
        }
        foreach (TowerSlot pad in pads)
            if (FenceTouchesPad(position, rotation, pad.transform.position, pad.transform.rotation))
            {
                blocker = pad.Model;
                return TowerInTheWay;
            }
        foreach (Transform spot in keepClear)
            if (spot != null && DistanceToPlanks(spot.position, position, rotation, FenceHalfLength) < fenceKeepClearDistance) return RespawnHere;

        float ground = GroundHeight(middle);
        if (Mathf.Abs(GroundHeight(left) - ground) > maxGroundStep || Mathf.Abs(GroundHeight(right) - ground) > maxGroundStep) return TooSteep;

        middle.y = ground + 0.85f;
        Collider hit = Obstacle(middle, new Vector3(FenceHalfLength - 0.1f, 0.5f, FenceHalfWidth), rotation);
        if (hit == null) return null;
        blocker = hit.gameObject;
        return ObjectInTheWay;
    }

    /// <summary>Why no fence can run over this one point of ground (for the paint), or null.</summary>
    public string FenceGroundReason(Vector3 point, FenceSlot moving)
    {
        float reach = clearSide * 0.5f + FenceHalfWidth;
        foreach (TowerSlot pad in pads)
        {
            Vector3 p = Quaternion.Inverse(pad.transform.rotation) * (point - pad.transform.position);
            if (Mathf.Abs(p.x) < reach && Mathf.Abs(p.z) < reach) return TowerInTheWay;
        }
        foreach (FenceSlot fence in fences)
            if (fence != moving && DistanceToPlanks(point, fence.transform.position, fence.transform.rotation, FenceHalfLength) < 2f * FenceHalfWidth)
                return FenceInTheWay;
        foreach (Transform spot in keepClear)
            if (spot != null && HorizontalDistance(spot.position, point) < fenceKeepClearDistance) return RespawnHere;
        point.y = GroundHeight(point) + 0.85f;
        return Obstacle(point, new Vector3(FenceHalfWidth, 0.5f, FenceHalfWidth), Quaternion.identity) != null ? ObjectInTheWay : null;
    }

    // Solid things other than fences and towers, which have their own rules.
    private Collider Obstacle(Vector3 center, Vector3 halfExtents, Quaternion rotation)
    {
        int count = Physics.OverlapBoxNonAlloc(center, halfExtents, overlaps, rotation, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (!IsNoObstacle(overlaps[i]) && overlaps[i].GetComponentInParent<TowerSlot>() == null
                && overlaps[i].GetComponentInParent<ArrowTower>() == null) return overlaps[i];
        return null;
    }

    /// <summary>Builds a T1 fence and pays for it; null when the spot is refused or the resources are missing.</summary>
    public FenceSlot TryPlaceFence(Vector3 position, Quaternion rotation, PlayerInteractor player)
    {
        if (FenceBlockReason(position, rotation, null, player.ResourceManager, out _) != null) return null;
        FenceSlot fence = CreateFence(Guid.NewGuid().ToString("N"), position, rotation);
        if (!fence.TryInstallFence(player))
        {
            Remove(fence);
            return null;
        }
        OnChanged?.Invoke();
        return fence;
    }

    private FenceSlot CreateFence(string id, Vector3 position, Quaternion rotation)
    {
        FenceSlot fence = Instantiate(fencePrefab, position, rotation);
        fence.GetComponent<PersistentId>().AssignRuntimeId(id);
        fence.name = "Fence";
        fences.Add(fence);
        return fence;
    }

    // ---------- placing towers, removing ----------

    /// <summary>Places a new empty pad if the spot is allowed; null otherwise.</summary>
    public TowerSlot TryPlace(Vector3 position, Quaternion rotation)
    {
        position = Ground(position);
        if (BlockReason(position, rotation) != null) return null;
        TowerSlot pad = Create(Guid.NewGuid().ToString("N"), position, rotation);
        OnChanged?.Invoke();
        return pad;
    }

    /// <summary>Takes the pad or fence away and refunds part of what was spent on it.</summary>
    public bool Demolish(IPlacedSlot slot, ResourceManager resources)
    {
        if (resources == null || !Owns(slot)) return false;
        slot.GetRefund(out int wood, out int scrap);
        Remove(slot);
        if (wood > 0) resources.AddResource(ResourceType.Wood, wood);
        if (scrap > 0) resources.AddResource(ResourceType.Scrap, scrap);
        OnChanged?.Invoke();
        return true;
    }

    private TowerSlot Create(string id, Vector3 position, Quaternion rotation)
    {
        TowerSlot pad = Instantiate(padPrefab, position, rotation);
        pad.GetComponent<PersistentId>().AssignRuntimeId(id);
        pad.name = "TowerPad";
        pads.Add(pad);
        return pad;
    }

    private void Remove(IPlacedSlot slot)
    {
        if (slot is TowerSlot pad)
        {
            pads.Remove(pad);
            pad.RestoreTowerInternal(false, 0, 0f);
        }
        else if (slot is FenceSlot fence)
        {
            fences.Remove(fence);
            fence.RestoreFenceInternal(null, 0f);
        }
        GameObject root = slot.transform.gameObject;
        root.SetActive(false); // Destroy waits for the end of the frame; scene searches must not find it
        Destroy(root);
    }

    // ---------- day checkpoint / save ----------

    public void Capture(DayCheckpoint checkpoint)
    {
        checkpoint.baseLevel = Level;
        foreach (TowerSlot pad in pads)
        {
            ArrowTower tower = pad.CurrentTower;
            checkpoint.towerSlots[pad.PersistentSlotId] = new TowerCheckpoint
            {
                hasTower = pad.HasTower,
                tier = pad.CurrentTierNumber,
                currentHp = tower != null ? tower.CurrentHp : 0f,
                position = pad.transform.position,
                yaw = pad.transform.eulerAngles.y
            };
        }
        foreach (FenceSlot fence in fences)
            checkpoint.fenceSlots[fence.PersistentSlotId] = new FenceCheckpoint
            {
                hasFence = fence.HasFence,
                fenceData = fence.CurrentFence != null ? fence.CurrentFence.Data : null,
                currentHp = fence.CurrentFence != null ? fence.CurrentFence.CurrentHp : 0f,
                position = fence.transform.position,
                yaw = fence.transform.eulerAngles.y
            };
    }

    public void Restore(DayCheckpoint checkpoint)
    {
        for (int i = pads.Count - 1; i >= 0; i--)
            Remove(pads[i]);
        for (int i = fences.Count - 1; i >= 0; i--)
            Remove(fences[i]);

        if (BaseState != null) BaseState.baseLevel = Mathf.Clamp(checkpoint.baseLevel, 1, levels.Length);
        foreach (KeyValuePair<string, TowerCheckpoint> kv in checkpoint.towerSlots)
        {
            TowerCheckpoint saved = kv.Value;
            TowerSlot pad = Create(kv.Key, saved.position, Quaternion.Euler(0f, saved.yaw, 0f));
            pad.RestoreTowerInternal(saved.hasTower, saved.tier, saved.currentHp);
        }
        foreach (KeyValuePair<string, FenceCheckpoint> kv in checkpoint.fenceSlots)
            CreateFence(kv.Key, kv.Value.position, Quaternion.Euler(0f, kv.Value.yaw, 0f))
                .RestoreFenceInternal(kv.Value.fenceData, kv.Value.currentHp);
        OnChanged?.Invoke();
    }

    /// <summary>Where a fixed slot from before free placement stood (saves made back then hold no position).</summary>
    public bool TryGetLegacyPose(string id, out Vector3 position, out float yaw)
    {
        position = default;
        yaw = 0f;
        foreach (Transform group in new[] { legacySlots, legacyFences })
        {
            if (group == null) continue;
            foreach (PersistentId slot in group.GetComponentsInChildren<PersistentId>(true))
            {
                if (slot.Id != id) continue;
                position = GroundPoint(slot.transform.position) + Vector3.up * (group == legacyFences ? fenceHeight : padHeight);
                yaw = slot.transform.eulerAngles.y;
                return true;
            }
        }
        return false;
    }

    /// <summary>Test key only: free full-HP T1 fences where the old fixed slots stood. Does nothing once there are fences.</summary>
    public int FillWithTestFences()
    {
        if (fences.Count > 0) return 0;
        foreach (FenceSlot old in legacyFences.GetComponentsInChildren<FenceSlot>(true))
        {
            FenceSlot fence = CreateFence(Guid.NewGuid().ToString("N"),
                GroundPoint(old.transform.position) + Vector3.up * fenceHeight, old.transform.rotation);
            fence.RestoreFenceInternal(fence.FenceDataForTier(1), float.MaxValue);
        }
        OnChanged?.Invoke();
        return fences.Count;
    }

    /// <summary>Test key only: empty pads in a circle inside the fences, up to the current limit.</summary>
    public void FillWithTestPads()
    {
        for (int angle = 0; angle < 360 && pads.Count < MaxTowers; angle += 40)
            TryPlace(Center + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * TestPadRadius, Quaternion.Euler(0f, angle, 0f));
    }

    private static float GroundHeight(Vector3 position)
    {
        Terrain terrain = Terrain.activeTerrain;
        return terrain != null ? terrain.SampleHeight(position) + terrain.transform.position.y : 0f;
    }

    private static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        a.y = b.y = 0f;
        return Vector3.Distance(a, b);
    }
}
