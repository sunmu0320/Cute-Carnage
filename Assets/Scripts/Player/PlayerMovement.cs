using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class PlayerMovement : MonoBehaviour
{
    public enum RotationMode
    {
        Smooth,
        Instant
    }

    [Header("Movement")]
    [Tooltip("Units per second the player moves.")]
    public float moveSpeed = 5f;
    [Tooltip("Multiplier applied to move speed while sprint key is held.")]
    public float sprintMultiplier = 1.5f;

    [Header("Rotation")]
    [Tooltip("How fast the player rotates toward the move direction.")]
    public float rotationSpeed = 10f;
    [Tooltip("Choose smooth interpolation or instant snap for yaw rotation.")]
    public RotationMode rotationMode = RotationMode.Smooth;

    [Header("Animation")]
    [Tooltip("Animator that receives the MoveBlend parameter. Auto-found in children if left empty.")]
    public Animator animator;
    [Tooltip("Animator float parameter used by the locomotion blend tree.")]
    public string moveBlendParameter = "MoveBlend";
    [Tooltip("Smoothing time for MoveBlend changes.")]
    public float moveBlendSmoothTime = 0.1f;
    [Tooltip("Blend value used when moving via keyboard.")]
    public float walkBlendValue = 0.5f;
    [Tooltip("Blend value used when running via keyboard.")]
    public float runBlendValue = 1f;
    [Tooltip("Hold this key while moving to request run blend on keyboard.")]
    public KeyCode runKey = KeyCode.LeftShift;

    private Rigidbody rb;
    private PlayerAutoCombat autoCombat;
    private float currentMoveBlend;
    private float moveBlendVelocity;
    private bool isMovementLocked;

    // Cached physics input variables for FixedUpdate
    private Vector3 movementInput;
    private float movementSpeed;
    private bool hasMovementInput;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        
        // Ensure Rigidbody is set up correctly for physics movement
        rb.isKinematic = false;
        rb.useGravity = true;
        rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

        if (animator == null)
            animator = GetComponentInChildren<Animator>();
        autoCombat = GetComponent<PlayerAutoCombat>();
    }

    // Update is called once per frame
    void Update()
    {
        if (isMovementLocked)
        {
            UpdateAnimation(Vector2.zero, false, false, false);
            movementInput = Vector3.zero;
            hasMovementInput = false;
            Rotate(lockedFacing); // e.g. turn toward the resource being gathered (zero = keep facing)
            return;
        }

        if (walkPath != null)
        {
            FollowPath();
            return;
        }

        // Read input axes.
        float inputX = Input.GetAxis("Horizontal");
        float inputY = Input.GetAxis("Vertical");

        // Convert the 2D input into a 3D direction on the XZ plane.
        Vector2 input = new Vector2(inputX, inputY);

        // Normalize so diagonal movement isn't faster than straight movement.
        if (input.sqrMagnitude > 1f)
            input.Normalize();

        Vector3 moveDir = new Vector3(input.x, 0f, input.y);
        hasMovementInput = moveDir.sqrMagnitude >= 0.0001f;

        bool keyboardMovePressed =
            Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.D) ||
            Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.RightArrow);
        bool runPressed = Input.GetKey(runKey);

        UpdateAnimation(input, hasMovementInput, keyboardMovePressed, runPressed);

        if (hasMovementInput)
        {
            movementInput = moveDir;
            movementSpeed = runPressed ? moveSpeed * sprintMultiplier : moveSpeed;
        }
        else
        {
            movementInput = Vector3.zero;
        }

        // With a target in range the body turns toward it (movement still follows input); otherwise it faces
        // the move direction.
        Rotate(autoCombat != null && autoCombat.TryGetFacingDirection(out Vector3 toTarget) ? toTarget : moveDir);
    }

    // ---------- walking on its own (building, carrying) ----------

    const float CornerReach = 0.2f, StuckSeconds = 0.75f, StuckDistance = 0.2f;
    Vector3[] walkPath;
    int walkCorner;
    bool walkRuns;
    float stuckTimer;
    Vector3 stuckFrom;
    System.Action<bool> walkDone;

    /// <summary>Walks along the corners. done(true) on arrival; done(false) if the player presses a move key or gets stuck.</summary>
    public void WalkPath(Vector3[] corners, bool run, System.Action<bool> done)
    {
        walkPath = corners;
        walkCorner = 0;
        walkRuns = run;
        walkDone = done;
        stuckTimer = 0f;
        stuckFrom = transform.position;
    }

    /// <summary>Stops without calling done.</summary>
    public void StopWalk()
    {
        if (walkPath == null) return;
        walkPath = null;
        walkDone = null;
        movementInput = Vector3.zero;
        hasMovementInput = false;
    }

    void EndWalk(bool arrived)
    {
        System.Action<bool> done = walkDone;
        StopWalk();
        done?.Invoke(arrived);
    }

    void FollowPath()
    {
        if (Input.GetAxisRaw("Horizontal") != 0f || Input.GetAxisRaw("Vertical") != 0f)
        {
            EndWalk(false);
            return;
        }

        Vector3 toCorner = walkPath[walkCorner] - transform.position;
        toCorner.y = 0f;
        while (toCorner.magnitude < CornerReach)
        {
            if (++walkCorner >= walkPath.Length)
            {
                EndWalk(true);
                return;
            }
            toCorner = walkPath[walkCorner] - transform.position;
            toCorner.y = 0f;
        }

        stuckTimer += Time.deltaTime;
        if (stuckTimer >= StuckSeconds)
        {
            if ((transform.position - stuckFrom).magnitude < StuckDistance)
            {
                EndWalk(false);
                return;
            }
            stuckTimer = 0f;
            stuckFrom = transform.position;
        }

        movementInput = toCorner.normalized;
        movementSpeed = walkRuns ? moveSpeed * sprintMultiplier : moveSpeed;
        hasMovementInput = true;
        UpdateAnimation(Vector2.up, true, true, walkRuns);
        Rotate(movementInput);
    }

    void FixedUpdate()
    {
        if (hasMovementInput && !isMovementLocked)
        {
            // Move using physics sweeps so walls block movement
            Vector3 targetPosition = rb.position + movementInput * movementSpeed * Time.fixedDeltaTime;
            rb.MovePosition(targetPosition);
        }
    }

    /// <summary>Locks movement. faceDirection (XZ) makes the body turn toward it while locked; zero keeps the current facing.</summary>
    public void SetMovementLocked(bool locked, Vector3 faceDirection = default)
    {
        isMovementLocked = locked;
        faceDirection.y = 0f;
        lockedFacing = locked ? faceDirection : Vector3.zero;
    }

    Vector3 lockedFacing;

    void UpdateAnimation(Vector2 input, bool isMoving, bool keyboardMovePressed, bool runPressed)
    {
        float targetMoveBlend;
        if (!isMoving)
        {
            targetMoveBlend = 0f;
        }
        else if (keyboardMovePressed)
        {
            targetMoveBlend = runPressed ? runBlendValue : walkBlendValue;
        }
        else
        {
            // Joystick/analog movement maps proportionally from center (0) to full input (100).
            targetMoveBlend = Mathf.Clamp01(input.magnitude) * runBlendValue;
            if (runPressed)
                targetMoveBlend = runBlendValue;
        }

        currentMoveBlend = Mathf.SmoothDamp(currentMoveBlend, targetMoveBlend, ref moveBlendVelocity, moveBlendSmoothTime);
        // Preserve damping through the transition, then settle at idle.
        if (targetMoveBlend == 0f && Mathf.Abs(currentMoveBlend) < 0.001f)
        {
            currentMoveBlend = 0f;
            moveBlendVelocity = 0f;
        }
        if (animator != null && !string.IsNullOrEmpty(moveBlendParameter))
            animator.SetFloat(moveBlendParameter, currentMoveBlend);
    }

    void Rotate(Vector3 moveDir)
    {
        if (moveDir.sqrMagnitude < 0.0001f)
            return;

        // Rotate the player root toward movement using yaw only.
        Quaternion targetRotation = Quaternion.LookRotation(moveDir, Vector3.up);
        Quaternion yawOnlyTarget = Quaternion.Euler(0f, targetRotation.eulerAngles.y, 0f);

        if (rotationMode == RotationMode.Instant)
        {
            transform.rotation = yawOnlyTarget;
            rb.rotation = yawOnlyTarget;
        }
        else
        {
            // Smoothly interpolate current transform rotation toward the target yaw.
            // Using transform.rotation ensures we update every rendering frame smoothly without stutter.
            float t = Mathf.Clamp01(rotationSpeed * Time.deltaTime);
            Quaternion newRotation = Quaternion.Slerp(transform.rotation, yawOnlyTarget, t);
            transform.rotation = newRotation;
            rb.rotation = newRotation; // Sync to Rigidbody immediately so physics and rendering are in step
        }
    }
}
