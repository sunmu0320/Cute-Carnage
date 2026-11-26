using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Blood stains on the ground: each directional hit lays a few splats from the zombie's feet outward along the
/// shot, one after another (near → far). Stains are semi-transparent so heavy fighting builds up dark patches.
/// Stains are particles of four world-space ParticleSystems, one per atlas tile (a tile can't be chosen per
/// particle: changing a module value re-evaluates it for every live particle). Created on first use like
/// SfxPlayer. Cleared when the next night starts or after a GameOver retry; not saved.
/// </summary>
public class BloodGroundStains : MonoBehaviour
{
    private const int Tiles = 6;
    private const int MaxStains = 1000;         // per tile system
    private const int TrimCount = 100;          // oldest stains removed at once when the cap is hit
    private const float StepSeconds = 0.04f;    // delay between splats of one spray
    private const float Lifetime = 100000f;

    // Tuning: size multiplier for the per-hit trail, and stain color (red range + opacity; overlaps darken).
    private const float HitSizeScale = 1.6f;
    private const float RedMin = 0.55f, RedMax = 0.7f, Opacity = 0.85f;

    // Atlas tiles (Resources/BloodGroundStains.png, 3x2, row-major from top-left). DeathPool/DeathSpatter are
    // Texture Ninja CC0 (BloodFabric01 / BloodFabricSpatter04, originals in Assets/Texture/Blood/).
    private const int NearSplat = 0, Streak = 1, Speckle = 2, KillSpray = 3, DeathPool = 4, DeathSpatter = 5;

    private struct Pending
    {
        public float time;
        public ParticleSystem.EmitParams emit;
        public int frame;
    }

    private static BloodGroundStains instance;

    private readonly List<Pending> pending = new List<Pending>();
    private readonly ParticleSystem[] systems = new ParticleSystem[Tiles];
    private ParticleSystem.Particle[] particles;
    private float[] ages;
    private int serial;                         // emission order, encoded in startLifetime (see EmitStain)
    private int groundMask;
    private GameManager.GamePhase lastPhase;

