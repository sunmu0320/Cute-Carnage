using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Quarter-view camera that follows the target's position. Yaw stays at the editor rotation's yaw;
/// the mouse wheel zooms between near / default / far rigs (distance + elevation), so zooming in tilts
/// toward the character's front and zooming out looks down on the whole area.
/// Recording helper: freeCamKey toggles a free camera that still follows the target but lets the mouse
/// zoom (wheel), orbit (right drag) and pan (middle drag). Toggling off restores the zoom view.
/// Uses unscaled time/mouse deltas, so it also works while the pause menu holds timeScale at 0.
/// </summary>
public class CameraFollow : MonoBehaviour
{
    [Header("Target")]
    public Transform target; // Assign the player root to follow.

    [Header("Zoom (x = distance m, y = elevation deg above the ground behind the target)")]
    [SerializeField] private Vector2 nearRig = new Vector2(6f, 35f);
    [SerializeField] private Vector2 defaultRig = new Vector2(18.7f, 74.5f);
    [SerializeField] private Vector2 farRig = new Vector2(35f, 78f);
    [Tooltip("Zoom steps per wheel notch (0 = near, 1 = default, 2 = far).")]
    [SerializeField] private float wheelZoomStep = 0.2f;
    [SerializeField] private float rigSmoothTime = 0.2f;
    [Tooltip("Target's feet sit this fraction of the screen height below the center, at every zoom.")]
    [SerializeField, Range(0f, 0.4f)] private float screenBelowCenter = 0.1f;

    [Header("Look-Ahead")]
    [Tooltip("How far (m) the view leads the target when it moves at Full Speed, by phase. 0 = off.")]
    [SerializeField] private float lookAheadDay = 2.5f;
    [SerializeField] private float lookAheadNight = 0f;
    [Tooltip("Target speed (m/s) that gives the full lead (player walk speed is 5).")]
    [SerializeField] private float lookAheadFullSpeed = 5f;
    [Tooltip("Seconds to ease the lead in and out; higher = needs a longer steady run, ignores quick turns.")]
    [SerializeField] private float lookAheadSmoothTime = 0.8f;

    [Header("Audio Listener")]
    [Tooltip("The scene's AudioListener on its own object (not the camera). Kept at the target's head facing the camera's yaw, so zoom never changes loudness and screen-left sounds play on the left.")]
    [SerializeField] private Transform audioListener;
    [SerializeField] private float listenerHeight = 1.5f;

    [Header("Free Camera (recording)")]
    [SerializeField] private KeyCode freeCamKey = KeyCode.F8;
    [SerializeField] private float zoomSpeed = 0.15f;
    [Tooltip("Seconds to ease toward the wheel's target distance (higher = smoother/slower).")]
    [SerializeField] private float zoomSmoothTime = 0.25f;
    [SerializeField] private float orbitSpeed = 0.25f;  // degrees per mouse pixel
    [SerializeField] private float panSpeed = 0.002f;   // world units per pixel per unit of distance
    [SerializeField] private Vector2 distanceRange = new Vector2(3f, 80f);

    [Header("Structure Hit Kick")]
    [Tooltip("Kick strength per hit (fraction of Kick Distance) by what was hit.")]
    [SerializeField, Range(0f, 1f)] private float baseCoreShake = 0.6f;
    [SerializeField, Range(0f, 1f)] private float towerShake = 0.45f;
    [SerializeField, Range(0f, 1f)] private float fenceShake = 0.35f;
    [Tooltip("Hits within the first distance (m) from the target kick fully, beyond the second not at all.")]
    [SerializeField] private Vector2 shakeDistance = new Vector2(10f, 30f);
    [Tooltip("One structure kicks the camera at most once per this many seconds, however many zombies hit it.")]
    [SerializeField] private float shakeCooldownPerStructure = 0.5f;
    [Tooltip("Any structure hit kicks the camera at most once per this many seconds.")]
    [SerializeField] private float kickGlobalCooldown = 0.15f;
    [Tooltip("Camera move (m) for a strength-1 hit, along the hit direction (attacker -> structure).")]
    [SerializeField] private float kickDistance = 0.3f;
    [Tooltip("Seconds to snap out to the kick, then seconds to ease back to the rest position.")]
    [SerializeField] private float kickOutTime = 0.05f;
    [SerializeField] private float kickReturnTime = 0.2f;

    /// <summary>Settings toggle; read from PlayerPrefs on Awake, set by SettingsPanelUI.</summary>
    public static bool ShakeEnabled = true;

    private Vector3 lookAheadOffset, lookAheadVelocity, lastTargetPosition;
    private float lookAheadAmount;
    private GameManager phaseSource;
    private Vector3 kickFrom, kickPeak;
    private float kickStartTime = float.NegativeInfinity, nextGlobalKickTime;
    private readonly System.Collections.Generic.Dictionary<int, float> nextShakeTime = new System.Collections.Generic.Dictionary<int, float>();

