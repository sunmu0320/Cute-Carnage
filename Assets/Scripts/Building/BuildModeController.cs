using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Day-only building with the mouse. B: click a spot, the player walks there and hammers a new tower pad (1) or
/// a finished T1 fence (2) together. G: the player lifts a tower or fence, click a spot, the player carries it there and drops it.</summary>
[RequireComponent(typeof(TowerPadRegistry))]
public class BuildModeController : MonoBehaviour
{
    public static BuildModeController Instance { get; private set; }
    public static bool IsActive => Instance != null && Instance.mode != Mode.None;
    /// <summary>Esc belongs to build mode right now (while hammering it opens the pause menu as usual).</summary>
    public static bool UsesEscape => IsActive && Instance.mode != Mode.Building;

    /// <summary>Both hands are on a tower or fence.</summary>
    public static bool IsCarrying => Instance != null && Instance.carried != null;

    [Header("Keys")]
    [SerializeField] private KeyCode buildKey = KeyCode.B;
    [SerializeField] private KeyCode moveKey = KeyCode.G;
    [SerializeField] private KeyCode rotateKey = KeyCode.R;
    [SerializeField] private KeyCode towerKey = KeyCode.Alpha1;
    [SerializeField] private KeyCode fenceKey = KeyCode.Alpha2;
    [SerializeField, Tooltip("Held: the fence doesn't join the end of another one.")] private KeyCode freeFenceKey = KeyCode.LeftControl;
    [SerializeField] private KeyCode exitKey = KeyCode.Escape;

    [Header("Preview")]
    [SerializeField, Tooltip("Transparent material that uses vertex colour (Sprites/Default).")] private Material previewMaterial;
    [SerializeField] private Color okColor = new Color(0.35f, 1f, 0.4f, 0.45f);
    [SerializeField] private Color blockedColor = new Color(1f, 0.25f, 0.2f, 0.45f);
    [SerializeField, Range(5f, 90f)] private float rotateStep = 45f;
    [SerializeField, Range(5f, 90f)] private float fenceRotateStep = 15f;
    [SerializeField, Tooltip("Ground where nothing can stand (house, props, fences).")] private Color blockedGround = new Color(0.9f, 0.12f, 0.08f, 0.38f);
    [SerializeField, Tooltip("Ground blocked by another tower or fence, which can be moved.")] private Color towerGround = new Color(1f, 0.6f, 0.05f, 0.42f);

    [Header("Carrying")]
    [SerializeField, Min(1f), Tooltip("Metres between the player and the spot while building or putting down.")] private float standOff = 2.2f;
    [SerializeField, Min(0.7f), Tooltip("Same, measured from a fence's planks.")] private float fenceStandOff = 1.3f;
    [SerializeField, Min(0f), Tooltip("Metres a carried tower is lifted off the ground.")] private float carryLift = 0.55f;
    [SerializeField, Min(0.05f)] private float liftSeconds = 0.3f;
    [SerializeField, Min(0.05f)] private float dropSeconds = 0.4f;

    [Header("Build Area Ring")]
    [SerializeField] private Color ringColor = Color.white;
    [SerializeField, Min(0.02f)] private float ringWidth = 0.18f;
    [SerializeField, Min(0.1f), Tooltip("Blinks per second.")] private float ringBlinkSpeed = 1.2f;
    [SerializeField, Range(0f, 1f), Tooltip("Faintest point of a blink.")] private float ringMinAlpha = 0.15f;

    private enum Mode { None, Placing, WalkingToBuild, Building, Holding, WalkingToDrop, Dropping }

    private const float HandHeight = 1f, NoticeSeconds = 1.5f;

    private Mode mode;
    private TowerPadRegistry registry;
    private PlayerInteractor player;
    private PlayerMovement movement;
    private PlayerGatherEquipment equipment;
    private CarryArms arms;
    private BuildOverlay overlay;
    private bool fence;                 // placing or carrying a fence, not a tower
    private float yaw;                  // fences: turn away from facing the base
    private string notice;
    private float noticeUntil;