    /// <summary>Lays a spray of stains from feet along direction (only its ground direction is used).</summary>
    public static void Spray(Vector3 feet, Vector3 direction, bool killed)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f || Time.timeScale <= 0f)
            return;

        if (instance == null)
            instance = new GameObject("BloodGroundStains").AddComponent<BloodGroundStains>();

        instance.Queue(feet, direction.normalized, killed);
    }

    private void Awake()
    {
        groundMask = ~LayerMask.GetMask("Zombie", "VFXVolume", "Ignore Raycast", "UI");
        for (int i = 0; i < Tiles; i++)
            systems[i] = CreateSystem(i);
        particles = new ParticleSystem.Particle[MaxStains];
        ages = new float[MaxStains];
        enabled = false; // Update only runs while a spray is in progress

        if (GameManager.Instance != null)
        {
            lastPhase = GameManager.Instance.CurrentPhase;
            GameManager.Instance.OnPhaseChanged += HandlePhaseChanged;
        }
    }

    private void OnDestroy()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.OnPhaseChanged -= HandlePhaseChanged;
    }

    private void HandlePhaseChanged(GameManager.GamePhase phase)
    {
        // Stains stay through the following day; a new night or a retry starts clean.
        if (phase == GameManager.GamePhase.Night || (phase == GameManager.GamePhase.Day && lastPhase == GameManager.GamePhase.GameOver))
        {
            pending.Clear();
            foreach (ParticleSystem ps in systems)
                ps.Clear();
        }

        lastPhase = phase;
    }

    private void Queue(Vector3 feet, Vector3 dir, bool killed)
    {
        float t = Time.time;
        int step = 0;
        if (killed)
        {
            // Death: spatter all around the body (random facing, not along the shot), then the pool under it
            // once the fountain drops have landed.
            Add(feet, RandomFlatDirection(), 0f, Random.Range(3.0f, 4.0f), DeathSpatter, t);
            Add(feet, RandomFlatDirection(), 0f, Random.Range(2.2f, 2.8f), DeathPool, t + 0.1f);
            Add(feet, dir, 0.6f, Random.Range(1.8f, 2.4f), KillSpray, t + StepSeconds * step++);
        }

        float s = HitSizeScale;
        Add(feet, dir, 0.2f, s * Random.Range(0.7f, 1.0f), NearSplat, t + StepSeconds * step++);
        Add(feet, dir, 1.1f, s * Random.Range(1.4f, 1.9f), Streak, t + StepSeconds * step++);
        Add(feet, dir, 2.1f, s * Random.Range(1.0f, 1.4f), Speckle, t + StepSeconds * step++);
        if (killed || Random.value < 0.5f)
            Add(feet, dir, 3.0f, s * Random.Range(0.8f, 1.1f), Streak, t + StepSeconds * step);

        enabled = true;
    }

    private static Vector3 RandomFlatDirection()
    {
        return Quaternion.AngleAxis(Random.Range(0f, 360f), Vector3.up) * Vector3.forward;
    }

    private void Add(Vector3 feet, Vector3 dir, float distance, float size, int frame, float time)
    {
        Vector3 side = Vector3.Cross(Vector3.up, dir);
        Vector3 point = feet + dir * distance + side * Random.Range(-0.15f, 0.15f);
        if (!Physics.Raycast(point + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 3f, groundMask, QueryTriggerInteraction.Ignore)
            || hit.normal.y < 0.6f)
        {
            return; // no flat ground there (or it hit a fence/tower top)
        }

        Vector3 along = Quaternion.AngleAxis(Random.Range(-12f, 12f), Vector3.up) * dir;
        // Quad faces -Z with texture up = +Y: lay it on the ground with its top pointing along the spray.
        Quaternion rotation = Quaternion.LookRotation(-hit.normal, Vector3.ProjectOnPlane(along, hit.normal));
        pending.Add(new Pending
        {
            time = time,
            frame = frame,
            emit = new ParticleSystem.EmitParams
            {
                position = hit.point + hit.normal * 0.01f,
                rotation3D = rotation.eulerAngles,
                startSize = size,
                startLifetime = Lifetime,
                startColor = new Color(Random.Range(RedMin, RedMax), 0.02f, 0.02f, Opacity),
            },
        });
    }

    private void Update()
    {
        for (int i = pending.Count - 1; i >= 0; i--)
        {
            if (Time.time < pending[i].time)
                continue;

            EmitStain(pending[i]);
            pending.RemoveAt(i);
        }

        if (pending.Count == 0)
            enabled = false;
    }

    private void EmitStain(Pending stain)
    {
        ParticleSystem system = systems[stain.frame];
        if (system.particleCount >= MaxStains)
            TrimOldest(system);

        // Systems stay paused (stains never move, so no per-frame simulation); a paused particle's remaining
        // lifetime never changes, so a slightly shorter lifetime per stain marks it as newer.
        ParticleSystem.EmitParams emit = stain.emit;
        emit.startLifetime = Lifetime - serial++ * 0.01f;
        system.Emit(emit, 1);
    }

    // ponytail: sorts all lifetimes once per 100 new stains; fine at a 1000 cap.
    private void TrimOldest(ParticleSystem system)
    {
        int count = system.GetParticles(particles);
        for (int i = 0; i < count; i++)
            ages[i] = particles[i].remainingLifetime;

        // Oldest = largest remaining lifetime. Paused systems don't remove dead particles, so drop them by
        // compacting the array instead of zeroing their lifetime.
        System.Array.Sort(ages, 0, count);
        float cutoff = ages[Mathf.Max(0, count - TrimCount)];
        int kept = 0;
        for (int i = 0; i < count; i++)
        {
            if (particles[i].remainingLifetime < cutoff)
                particles[kept++] = particles[i];
        }

        system.SetParticles(particles, kept);
    }

    private ParticleSystem CreateSystem(int tile)
    {
        var go = new GameObject("Tile" + tile);
        go.transform.SetParent(transform, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startRotation3D = true;
        main.startSpeed = 0f;
        main.maxParticles = MaxStains;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;

        ParticleSystem.TextureSheetAnimationModule sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.numTilesX = 3;
        sheet.numTilesY = 2;
        sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
        // From script startFrame is normalized 0..1 (>= 1 clamps to the last tile); centre of the tile's slot.
        sheet.startFrame = (tile + 0.5f) / Tiles;

        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        renderer.alignment = ParticleSystemRenderSpace.World;
        renderer.sharedMaterial = Resources.Load<Material>("BloodGroundStains");
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        ps.Play();
        ps.Pause(); // stains are static: render without simulating; Emit/Clear still work
        return ps;
    }
}