    // Cinematic focus (end-of-game scenes): eases from the player's view to a fixed spot until ClearFocus().
    private bool focused;
    private Vector3 focusPoint;
    private Vector2 focusRig;
    private float focusBelowCenter, focusSeconds, focusStartTime;

    private float fixedYaw;
    private Camera cam;
    private float zoom = 1f, targetZoom = 1f, zoomStepVelocity;
    private bool freeCam;
    private Vector3 pivotOffset; // look-at point relative to the target
    private float distance, targetDistance, zoomVelocity, yaw, pitch;
    private Vector3 lastMouse;

    void Awake()
    {
        // The editor rotation's yaw is kept forever; pitch comes from the zoom rigs.
        fixedYaw = transform.eulerAngles.y;
        cam = GetComponent<Camera>();
        ShakeEnabled = SettingsPanelUI.SavedScreenShake;
    }

    private static CameraFollow active;

    void Start()
    {
        // After every Awake, so GameManager.Instance exists. Phase is applied once per change, not polled.
        phaseSource = GameManager.Instance;
        if (phaseSource != null)
            phaseSource.OnPhaseChanged += HandlePhaseChanged;
        HandlePhaseChanged(phaseSource != null ? phaseSource.CurrentPhase : GameManager.GamePhase.Day);
        if (target != null)
            lastTargetPosition = target.position;
    }

    void OnDestroy()
    {
        if (phaseSource != null)
            phaseSource.OnPhaseChanged -= HandlePhaseChanged;
    }

    private void HandlePhaseChanged(GameManager.GamePhase phase)
    {
        lookAheadAmount = phase == GameManager.GamePhase.Night ? lookAheadNight : lookAheadDay;
    }

    void OnEnable()
    {
        active = this;
        StructureDamageEvents.Damaged += OnStructureDamaged;
    }

    void OnDisable()
    {
        if (active == this)
            active = null;
        StructureDamageEvents.Damaged -= OnStructureDamaged;
    }

    /// <summary>One-off downward kick from a world event (e.g. a tree hitting the ground), faded by distance like structure hits.</summary>
    public static void Shake(Vector3 worldPosition, float strength)
    {
        if (active == null || !ShakeEnabled || active.target == null)
            return;

        active.Kick(Vector3.down, strength * active.DistanceFade(worldPosition));
    }

    /// <summary>Moves the view to a fixed spot and rig (x = distance, y = elevation) over the given seconds.</summary>
    public static void Focus(Vector3 point, Vector2 rig, float belowCenter, float seconds)
    {
        if (active == null)
            return;

        active.focused = true;
        active.focusPoint = point;
        active.focusRig = rig;
        active.focusBelowCenter = belowCenter;
        active.focusSeconds = Mathf.Max(0.01f, seconds);
        active.focusStartTime = Time.unscaledTime;
    }

    /// <summary>Back to following the target at once (the retry teleports the player anyway).</summary>
    public static void ClearFocus()
    {
        if (active != null)
            active.focused = false;
    }

    private void OnStructureDamaged(Component structure, Vector3 hitDirection)
    {
        if (!ShakeEnabled || target == null || structure == null || Time.time < nextGlobalKickTime)
            return;

        int id = structure.GetInstanceID();
        if (nextShakeTime.TryGetValue(id, out float next) && Time.time < next)
            return;
        nextShakeTime[id] = Time.time + shakeCooldownPerStructure;
        nextGlobalKickTime = Time.time + kickGlobalCooldown;

        // Unknown attacker (debug damage): kick toward the structure instead.
        if (hitDirection == Vector3.zero)
            hitDirection = Vector3.ProjectOnPlane(structure.transform.position - target.position, Vector3.up).normalized;
        if (hitDirection == Vector3.zero)
            hitDirection = Vector3.down;

        float strength = structure is BaseCore ? baseCoreShake : structure is ArrowTower ? towerShake : fenceShake;
        Kick(hitDirection, strength * DistanceFade(structure.transform.position));
    }

    private float DistanceFade(Vector3 worldPosition)
    {
        float d = Vector3.Distance(worldPosition, target.position);
        return 1f - Mathf.InverseLerp(shakeDistance.x, shakeDistance.y, d);
    }

    // Each kick starts from wherever the previous one has the camera now, so kicks never stack or cancel.
    private void Kick(Vector3 direction, float strength)
    {
        if (strength <= 0f)
            return;
        kickFrom = KickOffset();
        kickPeak = direction * (strength * kickDistance);
        kickStartTime = Time.time;
    }

    // Decorative offset while a kick plays (rule 6 exception like the HUD clouds: no state polling).
    private Vector3 KickOffset()
    {
        float t = Time.time - kickStartTime;
        if (t < kickOutTime)
            return Vector3.Lerp(kickFrom, kickPeak, Mathf.Sin(t / kickOutTime * Mathf.PI * 0.5f)); // ease-out snap
        t -= kickOutTime;
        if (t < kickReturnTime)
            return kickPeak * (1f - Mathf.SmoothStep(0f, 1f, t / kickReturnTime));
        return Vector3.zero;
    }