    private Vector3 target;             // chosen spot (slot root)
    private Quaternion targetRotation;
    private TowerSlot builtPad;

    private IPlacedSlot carried;
    private Vector3 carriedFrom;
    private Quaternion carriedFromRotation;
    private float carryYaw, holdDistance, holdHalfWidth;
    private float moveTime;             // seconds into the lift or the drop

    private void Awake() => registry = GetComponent<TowerPadRegistry>();

    private void OnEnable() => Instance = this;

    private void OnDisable()
    {
        Cancel();
        if (Instance == this) Instance = null;
    }

    private void OnDestroy() => overlay?.Destroy();

    private void Start()
    {
        player = FindFirstObjectByType<PlayerInteractor>();
        if (player != null)
        {
            movement = player.GetComponent<PlayerMovement>();
            equipment = player.GetComponent<PlayerGatherEquipment>();
            arms = new CarryArms(player.WorkAnimator);
        }
        overlay = new BuildOverlay(registry, previewMaterial, ringWidth);
    }

    private bool CanAct => player != null && player.isActiveAndEnabled && !player.IsBusy && Time.timeScale > 0f
        && GameManager.Instance != null && GameManager.Instance.IsDay;

    private void Update()
    {
        if (Time.timeScale <= 0f) return; // paused: keep everything as it is
        if (mode == Mode.Building)
        {
            if (!player.IsBusy) FinishBuilding();
            return;
        }
        if (mode == Mode.Dropping) return; // LateUpdate finishes it
        if (!CanAct)
        {
            Cancel();
            return;
        }

        switch (mode)
        {
            case Mode.None:
                if (Input.GetKeyDown(buildKey)) BeginPlacing();
                // With the tower panel open, the panel handles the key for the tower it shows.
                else if (Input.GetKeyDown(moveKey) && !player.IsAnyPanelOpen && player.CurrentInteractable is IPlacedSlot near && near as Component != null)
                    BeginCarrying(near);
                break;
            case Mode.Placing:
                if (Input.GetKeyDown(exitKey) || Input.GetKeyDown(buildKey) || !registry.InRange(player.transform.position)) Cancel();
                else
                {
                    if (Input.GetKeyDown(towerKey) && fence) PickPiece(false);
                    else if (Input.GetKeyDown(fenceKey) && !fence) PickPiece(true);
                    ChooseSpot(fence ? $"1 TOWER  ·  2 <u>FENCE {registry.FenceCount}/{registry.MaxFences}</u>  ·  CLICK BUILD  ·  R TURN  ·  CTRL FREE  ·  ESC"
                        : $"1 <u>TOWER {registry.Count}/{registry.MaxTowers}</u>  ·  2 FENCE  ·  CLICK BUILD  ·  R ROTATE  ·  ESC");
                }
                break;
            case Mode.Holding:
                if (Input.GetKeyDown(exitKey)) Cancel();
                else ChooseSpot(fence ? "CLICK PUT DOWN  ·  R ROTATE  ·  CTRL FREE  ·  ESC PUT BACK" : "CLICK PUT DOWN  ·  R ROTATE  ·  ESC PUT BACK");
                break;
            case Mode.WalkingToBuild:
            case Mode.WalkingToDrop:
                ShowHint("ON THE WAY  ·  MOVE OR ESC TO STOP", null);
                if (Input.GetKeyDown(exitKey))
                {
                    movement.StopWalk();
                    ChooseAgain();
                }
                break;
        }
    }

    public void BeginPlacing()
    {
        if (mode != Mode.None || !CanAct || !registry.InRange(player.transform.position)) return;
        Enter(Mode.Placing);
        PickPiece(fence); // what was built last time
    }

