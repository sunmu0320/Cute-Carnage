using UnityEngine;

/// <summary>
/// The blood burst on every directional zombie hit (slingshot, tower arrows, any future projectile).
/// One shared copy of Resources/BloodHit is created on first use; each hit moves it to the hit point and
/// Emits into its world-space particle systems, so no objects are created per hit. Each hit gets a random
/// overall size so repeated hits don't look identical.
/// </summary>
public class BloodHitFX : MonoBehaviour
{
    private static BloodHitFX instance;

    // Death burst: the normal burst bigger and denser, plus a fountain of drops thrown up and all around.
    private const float DeathSizeScale = 1.5f;
    private const float DeathCountScale = 2.5f;
    private const int FountainDrops = 40;
    private static readonly Vector2 FountainUpSpeed = new Vector2(4f, 8f);
    private static readonly Vector2 FountainOutSpeed = new Vector2(1.5f, 5f);

    private ParticleSystem[] systems;
    private ParticleSystem drops; // root system (streaking droplets)
    private Vector2Int[] counts;
    private Vector2[] baseSizes;
    private BloodBurstAim aim;

    public static void Play(Vector3 point, Vector3 direction)
    {
        if (direction.sqrMagnitude >= 0.0001f && EnsureInstance())
            instance.Emit(point, direction, Random.Range(0.8f, 1.25f), 1f);
    }

    /// <summary>The killing hit: a bigger, denser burst plus drops fountaining up and outward in every direction.</summary>
    public static void PlayDeath(Vector3 point, Vector3 direction)
    {
        if (direction.sqrMagnitude < 0.0001f || !EnsureInstance())
            return;

        instance.Emit(point, direction, DeathSizeScale * Random.Range(0.9f, 1.1f), DeathCountScale);
        instance.EmitFountain(point);
    }

    private static bool EnsureInstance()
    {
        if (instance != null)
            return true;

        GameObject prefab = Resources.Load<GameObject>("BloodHit");
        if (prefab == null)
            return false;
        instance = Instantiate(prefab).AddComponent<BloodHitFX>();
        return true;
    }

    private void Awake()
    {
        systems = GetComponentsInChildren<ParticleSystem>();
        counts = new Vector2Int[systems.Length];
        baseSizes = new Vector2[systems.Length];
        aim = GetComponentInChildren<BloodBurstAim>();
        drops = GetComponent<ParticleSystem>();

        for (int i = 0; i < systems.Length; i++)
        {
            ParticleSystem ps = systems[i];
            ParticleSystem.MinMaxCurve burst = ps.emission.GetBurst(0).count;
            counts[i] = new Vector2Int(Mathf.RoundToInt(burst.constantMin), Mathf.RoundToInt(burst.constantMax));

            // Keep the systems alive forever and only emit on demand; old particles stay where they were spawned.
            ParticleSystem.MainModule main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.loop = true;
            main.stopAction = ParticleSystemStopAction.None;
            ParticleSystem.MinMaxCurve size = main.startSize;
            baseSizes[i] = size.mode == ParticleSystemCurveMode.TwoConstants
                ? new Vector2(size.constantMin, size.constantMax)
                : new Vector2(size.constant, size.constant);
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;
            ps.Play();
        }
    }

    private void Emit(Vector3 point, Vector3 direction, float scale, float countScale)
    {
        transform.SetPositionAndRotation(point, Quaternion.LookRotation(direction));
        if (aim != null)
            aim.Aim();

        for (int i = 0; i < systems.Length; i++)
        {
            ParticleSystem.MainModule main = systems[i].main;
            // Scale both ends (startSizeMultiplier only moves the max of a two-constant range). Stored per particle at birth.
            main.startSize = new ParticleSystem.MinMaxCurve(baseSizes[i].x * scale, baseSizes[i].y * scale);
            systems[i].Emit(Mathf.RoundToInt(Random.Range(counts[i].x, counts[i].y + 1) * countScale));
        }
    }

    // Explicit velocities override the cone shape; size/color still come from the module (scaled by Emit above).
    private void EmitFountain(Vector3 point)
    {
        if (drops == null)
            return;

        var emit = new ParticleSystem.EmitParams { position = point, applyShapeToPosition = false };
        for (int i = 0; i < FountainDrops; i++)
        {
            Vector2 flat = Random.insideUnitCircle.normalized * Random.Range(FountainOutSpeed.x, FountainOutSpeed.y);
            emit.velocity = new Vector3(flat.x, Random.Range(FountainUpSpeed.x, FountainUpSpeed.y), flat.y);
            emit.startLifetime = Random.Range(0.8f, 1.2f); // long enough to rise and fall back (gravity 2.5)
            drops.Emit(emit, 1);
        }
    }
}
