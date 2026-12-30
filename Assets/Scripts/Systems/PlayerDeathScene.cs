using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>What the world does while "YOU DIED" comes up: the player falls, the camera moves in, colour drains, and
/// the nearest zombies walk over - the first few bite, the rest close a ring. GameManager has already frozen the zombies,
/// so this only moves them and plays clips over their Animator (PlayableGraph); the Zombie script is not involved.
/// Runs only for GameOverCause.PlayerDied and undoes everything when the phase changes (Retry destroys the zombies).</summary>
public class PlayerDeathScene : MonoBehaviour
{
    [Header("Clips")]
    [SerializeField] private AnimationClip fallClip;
    [SerializeField] private AnimationClip biteClip;
    [SerializeField] private AnimationClip walkClip;
    [SerializeField] private float fallSpeed = 1.4f;
    [Tooltip("Both lying clips keep the hips at the origin, half in the ground; the body is raised this much (m).")]
    [SerializeField] private float lyingLift = 0.45f;
    [Tooltip("Seconds of the fall clip between which the body reaches the ground.")]
    [SerializeField] private Vector2 fallLanding = new Vector2(1.45f, 1.9f);

    [Header("Zombies")]
    [SerializeField] private int biters = 3;
    [SerializeField] private int watchers = 9;
    [Tooltip("Only zombies this close (m) come over.")]
    [SerializeField] private float callRadius = 22f;
    [SerializeField] private float walkSpeed = 2.4f;
    [Tooltip("Distance (m) from the body: biters, then the nearest and farthest watcher.")]
    [SerializeField] private float biteDistance = 1.35f;
    [SerializeField] private Vector2 ringDistance = new Vector2(3f, 4.6f);

    [Header("Camera (x = distance m, y = elevation deg)")]
    [SerializeField] private Vector2 cameraRig = new Vector2(8.5f, 45f);
    [SerializeField, Range(0f, 0.4f)] private float screenBelowCenter = 0.15f;
    [SerializeField] private float cameraSeconds = 2.5f;

    [Header("Look")]
    [SerializeField, Range(-100f, 0f)] private float saturation = -45f;
    [SerializeField] private Color tint = new Color(1f, 0.82f, 0.8f);
    [Tooltip("Lamp above the body so it stays readable at night.")]
    [SerializeField] private float lampIntensity = 45f;
    [SerializeField] private float lookSeconds = 1.5f;

    private class Actor
    {
        public Transform body;
        public Vector3 goal;
        public bool bites;
        public bool arrived;
        public float offset;
        public Transform visual;
        public Vector3 visualRest;
        public AnimationClipPlayable walk, bite;
        public AnimationMixerPlayable mixer;
        public float biteBlend;
    }

    private readonly List<Actor> actors = new List<Actor>();
    private PlayerHealth player;
    private Animator playerAnimator;
    private Vector3 playerVisualRest;
    private Rigidbody playerBody;
    private RigidbodyConstraints playerConstraints;
    private PlayableGraph graph;
    private Volume volume;
    private VolumeProfile profile;
    private Light lamp;
    private bool playing;

    private void Start()
    {
        player = FindFirstObjectByType<PlayerHealth>();
        if (player == null || GameManager.Instance == null)
            return;

        player.onDeath.AddListener(HandleDeath);
        GameManager.Instance.OnPhaseChanged += HandlePhaseChanged;
    }

    private void OnDestroy()
    {
        if (player != null)
            player.onDeath.RemoveListener(HandleDeath);
        if (GameManager.Instance != null)
            GameManager.Instance.OnPhaseChanged -= HandlePhaseChanged;
        Stop();
    }

    private void HandleDeath() => StartCoroutine(Play());

    private void HandlePhaseChanged(GameManager.GamePhase phase)
    {
        if (phase != GameManager.GamePhase.GameOver)
            Stop();
    }

    private IEnumerator Play()
    {
        yield return null; // GameManager hears the same event; let it settle the phase and freeze the zombies first
        GameManager game = GameManager.Instance;
        if (playing || game == null || !game.IsGameOver || game.LastGameOverCause != GameManager.GameOverCause.PlayerDied)
            yield break;

        playing = true;
        Vector3 center = player.transform.position;
        graph = PlayableGraph.Create("PlayerDeathScene");
        graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);

