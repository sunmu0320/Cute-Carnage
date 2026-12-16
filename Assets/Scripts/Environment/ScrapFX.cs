using System.Collections;
using UnityEngine;

/// <summary>
/// Scrap rummaging effects. One shared copy of Resources/ScrapRummage (child particle systems Bits, Sparks, Dust)
/// is created on first use and only Emits on demand, like TreeChopFX. Module settings live in the prefab.
/// Impact: sparks and smoke at the pick tip on every strike.
/// Collect: a copy of the pile swells then shrinks away (the real node is already depleted) with a burst of bits,
/// a dust puff. (The "flies into the player/HUD" part is ResourcePickupFX, shared by all resources.)
/// </summary>
public class ScrapFX : MonoBehaviour
{
    private static ScrapFX instance;

    // Pull
    private static readonly Vector2Int PullBits = new Vector2Int(3, 5);

    // Collect
    private const float SwellSeconds = 0.08f;
    private const float SwellScale = 1.15f;
    private const float ShrinkSeconds = 0.25f;
    private const int CollectBits = 15;
    private const int CollectDust = 6;
    private static readonly Vector2 CollectDustSize = new Vector2(0.5f, 0.9f);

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

    private ParticleSystem bits, sparks, impactSparks, dust;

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

    public static void PlayImpact(Bounds pile, Vector3 towardPlayer, Transform tip, bool last)
    {
        if (!EnsureInstance())
            return;

        towardPlayer.y = 0f;
        towardPlayer = towardPlayer.sqrMagnitude > 0.0001f ? towardPlayer.normalized : Vector3.forward;
        // The swing is in-place. Keep the burst on the visible surface even at max reach.
        Vector3 at = pile.ClosestPoint(tip ? tip.position : pile.center + towardPlayer);
        if (pile.extents.y > .45f)
        {
            // A tall barrel hides particles inside its rim. Project to its near wall.
            float radius = Mathf.Min(pile.extents.x, pile.extents.z);
            float depth = Vector3.Dot(at - pile.center, towardPlayer);
            at += towardPlayer * Mathf.Max(0f, radius - depth);
            at.y = Mathf.Max(at.y, pile.center.y - .18f);
        }
        else
            at.y = Mathf.Max(at.y, pile.center.y + pile.extents.y * .45f);
        at += towardPlayer * .06f + Vector3.up * .055f;
        if (!last)
            instance.EmitBits(at, towardPlayer, Random.Range(PullBits.x, PullBits.y + 1), 2.25f, 3f, 4.8f);
        instance.EmitSparks(at, last);
        instance.EmitSmoke(at, last ? 16 : 10);
    }

    /// <summary>Sparks shooting out (mostly) along <paramref name="toward"/>, tinted by <paramref name="color"/>
    /// (used by BuildFX for fence/tower hammering).</summary>
    public static void PlaySparks(Vector3 at, Vector3 toward, int count, Color color)
    {
        if (!EnsureInstance())
            return;
        var emit = new ParticleSystem.EmitParams { applyShapeToPosition = false, startColor = color };
        for (int i = 0; i < count; i++)
        {
            Vector3 dir = toward + Random.onUnitSphere * 0.6f;
            dir.y = Mathf.Abs(dir.y) + 0.4f;
            emit.position = at;
            emit.velocity = dir.normalized * Random.Range(4f, 8f);
            instance.sparks.Emit(emit, 1);
        }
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

        instance.EmitBits(center + Vector3.up * pile.extents.y * 0.5f, Vector3.zero, CollectBits, 3.4f, 4f, 6.2f);
        instance.EmitDust(center, CollectDust, CollectDustSize.x, CollectDustSize.y, pile.extents.x);
        SfxPlayer.Play(SfxCategory.Player, sounds, center, volume);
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
        // Construction still uses the original renderer. Reuse one stretched variant for mining.
        impactSparks = Instantiate(sparks, transform);
        impactSparks.name = "PickaxeSparks";
        var streaks = impactSparks.GetComponent<ParticleSystemRenderer>();
        streaks.lengthScale = .65f;
        streaks.velocityScale = .15f;
        impactSparks.Play();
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
            emit.startLifetime = toward == Vector3.zero ? Random.Range(2.1f, 2.6f) : Random.Range(1.7f, 2.1f);
            emit.startSize3D = BitShapes[Random.Range(0, BitShapes.Length)] * Random.Range(0.8f, 1.3f);
            emit.rotation3D = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f));
            emit.startColor = MetalColors[Random.Range(0, MetalColors.Length)] * Random.Range(0.9f, 1.1f);
            bits.Emit(emit, 1);
        }
    }

    private void EmitSparks(Vector3 at, bool last)
    {
        int count = last ? Random.Range(9, 12) : Random.Range(5, 8);
        var emit = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        for (int i = 0; i < count; i++)
        {
            Vector3 dir = Random.onUnitSphere;
            dir.y = Mathf.Abs(dir.y) + 0.3f;
            emit.position = at;
            // Sample each speed band once so short streaks outnumber long ones.
            float band = (i + Random.Range(.15f, .85f)) / count;
            float speed = Mathf.Lerp(1.45f, 5.7f, band * band);
            emit.velocity = dir.normalized * speed * (last ? 1.2f : 1f);
            emit.startLifetime = last ? Random.Range(.36f, .58f) : Random.Range(.26f, .46f);
            emit.startSize = Random.Range(.16f, .29f);
            emit.startColor = Color.Lerp(new Color(1f,.36f,.04f), new Color(1f,.93f,.48f), Random.value);
            impactSparks.Emit(emit, 1);
        }
    }

    private void EmitSmoke(Vector3 at, int count)
    {
        var emit = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        for (int i = 0; i < count; i++)
        {
            Vector2 drift = Random.insideUnitCircle;
            emit.position = at + Random.insideUnitSphere * .14f;
            emit.velocity = new Vector3(drift.x * .94f, Random.Range(.75f, 1.48f), drift.y * .94f);
            emit.startSize = Random.Range(.465f, .855f);
            emit.startLifetime = Random.Range(.48f, .8f);
            emit.startColor = Color.Lerp(new Color(.32f,.34f,.37f,.52f), new Color(.72f,.73f,.75f,.38f), Random.value);
            dust.Emit(emit, 1);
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
