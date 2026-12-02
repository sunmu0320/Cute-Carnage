using System.Collections;
using UnityEngine;

/// <summary>
/// Scrap rummaging effects. One shared copy of Resources/ScrapRummage (child particle systems Bits, Sparks, Dust)
/// is created on first use and only Emits on demand, like TreeChopFX. Module settings live in the prefab.
/// Pull: metal bits pop out of the pile (mostly toward the player) and bounce, sometimes sparks, a little dust.
/// Collect: a copy of the pile swells then shrinks away (the real node is already depleted) with a burst of bits,
/// a dust puff and sparks. (The "flies into the player/HUD" part is ResourcePickupFX, shared by all resources.)
/// </summary>
public class ScrapFX : MonoBehaviour
{
    private static ScrapFX instance;

    // Pull
    private static readonly Vector2Int PullBits = new Vector2Int(3, 5);
    private const float SparkChance = 0.35f;
    private static readonly Vector2Int PullSparks = new Vector2Int(2, 4);
    private static readonly Vector2Int PullDust = new Vector2Int(1, 2);

    // Collect
    private const float SwellSeconds = 0.08f;
    private const float SwellScale = 1.15f;
    private const float ShrinkSeconds = 0.25f;
    private const int CollectBits = 10;
    private const int CollectSparks = 5;
    private const int CollectDust = 6;
    private static readonly Vector2 CollectDustSize = new Vector2(0.5f, 0.9f);

    // Hammering fences/towers (PlayerInteractor.HammerStructure)
    private const float HammerHeight = 0.7f;
    private static readonly Vector2Int HammerSparks = new Vector2Int(3, 6);
    private static readonly Vector2Int HammerDust = new Vector2Int(2, 3);
    private static readonly Vector2Int HammerBits = new Vector2Int(1, 2);
    private const int BuildDoneDust = 12;
    private const int BuildDoneSparks = 8;
    private const int BuildDoneBits = 8;
    private const float BuildPopSeconds = 0.3f;

    private static readonly Color[] MetalColors =
    {
        new Color(0.58f, 0.60f, 0.63f), // steel
        new Color(0.32f, 0.33f, 0.35f), // dark iron
        new Color(0.55f, 0.32f, 0.16f), // rust
        new Color(0.45f, 0.42f, 0.38f), // dull tin
    };

    // Plate / rod / nub shapes for the cube-mesh bits.
    private static readonly Vector3[] BitShapes =
    {
        new Vector3(0.12f, 0.02f, 0.09f),
        new Vector3(0.03f, 0.03f, 0.16f),
        new Vector3(0.05f, 0.05f, 0.05f),
    };

    private ParticleSystem bits, sparks, dust;

    /// <summary>Combined renderer bounds of a node (its visual).</summary>
    public static Bounds BoundsOf(Component node)
    {
        Renderer[] renderers = node.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
            return new Bounds(node.transform.position + Vector3.up * 0.4f, Vector3.one * 0.8f);
        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            b.Encapsulate(renderers[i].bounds);
        return b;
    }

    /// <summary>One rummage pull. towardPlayer = from the pile to the player.</summary>
    public static void PlayPull(Bounds pile, Vector3 towardPlayer)
    {
        if (!EnsureInstance())
            return;

        towardPlayer.y = 0f;
        towardPlayer = towardPlayer.sqrMagnitude > 0.0001f ? towardPlayer.normalized : Vector3.forward;
        Vector3 top = pile.center + Vector3.up * pile.extents.y * 0.6f + towardPlayer * pile.extents.x * 0.3f;

        instance.EmitBits(top, towardPlayer, Random.Range(PullBits.x, PullBits.y + 1), 1.5f, 2.5f, 4f);
        if (Random.value < SparkChance)
            instance.EmitSparks(top, Random.Range(PullSparks.x, PullSparks.y + 1));
        instance.EmitDust(top, Random.Range(PullDust.x, PullDust.y + 1), 0.35f, 0.6f);
    }