        playerBody = player.GetComponent<Rigidbody>();
        if (playerBody != null) // the crowd must not push the body around
        {
            playerConstraints = playerBody.constraints;
            playerBody.constraints = RigidbodyConstraints.FreezeAll;
        }
        playerAnimator = player.GetComponentInChildren<Animator>();
        if (playerAnimator != null)
        {
            playerVisualRest = playerAnimator.transform.localPosition;
            AnimationClipPlayable fall = AnimationClipPlayable.Create(graph, fallClip);
            fall.SetSpeed(fallSpeed);
            Drive(playerAnimator, fall);
        }

        CollectZombies(center);
        graph.Play();
        CameraFollow.Focus(center, cameraRig, screenBelowCenter, cameraSeconds);
        CreateLook(center);

        bool attacked = actors.Count > 0; // starving to death leaves no blood
        float bloodAt = 0.35f;
        int splashes = 0;
        for (float t = 0f; ; t += Time.deltaTime)
        {
            float look = Mathf.SmoothStep(0f, 1f, t / lookSeconds);
            volume.weight = look;
            lamp.intensity = lampIntensity * look;
            if (playerAnimator != null)
                playerAnimator.transform.localPosition = playerVisualRest + Vector3.up * (lyingLift * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(fallLanding.x, fallLanding.y, t * fallSpeed)));
            foreach (Actor actor in actors)
                Move(actor, center);

