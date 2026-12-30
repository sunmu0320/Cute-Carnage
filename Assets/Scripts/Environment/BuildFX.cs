using System.Collections;
using UnityEngine;

/// <summary>
/// Fence/tower building smoke (Animal Crossing crafting style). One shared copy of Resources/BuildCloud (child
/// particle systems Cloud, Pops) is created on first use and only Emits on demand, like ScrapFX.
/// The smoke fills an upright elliptical cylinder fitted to the structure being built: its footprint and
/// direction follow the fence/tower (spawn point rotation + mesh bounds), its height is the structure's height.
/// While hammering: <see cref="Tick"/> every frame keeps a dense, boiling white/brown cloud inside it (puffs stay in
/// place, grow and shrink). Each hit (<see cref="PlayHit"/>): the cloud bulges, small puffs shoot out, wood chips
/// and sparks pop from random spots around it. Finish (<see cref="PlayFinish"/>): one big burst, bright yellow
/// sparks fly out all around, and the new structure pops in.
/// </summary>
public class BuildFX : MonoBehaviour
{
    /// <summary>Elliptical cylinder: bottom center, yaw rotation, horizontal half-axes (x, z) and height.</summary>
    public struct Volume
    {
        public Vector3 bottom;
        public Quaternion rotation;
        public float halfX, halfZ, height;
        public bool isTower;    // set by the caller; picks the per-type puff scales below

        public Vector3 Center => bottom + Vector3.up * height * 0.5f;

        /// <summary>Point inside (rim = 1 puts it on the ellipse edge), y01 = 0 bottom .. 1 top.</summary>
        public Vector3 Point(float angle, float rim, float y01)
        {
            Vector3 local = new Vector3(Mathf.Cos(angle) * halfX * rim, y01 * height, Mathf.Sin(angle) * halfZ * rim);
            return bottom + rotation * local;
        }

        public Vector3 Outward(float angle)
        {
            return rotation * new Vector3(Mathf.Cos(angle) / Mathf.Max(halfX, 0.01f), 0f, Mathf.Sin(angle) / Mathf.Max(halfZ, 0.01f)).normalized;
        }
    }

    private static BuildFX instance;

    // Volume fitting
    private const float SideMargin = 0.25f;     // m added around the footprint on each side
    private const float HeightMargin = 1.1f;    // x structure height

    // Boiling cloud (kept alive while hammering)
    private const float PuffLife = 0.6f;
    private const float PuffSizeRandom = 0.2f;  // +-
    private const float PuffDensity = 0.12f;    // alive puffs = volume / (puffSize^3 x this)... (lower = more puffs)
    private const float PuffSpreadRadius = 0.75f; // puffs centered within this fraction of the ellipse (packs them)
    private const float PuffSpreadHeight = 0.5f;  // ...and in the lower part of the height (big puffs cover the top)
    private static readonly Vector2Int AlivePuffs = new Vector2Int(10, 30); // ...clamped
    private const float BrownChance = 0.4f;
    private static readonly Color CloudWhite = new Color(0.97f, 0.95f, 0.91f);
    private static readonly Color CloudBrown = new Color(0.70f, 0.55f, 0.38f);

    // Hit
    private const int BulgePuffs = 5;
    private const float BulgeScale = 1.3f;
    private static readonly Vector2Int SidePops = new Vector2Int(2, 3);
    private static readonly Vector2Int HitChips = new Vector2Int(1, 3);
    private const float HitSparkChance = 0.5f;
    private static readonly Vector2Int HitSparks = new Vector2Int(1, 3);
    private const float HitBumpFrom = 0.93f;    // upgrade/repair: existing structure squashes a little per hit
    private const float HitBumpOver = 1.04f;
    private const float HitBumpSeconds = 0.15f;

    // Finish
    private const float BurstScale = 1.8f;

    // Per-type puff size (count stays the same - it's worked out from the unscaled size)
    private const float FencePuffScale = 1f;    // while hammering
    private const float FenceBurstScale = 0.8f; // finish burst, on top of the puff scale
    private const float TowerPuffScale = 0.64f; // 0.8 x 0.8
    private const float TowerBurstScale = 1f;   // tower burst already shrinks through TowerPuffScale
    private const float BurstPuffMultiplier = 1.5f; // x alive puffs
    private const int FinishSparks = 18;
    private static readonly Color FinishSparkColor = new Color(1f, 0.88f, 0.3f);
    private const int FinishChips = 8;
    private const float PopSeconds = 0.3f;
    private const int LandingPuffs = 26;

    private ParticleSystem cloud, pops;
    private float emitCarry;
    private Coroutine bump;
    private Transform bumpTarget;
    private Vector3 bumpBase;