    /// <summary>One hammer hit on a fence/tower slot: sparks every time, smoke, a couple of bits. Returns the hit point.</summary>
    public static Vector3 PlayHammer(Bounds target, Vector3 playerPosition)
    {
        Vector3 at = HammerPoint(target, playerPosition, out Vector3 toPlayer);
        if (!EnsureInstance())
            return at;

        instance.EmitSparks(at, Random.Range(HammerSparks.x, HammerSparks.y + 1));
        instance.EmitDust(at, Random.Range(HammerDust.x, HammerDust.y + 1), 0.4f, 0.7f);
        instance.EmitBits(at, toPlayer, Random.Range(HammerBits.x, HammerBits.y + 1), 1.2f, 2f, 3.5f);
        return at;
    }

    /// <summary>Build/upgrade/repair finished: smoke ring around the base, sparks, bits, and the new structure
    /// (if given) pops in - squashed small, overshoots, settles.</summary>
    public static void PlayBuildDone(Bounds target, Vector3 playerPosition, Transform built)
    {
        if (!EnsureInstance())
            return;

        Vector3 baseCenter = new Vector3(target.center.x, target.min.y + 0.2f, target.center.z);
        instance.EmitDust(baseCenter, BuildDoneDust, 0.6f, 1.1f, Mathf.Max(target.extents.x, target.extents.z));
        instance.EmitSparks(HammerPoint(target, playerPosition, out _), BuildDoneSparks);
        instance.EmitBits(baseCenter + Vector3.up * 0.5f, Vector3.zero, BuildDoneBits, 2f, 2.5f, 4.5f);
        if (built != null)
            instance.StartCoroutine(instance.BuildPopRoutine(built));
    }

    // Where the hammer meets the structure: its side facing the player, at about knee-to-waist height.
    private static Vector3 HammerPoint(Bounds target, Vector3 playerPosition, out Vector3 toPlayer)
    {
        toPlayer = playerPosition - target.center;
        toPlayer.y = 0f;
        toPlayer = toPlayer.sqrMagnitude > 0.0001f ? toPlayer.normalized : Vector3.forward;
        return new Vector3(target.center.x, target.min.y + Mathf.Min(HammerHeight, target.size.y * 0.5f), target.center.z)
            + toPlayer * Mathf.Min(target.extents.x, target.extents.z) * 0.8f;
    }

    private IEnumerator BuildPopRoutine(Transform built)
    {
        Vector3 baseScale = built.localScale;
        for (float t = 0f; t < BuildPopSeconds; t += Time.deltaTime)
        {
            if (built == null)
                yield break;
            float k = t / BuildPopSeconds;
            // 0.7 -> 1.12 at 40% -> 1.0
            float s = k < 0.4f ? Mathf.Lerp(0.7f, 1.12f, k / 0.4f) : Mathf.Lerp(1.12f, 1f, (k - 0.4f) / 0.6f);
            built.localScale = baseScale * s;
            yield return null;
        }
        if (built != null)
            built.localScale = baseScale;
    }

    /// <summary>The last pull. Call before the node is deactivated.</summary>
    public static void PlayCollect(ResourceNode node, AudioClip[] sounds, float volume)
    {
        if (node == null || !EnsureInstance())
            return;

        Bounds pile = BoundsOf(node);
        Vector3 center = pile.center;

        Transform proxy = CopyVisual(node);
        if (proxy != null)
            instance.StartCoroutine(instance.PopRoutine(proxy));

        instance.EmitBits(center + Vector3.up * pile.extents.y * 0.5f, Vector3.zero, CollectBits, 2f, 3f, 5f);
        instance.EmitSparks(center + Vector3.up * pile.extents.y * 0.5f, CollectSparks);
        instance.EmitDust(center, CollectDust, CollectDustSize.x, CollectDustSize.y, pile.extents.x);
        SfxPlayer.Play(sounds, center, volume);
    }

    private static bool EnsureInstance()
    {
        if (instance != null)
            return true;

        GameObject prefab = Resources.Load<GameObject>("ScrapRummage");
        if (prefab == null)
            return false;
        instance = Instantiate(prefab).AddComponent<ScrapFX>();
        return true;
    }