            if (attacked && splashes < 5 && t >= bloodAt)
            {
                Vector3 side = Quaternion.Euler(0f, splashes * 137f, 0f) * Vector3.forward;
                BloodGroundStains.Spray(center, side, true);
                BloodHitFX.PlayDeath(center + Vector3.up * (splashes == 0 ? 0.9f : 0.3f), side + Vector3.up);
                bloodAt += 0.75f;
                splashes++;
            }
            yield return null;
        }
    }

    private void Drive(Animator animator, Playable source)
    {
        animator.fireEvents = false; // no footsteps or attack hits from these clips
        AnimationPlayableOutput.Create(graph, animator.name, animator).SetSourcePlayable(source);
    }

    private void CollectZombies(Vector3 center)
    {
        var near = new List<Zombie>();
        foreach (Zombie zombie in Zombie.Active)
        {
            if (!zombie.IsDead && !zombie.IsEmerging && (zombie.transform.position - center).sqrMagnitude < callRadius * callRadius)
                near.Add(zombie);
        }
        near.Sort((a, b) => (a.transform.position - center).sqrMagnitude.CompareTo((b.transform.position - center).sqrMagnitude));

        // Fences, towers and buildings stop them; other zombies and the body don't.
        int wall = ~LayerMask.GetMask("Zombie", "VFXVolume", "Ignore Raycast", "UI");
        foreach (Zombie zombie in near)
        {
            if (actors.Count >= biters + watchers)
                break;

            Vector3 from = zombie.transform.position;
            Vector3 out_ = Vector3.ProjectOnPlane(from - center, Vector3.up).normalized;
            if (out_ == Vector3.zero)
                out_ = Vector3.forward;
            bool bites = actors.Count < biters;
            // Biters spread evenly round the body from the first one; watchers keep their own direction.
            if (bites && actors.Count > 0)
                out_ = Quaternion.Euler(0f, 360f / biters * actors.Count, 0f) * Vector3.ProjectOnPlane(actors[0].goal - center, Vector3.up).normalized;
            float distance = bites ? biteDistance : Mathf.Lerp(ringDistance.x, ringDistance.y, (actors.Count - biters) / Mathf.Max(1f, watchers - 1f));
            Vector3 goal = center + out_ * distance;
            goal.y = from.y;
            if (Blocked(from, goal, wall))
                continue;

            Animator animator = zombie.GetComponentInChildren<Animator>();
            if (animator == null)
                continue;
            var actor = new Actor
            {
                body = zombie.transform,
                visual = animator.transform,
                visualRest = animator.transform.localPosition,
                goal = goal,
                bites = bites,
                offset = actors.Count * 0.37f,
                walk = AnimationClipPlayable.Create(graph, walkClip),
                bite = AnimationClipPlayable.Create(graph, biteClip),
                mixer = AnimationMixerPlayable.Create(graph, 2),
            };
            actor.walk.SetTime(actor.offset);
            graph.Connect(actor.walk, 0, actor.mixer, 0);
            graph.Connect(actor.bite, 0, actor.mixer, 1);
            actor.mixer.SetInputWeight(0, 1f);
            Drive(animator, actor.mixer);
            actors.Add(actor);
        }
    }

    private bool Blocked(Vector3 from, Vector3 to, int mask)
    {
        Vector3 up = Vector3.up * 0.6f;
        foreach (RaycastHit hit in Physics.RaycastAll(from + up, to - from, Vector3.Distance(from, to), mask, QueryTriggerInteraction.Ignore))
        {
            if (!hit.transform.IsChildOf(player.transform))
                return true;
        }
        return false;
    }

    private void Move(Actor actor, Vector3 center)
    {
        if (actor.body == null)
            return;

        if (actor.arrived)
        {
            if (!actor.bites)
                return;
            // Drops onto the body, then chews back and forth (the clip does not loop).
            actor.biteBlend = Mathf.MoveTowards(actor.biteBlend, 1f, Time.deltaTime / 0.45f);
            float k = Mathf.SmoothStep(0f, 1f, actor.biteBlend);
            actor.mixer.SetInputWeight(0, 1f - k);
            actor.mixer.SetInputWeight(1, k);
            actor.bite.SetTime(Mathf.PingPong(Time.time + actor.offset, biteClip.length));
            actor.visual.localPosition = actor.visualRest + Vector3.up * (lyingLift * k);
            return;
        }

        Vector3 position = Vector3.MoveTowards(actor.body.position, actor.goal, walkSpeed * Time.deltaTime);
        Vector3 facing = Vector3.ProjectOnPlane((position - actor.goal).sqrMagnitude < 0.25f ? center - position : actor.goal - position, Vector3.up);
        if (facing.sqrMagnitude > 0.0001f)
            actor.body.rotation = Quaternion.RotateTowards(actor.body.rotation, Quaternion.LookRotation(facing), 360f * Time.deltaTime);
        actor.body.position = position;
        if (position != actor.goal || Vector3.Angle(actor.body.forward, facing) > 5f)
            return;

        actor.arrived = true;
        if (!actor.bites)
            actor.walk.SetSpeed(0.25f); // sways on the spot
    }

    private void CreateLook(Vector3 center)
    {
        profile = ScriptableObject.CreateInstance<VolumeProfile>();
        var grade = profile.Add<ColorAdjustments>();
        grade.saturation.Override(saturation);
        grade.colorFilter.Override(tint);
        volume = new GameObject("PlayerDeathLook").AddComponent<Volume>();
        volume.priority = 100f;
        volume.weight = 0f;
        volume.sharedProfile = profile;

        lamp = new GameObject("PlayerDeathLamp").AddComponent<Light>();
        lamp.transform.SetPositionAndRotation(center + Vector3.up * 7f, Quaternion.Euler(90f, 0f, 0f));
        lamp.type = LightType.Spot;
        lamp.spotAngle = 95f;
        lamp.innerSpotAngle = 30f;
        lamp.range = 16f;
        lamp.color = new Color(1f, 0.86f, 0.8f);
        lamp.intensity = 0f;
    }

    private void Stop()
    {
        if (!playing)
            return;

        playing = false;
        StopAllCoroutines();
        if (graph.IsValid())
            graph.Destroy(); // Animators go back to their controllers
        actors.Clear();
        if (playerAnimator != null)
        {
            playerAnimator.fireEvents = true;
            playerAnimator.transform.localPosition = playerVisualRest;
        }
        if (playerBody != null)
            playerBody.constraints = playerConstraints;
        if (volume != null) Destroy(volume.gameObject);
        if (lamp != null) Destroy(lamp.gameObject);
        if (profile != null) Destroy(profile);
        CameraFollow.ClearFocus();
    }
}