    void LateUpdate()
    {
        if (target == null)
            return;

        if (Input.GetKeyDown(freeCamKey))
            ToggleFreeCam();

        if (freeCam)
        {
            UpdateFreeCam();
        }
        else
        {
            UpdateZoomCam();
        }

        if (audioListener != null)
        {
            audioListener.SetPositionAndRotation(
                target.position + Vector3.up * listenerHeight,
                Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
        }
    }

    private void UpdateZoomCam()
    {
        // Wheel is ignored over UI (panel scroll views) and while paused.
        float scroll = Input.mouseScrollDelta.y;
        if (scroll != 0f && Time.timeScale > 0f
            && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
            targetZoom = Mathf.Clamp(targetZoom - scroll * wheelZoomStep, 0f, 2f);
        zoom = Mathf.SmoothDamp(zoom, targetZoom, ref zoomStepVelocity, rigSmoothTime, Mathf.Infinity, Time.unscaledDeltaTime);

        Vector2 rig = zoom < 1f ? Vector2.Lerp(nearRig, defaultRig, zoom) : Vector2.Lerp(defaultRig, farRig, zoom - 1f);

        // Lead toward where the target has been moving; fades out toward far zoom (already sees enough).
        if (Time.deltaTime > 0f)
        {
            Vector3 velocity = Vector3.ProjectOnPlane(target.position - lastTargetPosition, Vector3.up) / Time.deltaTime;
            float lead = lookAheadAmount * (1f - Mathf.Clamp01(zoom - 1f));
            Vector3 desired = Vector3.ClampMagnitude(velocity / lookAheadFullSpeed, 1f) * lead;
            lookAheadOffset = Vector3.SmoothDamp(lookAheadOffset, desired, ref lookAheadVelocity, lookAheadSmoothTime);
        }
        lastTargetPosition = target.position;

        Vector3 center = target.position + lookAheadOffset;
        float below = screenBelowCenter;
        if (focused)
        {
            float k = Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - focusStartTime) / focusSeconds);
            center = Vector3.Lerp(center, focusPoint, k);
            rig = Vector2.Lerp(rig, focusRig, k);
            below = Mathf.Lerp(below, focusBelowCenter, k);
        }

        // Sit back along the elevation ray, then tilt up so the feet land screenBelowCenter under the center.
        Vector3 back = Quaternion.Euler(rig.y, fixedYaw, 0f) * Vector3.back;
        float halfFov = (cam != null ? cam.fieldOfView : 60f) * 0.5f * Mathf.Deg2Rad;
        float tiltUp = Mathf.Atan(2f * below * Mathf.Tan(halfFov)) * Mathf.Rad2Deg;
        Quaternion rotation = Quaternion.Euler(rig.y - tiltUp, fixedYaw, 0f);

        transform.SetPositionAndRotation(center + back * rig.x + KickOffset(), rotation);
    }

    private void ToggleFreeCam()
    {
        freeCam = !freeCam;
        if (!freeCam)
            return;

        // Start from the current zoom view with no jump: orbit the point the camera is looking at.
        distance = targetDistance = Mathf.Clamp(Vector3.Distance(transform.position, target.position), distanceRange.x, distanceRange.y);
        zoomVelocity = 0f;
        pivotOffset = transform.position - target.position + transform.forward * distance;
        Vector3 euler = transform.eulerAngles;
        yaw = euler.y;
        pitch = euler.x;
        lastMouse = Input.mousePosition;
    }

    private void UpdateFreeCam()
    {
        Vector3 mouseDelta = Input.mousePosition - lastMouse;
        lastMouse = Input.mousePosition;

        float scroll = Input.mouseScrollDelta.y;
        if (scroll != 0f)
            targetDistance = Mathf.Clamp(targetDistance * (1f - scroll * zoomSpeed), distanceRange.x, distanceRange.y);
        distance = Mathf.SmoothDamp(distance, targetDistance, ref zoomVelocity, zoomSmoothTime, Mathf.Infinity, Time.unscaledDeltaTime);

        if (Input.GetMouseButton(1))
        {
            yaw += mouseDelta.x * orbitSpeed;
            pitch = Mathf.Clamp(pitch - mouseDelta.y * orbitSpeed, 5f, 89f);
        }

        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        if (Input.GetMouseButton(2))
        {
            // Pan on the ground plane relative to the current view.
            Vector3 right = rotation * Vector3.right;
            Vector3 forward = Vector3.ProjectOnPlane(rotation * Vector3.forward, Vector3.up).normalized;
            pivotOffset -= (right * mouseDelta.x + forward * mouseDelta.y) * panSpeed * distance;
        }

        Vector3 pivot = target.position + pivotOffset;
        transform.SetPositionAndRotation(pivot - rotation * Vector3.forward * distance, rotation);
    }
}