    /// <summary>
    /// Fits the volume to <paramref name="shapes"/> (prefab assets or scene instances, whatever will stand there),
    /// placed at <paramref name="origin"/>. Mesh bounds are read in each shape's own root space, so prefabs work
    /// without being instantiated. Falls back to a 1x1x1 box when nothing has a mesh.
    /// </summary>
    public static Volume Measure(Transform origin, params GameObject[] shapes)
    {
        bool any = false;
        Bounds local = default;
        foreach (GameObject shape in shapes)
        {
            if (shape == null)
                continue;
            // Root position/rotation removed but its scale kept: Instantiate(prefab, pos, rot) keeps the root scale.
            Transform rt = shape.transform;
            Matrix4x4 toRoot = Matrix4x4.TRS(rt.position, rt.rotation, Vector3.one).inverse;
            foreach (MeshFilter mf in shape.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null)
                    continue;
                Matrix4x4 m = toRoot * mf.transform.localToWorldMatrix;
                Bounds mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = mb.center + Vector3.Scale(mb.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = m.MultiplyPoint3x4(corner);
                    if (!any) { local = new Bounds(p, Vector3.zero); any = true; }
                    else local.Encapsulate(p);
                }
            }
        }
        if (!any)
            local = new Bounds(Vector3.up * 0.5f, Vector3.one);