    private void PickPiece(bool wantFence)
    {
        fence = wantFence;
        yaw = 0f;
        if (fence)
        {
            // The fence stands at the slot's spawn point; the prefab's own scale is kept.
            Transform spawn = registry.FencePrefab.SpawnPoint, slot = registry.FencePrefab.transform, model = registry.FencePrefab.StartingFencePrefab.transform;
            Vector3 offset = Quaternion.Inverse(slot.rotation) * (spawn.position - slot.position);
            SetGhost(model.gameObject, Matrix4x4.Translate(offset) * Matrix4x4.TRS(model.position, model.rotation, Vector3.one).inverse);
        }
        else SetGhost(registry.PadPrefab.Model, registry.PadPrefab.transform.worldToLocalMatrix);
        Repaint();
    }

    private void SetGhost(GameObject model, Matrix4x4 toRoot)
    {
        float down = 0.05f - (fence ? registry.FenceHeight : registry.PadHeight);
        if (fence) overlay.SetGhostModel(model, toRoot, new Vector3(0f, down, -TowerPadRegistry.FenceBack),
            new Vector3(2f * TowerPadRegistry.FenceHalfLength, 0.04f, 2f * TowerPadRegistry.FenceHalfWidth));
        else overlay.SetGhostModel(model, toRoot, new Vector3(0f, down, 0f), new Vector3(registry.PadSide, 0.04f, registry.PadSide));
    }

    public void BeginCarrying(IPlacedSlot slot)
    {
        if (mode != Mode.None || !CanAct || !registry.Owns(slot)) return;
        carried = slot;
        fence = slot is FenceSlot;
        carriedFrom = slot.transform.position;
        carriedFromRotation = slot.transform.rotation;
        yaw = fence ? 0f : slot.transform.eulerAngles.y;
        carryYaw = slot.transform.eulerAngles.y - player.transform.eulerAngles.y;
        if (fence) // held across the body, the nearer way round
        {
            carryYaw = Mathf.Abs(Mathf.DeltaAngle(carryYaw, 0f)) < 90f ? 0f : 180f;
            holdHalfWidth = 0.4f;
        }
        else
        {
            Vector3 half = ModelHalfSize(slot);
            holdHalfWidth = Mathf.Clamp(Mathf.Min(half.x, half.z), 0.4f, 1.3f);
        }
        holdDistance = holdHalfWidth + 0.35f;
        moveTime = 0f;
        SetGhost(slot.Model, slot.transform.worldToLocalMatrix);
        slot.SetCarried(true);
        equipment.EmptyHands();
        Enter(Mode.Holding);
    }

    /// <summary>Leaves build mode. A carried tower goes back to where it was picked up (or lands, if already on its way down).</summary>
    public void Cancel()
    {
        if (mode == Mode.None) return;
        if (mode == Mode.Dropping)
        {
            Land();
            return;
        }
        if (movement != null) movement.StopWalk();
        if (carried != null) PutDown(carriedFrom, carriedFromRotation);
        Leave();
    }

    // ---------- choosing a spot ----------

    private void ChooseSpot(string keys)
    {
        if (Input.GetKeyDown(rotateKey))
        {
            yaw += fence ? fenceRotateStep : rotateStep;
            if (!fence) Repaint();
        }
        Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
        bool hasPoint = TryGetMouseGround(out Vector3 point);
        GameObject blocker = null;
        string reason = "POINT AT THE GROUND";
        if (hasPoint && fence)
        {
            var moving = carried as FenceSlot;
            registry.FencePose(point, yaw, !Input.GetKey(freeFenceKey), moving, out point, out rotation);
            reason = registry.FenceBlockReason(point, rotation, moving, player.ResourceManager, out blocker);
        }
        else if (hasPoint)
        {
            point = registry.Ground(point);
            reason = registry.BlockReason(point, rotation, carried as TowerSlot, out blocker);
        }
        overlay.ContinuePaint();
        overlay.Show(true, hasPoint);
        overlay.SetGhostPose(point, rotation, reason == null ? okColor : blockedColor);
        overlay.SetBlocker(blocker);
        BlinkRing();
        ShowHint(keys, reason ?? (Time.time < noticeUntil ? notice : null));

        bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        if (reason != null || overUi || !Input.GetMouseButtonDown(0)) return;
        GoTo(point, rotation);
    }