    private void Awake()
    {
        bits = Find("Bits");
        sparks = Find("Sparks");
        dust = Find("Dust");
    }

    private ParticleSystem Find(string childName)
    {
        Transform child = transform.Find(childName);
        ParticleSystem ps = child != null ? child.GetComponent<ParticleSystem>() : null;
        if (ps == null)
        {
            Debug.LogError($"[ScrapFX] Resources/ScrapRummage is missing child particle system '{childName}'.", this);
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

    // toward = preferred outward direction (zero = all around). Speeds: sideways max, up min/max.
    private void EmitBits(Vector3 at, Vector3 toward, int count, float side, float upMin, float upMax)
    {
        var emit = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        for (int i = 0; i < count; i++)
        {
            Vector2 flat = Random.insideUnitCircle * side;
            Vector3 v = new Vector3(flat.x, Random.Range(upMin, upMax), flat.y) + toward * side * 0.8f;
            emit.position = at + Random.insideUnitSphere * 0.1f;
            emit.velocity = v;
            emit.startSize3D = BitShapes[Random.Range(0, BitShapes.Length)] * Random.Range(0.8f, 1.3f);
            emit.rotation3D = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f));
            emit.startColor = MetalColors[Random.Range(0, MetalColors.Length)] * Random.Range(0.9f, 1.1f);
            bits.Emit(emit, 1);
        }
    }

    private void EmitSparks(Vector3 at, int count)
    {
        var emit = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        for (int i = 0; i < count; i++)
        {
            Vector3 dir = Random.onUnitSphere;
            dir.y = Mathf.Abs(dir.y) + 0.3f;
            emit.position = at;
            emit.velocity = dir.normalized * Random.Range(3f, 6f);
            sparks.Emit(emit, 1);
        }
    }

    private void EmitDust(Vector3 at, int count, float sizeMin, float sizeMax, float spread = 0.2f)
    {
        var emit = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        for (int i = 0; i < count; i++)
        {
            Vector2 flat = Random.insideUnitCircle;
            emit.position = at + new Vector3(flat.x, 0f, flat.y) * spread;
            emit.velocity = new Vector3(flat.x, Random.Range(0.3f, 0.8f), flat.y);
            emit.startSize = Random.Range(sizeMin, sizeMax);
            dust.Emit(emit, 1);
        }
    }

    // Mesh copy of every renderer under the node, parented to a pivot at the node's base.
    public static Transform CopyVisual(ResourceNode node)
    {
        MeshRenderer[] sources = node.GetComponentsInChildren<MeshRenderer>();
        if (sources.Length == 0)
            return null;

        Transform root = node.transform;
        var pivot = new GameObject(node.name + " (Collected)").transform;
        pivot.SetPositionAndRotation(root.position, root.rotation);
        foreach (MeshRenderer source in sources)
        {
            MeshFilter filter = source.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null)
                continue;
            var visual = new GameObject(source.name, typeof(MeshFilter), typeof(MeshRenderer));
            visual.layer = source.gameObject.layer;
            visual.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            visual.transform.localScale = source.transform.lossyScale;
            visual.transform.SetParent(pivot, true);
            visual.GetComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            MeshRenderer renderer = visual.GetComponent<MeshRenderer>();
            renderer.sharedMaterials = source.sharedMaterials;
            renderer.shadowCastingMode = source.shadowCastingMode;
        }
        return pivot;
    }

    private IEnumerator PopRoutine(Transform pivot)
    {
        for (float t = 0f; t < SwellSeconds; t += Time.deltaTime)
        {
            pivot.localScale = Vector3.one * Mathf.Lerp(1f, SwellScale, t / SwellSeconds);
            yield return null;
        }
        for (float t = 0f; t < ShrinkSeconds; t += Time.deltaTime)
        {
            float k = t / ShrinkSeconds;
            pivot.localScale = Vector3.one * SwellScale * (1f - k * k);
            yield return null;
        }
        Destroy(pivot.gameObject);
    }
}