        Quaternion yaw = Quaternion.Euler(0f, origin.eulerAngles.y, 0f);
        Vector3 bottomLocal = new Vector3(local.center.x, Mathf.Max(local.min.y, 0f), local.center.z);
        return new Volume
        {
            bottom = origin.position + yaw * bottomLocal,
            rotation = yaw,
            halfX = local.extents.x + SideMargin,
            halfZ = local.extents.z + SideMargin,
            height = Mathf.Max(0.5f, (local.max.y - Mathf.Max(local.min.y, 0f)) * HeightMargin),
        };
    }

    /// <summary>Call every frame while hammering: keeps the cloud full.</summary>
    public static void Tick(Volume v, float deltaTime)
    {
        if (!EnsureInstance())
            return;

        float size = PuffSize(v);
        int alive = AliveCount(v);
        instance.emitCarry += alive / PuffLife * deltaTime;
        int n = (int)instance.emitCarry;
        instance.emitCarry -= n;
        for (int i = 0; i < n; i++)
        {
            float a = Random.value * Mathf.PI * 2f;
            Vector3 p = v.Point(a, Mathf.Sqrt(Random.value) * PuffSpreadRadius, Mathf.Pow(Random.value, 1.3f) * PuffSpreadHeight);
            instance.EmitPuff(instance.cloud, p, Random.insideUnitSphere * 0.15f, size, PuffLife);
        }
    }

    /// <summary>One hammer hit. existing = the structure already standing (upgrade/repair), or null.</summary>
    public static void PlayHit(Volume v, Transform existing)
    {
        if (!EnsureInstance())
            return;

        float size = PuffSize(v);
        for (int i = 0; i < BulgePuffs; i++)
        {
            float a = Random.value * Mathf.PI * 2f;
            instance.EmitPuff(instance.cloud, v.Point(a, Random.Range(0.6f, 1f), Random.Range(0.1f, 0.7f)),
                v.Outward(a) * 0.8f, size * BulgeScale, PuffLife * 0.7f);
        }

        int sidePops = Random.Range(SidePops.x, SidePops.y + 1);
        for (int i = 0; i < sidePops; i++)
        {
            float a = Random.value * Mathf.PI * 2f;
            instance.EmitPuff(instance.pops, v.Point(a, 1f, Random.Range(0.2f, 0.6f)),
                v.Outward(a) * Random.Range(2.5f, 3.5f) + Vector3.up * 0.5f, size * 0.35f, 0.35f);
        }

        float chipAngle = Random.value * Mathf.PI * 2f;
        TreeChopFX.PlayChips(v.Point(chipAngle, 1f, Random.Range(0.2f, 0.6f)), v.Outward(chipAngle),
            Random.Range(HitChips.x, HitChips.y + 1));
        if (Random.value < HitSparkChance)
        {
            float sparkAngle = Random.value * Mathf.PI * 2f;
            ScrapFX.PlaySparks(v.Point(sparkAngle, 1f, Random.Range(0.2f, 0.7f)), v.Outward(sparkAngle),
                Random.Range(HitSparks.x, HitSparks.y + 1), FinishSparkColor);
        }

        if (existing != null)
        {
            instance.StopBump();
            instance.bumpTarget = existing;
            instance.bumpBase = existing.localScale;
            instance.bump = instance.StartCoroutine(instance.PopRoutine(existing, HitBumpFrom, HitBumpOver, HitBumpSeconds));
        }
    }

    /// <summary>Done: one big burst, yellow sparks all around, and the new structure (if given) pops in.</summary>
    public static void PlayFinish(Volume v, Transform built)
    {
        if (!EnsureInstance())
            return;

        instance.StopBump();
        float size = PuffSize(v) * (v.isTower ? TowerBurstScale : FenceBurstScale);
        int count = Mathf.RoundToInt(AliveCount(v) * BurstPuffMultiplier);
        for (int i = 0; i < count; i++)
        {
            float a = Random.value * Mathf.PI * 2f;
            instance.EmitPuff(instance.cloud, v.Point(a, Mathf.Sqrt(Random.value), Random.Range(0f, 0.8f)),
                v.Outward(a) * Random.Range(1.5f, 3f) + Vector3.up * Random.Range(0.3f, 1f), size * BurstScale, PuffLife);
        }

        for (int i = 0; i < FinishSparks; i++)
        {
            float a = (i + Random.value) / FinishSparks * Mathf.PI * 2f;
            ScrapFX.PlaySparks(v.Point(a, 0.9f, Random.Range(0.2f, 0.8f)), v.Outward(a), 1, FinishSparkColor);
        }
        TreeChopFX.PlayChips(v.Center, Vector3.zero, FinishChips);

        if (built != null)
            instance.StartCoroutine(instance.PopRoutine(built, 0.7f, 1.12f, PopSeconds));
    }

    /// <summary>Something heavy hit the ground: a low ring of dust rolls outward and the thing squashes a little.</summary>
    public static void PlayLanding(Vector3 ground, float radius, Transform landed)
    {
        if (!EnsureInstance())
            return;

        instance.StopBump();
        for (int i = 0; i < LandingPuffs; i++)
        {
            float a = (i + Random.value) / LandingPuffs * Mathf.PI * 2f;
            Vector3 outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            instance.EmitPuff(instance.cloud, ground + outward * radius + Vector3.up * 0.15f,
                outward * Random.Range(2.5f, 4f) + Vector3.up * Random.Range(0.2f, 0.7f), Random.Range(0.6f, 1f), 0.7f);
        }
        if (landed != null)
            instance.StartCoroutine(instance.PopRoutine(landed, 0.9f, 1.05f, 0.25f));
    }

    // Big enough to cover the structure's thickness and overlap the neighbours, about as tall as the structure.
    private static float BaseSize(Volume v)
    {
        return Mathf.Min(2f * Mathf.Min(v.halfX, v.halfZ) + 0.8f, v.height);
    }

    private static float PuffSize(Volume v)
    {
        return BaseSize(v) * (v.isTower ? TowerPuffScale : FencePuffScale);
    }

    // How many puffs keep the cloud full - from the unscaled size, so the per-type scales change size only.
    private static int AliveCount(Volume v)
    {
        float size = BaseSize(v);
        float volume = Mathf.PI * v.halfX * v.halfZ * v.height;
        return Mathf.Clamp(Mathf.RoundToInt(volume / (size * size * size * PuffDensity)), AlivePuffs.x, AlivePuffs.y);
    }

    private void EmitPuff(ParticleSystem ps, Vector3 at, Vector3 velocity, float size, float life)
    {
        var emit = new ParticleSystem.EmitParams
        {
            applyShapeToPosition = false,
            position = at,
            velocity = velocity,
            startSize = size * Random.Range(1f - PuffSizeRandom, 1f + PuffSizeRandom),
            startLifetime = life * Random.Range(0.85f, 1.15f),
            rotation = Random.Range(0f, 360f),
            startColor = Color.Lerp(CloudWhite, CloudBrown, Random.value < BrownChance ? Random.Range(0.6f, 1f) : Random.Range(0f, 0.15f)),
        };
        ps.Emit(emit, 1);
    }

    private static bool EnsureInstance()
    {
        if (instance != null)
            return true;

        GameObject prefab = Resources.Load<GameObject>("BuildCloud");
        if (prefab == null)
            return false;
        instance = Instantiate(prefab).AddComponent<BuildFX>();
        return true;
    }

    private void Awake()
    {
        cloud = Find("Cloud");
        pops = Find("Pops");
    }

    private ParticleSystem Find(string childName)
    {
        Transform child = transform.Find(childName);
        ParticleSystem ps = child != null ? child.GetComponent<ParticleSystem>() : null;
        if (ps == null)
        {
            Debug.LogError($"[BuildFX] Resources/BuildCloud is missing child particle system '{childName}'.", this);
            return null;
        }

        ParticleSystem.MainModule main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.loop = true;
        main.stopAction = ParticleSystemStopAction.None;
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = false;
        ps.Play();
        return ps;
    }

    // A hit bump still running when the next hit lands is stopped and its scale restored, so fast hits can't
    // shrink the structure for good.
    private void StopBump()
    {
        if (bump != null)
            StopCoroutine(bump);
        if (bumpTarget != null)
            bumpTarget.localScale = bumpBase;
        bump = null;
        bumpTarget = null;
    }

    // Scale from -> over (at 40%) -> 1, relative to the scale it started from.
    private IEnumerator PopRoutine(Transform target, float from, float over, float seconds)
    {
        Vector3 baseScale = target.localScale;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            if (target == null)
                yield break;
            float k = t / seconds;
            float s = k < 0.4f ? Mathf.Lerp(from, over, k / 0.4f) : Mathf.Lerp(over, 1f, (k - 0.4f) / 0.6f);
            target.localScale = baseScale * s;
            yield return null;
        }
        if (target != null)
            target.localScale = baseScale;
    }
}