    /// <summary>Sends the player to the chosen spot to build there, or to put down what is carried.</summary>
    private void GoTo(Vector3 point, Quaternion rotation)
    {
        Vector3[] path = BaseWalkPath.Find(player.transform, StandPoints(point, rotation), registry.Center, registry.BuildRadius);
        if (path == null)
        {
            notice = "NO WAY TO WALK THERE";
            noticeUntil = Time.time + NoticeSeconds;
            return;
        }
        target = point;
        targetRotation = rotation;
        mode = carried != null ? Mode.WalkingToDrop : Mode.WalkingToBuild;
        overlay.Show(false, true);
        movement.WalkPath(path, carried == null, Arrived);
    }

    /// <summary>Where the player can stand to work: around a tower, on both sides of a fence.</summary>
    private Vector3[] StandPoints(Vector3 position, Quaternion rotation)
    {
        var stands = new Vector3[fence ? 10 : 16];
        for (int i = 0; i < stands.Length; i++)
        {
            Vector3 offset = fence
                ? new Vector3(i / 2 - 2, 0f, (i % 2 == 0 ? fenceStandOff : -fenceStandOff) - TowerPadRegistry.FenceBack)
                : Quaternion.Euler(0f, i * 360f / stands.Length, 0f) * Vector3.forward * standOff;
            stands[i] = registry.GroundPoint(position + rotation * offset);
        }
        return stands;
    }

    private void Arrived(bool reached)
    {
        if (!reached)
        {
            ChooseAgain();
            return;
        }
        if (mode == Mode.WalkingToDrop)
        {
            mode = Mode.Dropping;
            moveTime = 0f;
            overlay.Show(false, false);
            movement.SetMovementLocked(true, target - player.transform.position);
            HideHint();
            return;
        }

        builtPad = null;
        mode = Mode.Building;
        HideHint();
        float halfPad = registry.PadSide * 0.45f;
        var cover = new BuildFX.Volume
        {
            bottom = registry.GroundPoint(target), rotation = targetRotation,
            halfX = fence ? TowerPadRegistry.FenceHalfLength + 0.25f : halfPad, halfZ = fence ? 0.4f : halfPad,
            height = fence ? 1.4f : 1.3f, isTower = !fence
        };
        bool started = player.StartSiteWork(cover, () =>
        {
            if (fence)
            {
                FenceSlot placed = registry.TryPlaceFence(target, targetRotation, player);
                return placed != null ? placed.Model.transform : null;
            }
            builtPad = registry.TryPlace(target, targetRotation);
            return builtPad != null ? builtPad.transform : null;
        });
        if (!started) ChooseAgain();
    }

    private void ChooseAgain()
    {
        mode = carried != null ? Mode.Holding : Mode.Placing;
        Repaint();
    }

    private void FinishBuilding()
    {
        if (fence && CanAct) // straight on to the next one
        {
            ChooseAgain();
            return;
        }
        TowerSlot pad = builtPad;
        builtPad = null;
        Leave();
        if (pad != null && CanAct) player.OpenStructureActionPanel(pad); // the tower itself is built from here
    }

    // ---------- the tower or fence in the player's hands ----------

    private void LateUpdate()
    {
        if (carried == null || Time.timeScale <= 0f) return;
        moveTime += Time.deltaTime;

        Transform body = player.transform;
        Vector3 feet = registry.GroundPoint(body.position);
        Vector3 held = feet + body.forward * holdDistance + Vector3.up * ((fence ? registry.FenceHeight : registry.PadHeight) + carryLift);
        Quaternion heldRotation = Quaternion.Euler(0f, body.eulerAngles.y + carryYaw, 0f);
        if (mode == Mode.Dropping)
        {
            float t = Mathf.Clamp01(moveTime / dropSeconds);
            Vector3 position = Vector3.Lerp(held, target, Mathf.SmoothStep(0f, 1f, t * 1.4f));
            position.y = Mathf.Lerp(held.y, target.y, t * t * t); // carried over first, then falls the last bit
            carried.SetPose(position, Quaternion.Slerp(heldRotation, targetRotation, t * 1.4f));
        }
        else
        {
            float t = Mathf.SmoothStep(0f, 1f, moveTime / liftSeconds);
            carried.SetPose(Vector3.Lerp(carriedFrom, held, t), Quaternion.Slerp(carriedFromRotation, heldRotation, t));
        }

        Vector3 center = carried.transform.position;
        center.y = feet.y + HandHeight + (center.y - held.y);
        Vector3 toBody = body.position - center;
        toBody.y = 0f;
        Vector3 near = center + toBody.normalized * holdHalfWidth * 0.8f, side = body.right * Mathf.Min(0.45f, holdHalfWidth * 0.7f);
        arms.Reach(near - side, near + side);

        if (mode == Mode.Dropping && moveTime >= dropSeconds) Land();
    }

    private void Land()
    {
        GameObject landed = carried.Model;
        PutDown(target, targetRotation);
        movement.SetMovementLocked(false);
        Leave();
        BuildFX.PlayLanding(registry.GroundPoint(target), registry.PadSide * 0.5f, landed != null ? landed.transform : null);
    }

    private void PutDown(Vector3 position, Quaternion rotation)
    {
        carried.SetPose(position, rotation);
        carried.SetCarried(false);
        carried = null;
        if (equipment != null) equipment.Unequip();
    }

    private static Vector3 ModelHalfSize(IPlacedSlot pad)
    {
        if (pad.Model == null) return Vector3.one * 0.5f;
        var bounds = new Bounds(pad.transform.position, Vector3.zero);
        foreach (Renderer r in pad.Model.GetComponentsInChildren<Renderer>())
            if (r is MeshRenderer || r is SkinnedMeshRenderer) bounds.Encapsulate(r.bounds);
        return bounds.extents;
    }

    // ---------- shared ----------

    private void Enter(Mode next)
    {
        mode = next;
        noticeUntil = 0f;
        player.CloseStructureActionPanel();
        if (HomeBasePanelUI.Instance != null) HomeBasePanelUI.Instance.Close();
        if (RemoveConfirmUI.Instance != null) RemoveConfirmUI.Instance.Close();
        Repaint();
    }

    private void Leave()
    {
        mode = Mode.None;
        overlay?.Show(false, false);
        HideHint();
    }

    private void Repaint()
    {
        Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
        var movingFence = carried as FenceSlot;
        var movingPad = carried as TowerSlot;
        if (fence) overlay.Paint(p => registry.FenceGroundReason(p, movingFence), blockedGround, towerGround);
        else overlay.Paint(p => registry.SpotReason(p, rotation, movingPad, out _), blockedGround, towerGround);
    }

    private void BlinkRing()
    {
        Color c = ringColor;
        c.a *= Mathf.Lerp(ringMinAlpha, 1f, 0.5f + 0.5f * Mathf.Cos(Time.time * ringBlinkSpeed * 2f * Mathf.PI));
        overlay.SetRingColor(c);
    }

    private static void ShowHint(string keys, string reason)
    {
        if (BuildHintUI.Instance != null) BuildHintUI.Instance.Show(keys, reason);
    }

    private static void HideHint()
    {
        if (BuildHintUI.Instance != null) BuildHintUI.Instance.Hide();
    }

    private bool TryGetMouseGround(out Vector3 point)
    {
        point = default;
        Camera cam = Camera.main;
        Terrain terrain = Terrain.activeTerrain;
        if (cam == null || terrain == null
            || !terrain.GetComponent<TerrainCollider>().Raycast(cam.ScreenPointToRay(Input.mousePosition), out RaycastHit hit, 500f))
            return false;
        point = hit.point;
        return true;
    }
}
