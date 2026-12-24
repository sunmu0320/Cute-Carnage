using System.Collections;
using UnityEngine;

/// <summary>
/// Tree chopping effects. One shared copy of Resources/TreeChop (child particle systems Chips, Twigs, Leaves,
/// Dust) is created on first use and only Emits on demand, like BloodHitFX. Module settings live in the prefab;
/// this script places and aims the emitters and sets per-call counts, sizes and colors.
/// Chop: wood chips toward the player, sometimes a twig, leaves from the canopy, a little dust at the cut.
/// Fall: a copy of the tree's mesh tips over away from the player (the real node is already depleted), lands
/// with a dust line, a leaf burst and a small camera shake, then sinks into the ground and is destroyed.
/// </summary>
public class TreeChopFX : MonoBehaviour
{
    private static TreeChopFX instance;

    // Chop
    private static readonly Vector2Int ChopChips = new Vector2Int(5, 8);
    private const float TwigChance = 0.5f;
    private static readonly Vector2Int ChopLeaves = new Vector2Int(4, 7);
    private static readonly Vector2Int ChopDust = new Vector2Int(2, 4);

    // Fall: pivots on the base, accelerating like gravity, with a small bounce on landing.
    private const float FallSeconds = 1.0f;
    private const float FallAngle = 88f;
    private const float BounceAngle = 5f;
    private const float BounceSeconds = 0.25f;
    private const float RestSeconds = 0.5f;
    private const float SinkSeconds = 1.2f;
    private const int ThudDustPuffs = 16;
    private static readonly Vector2 ThudDustSize = new Vector2(0.7f, 1.3f);
    private const int ThudLeaves = 36;
    private const int ThudChips = 6;
    private const float ThudShake = 0.3f;

    private ParticleSystem chips, twigs, leaves, dust;

    /// <summary>One axe hit. impactPoint = on the trunk surface, towardPlayer = from the trunk to the chopper.</summary>
    public static void PlayChop(Vector3 impactPoint, Vector3 towardPlayer, Bounds treeBounds, bool dropsLeaves, Color leafColor)
    {
        if (!EnsureInstance())
            return;

        towardPlayer.y = 0f;
        if (towardPlayer.sqrMagnitude < 0.0001f)
            towardPlayer = Vector3.forward;
        towardPlayer.Normalize();

        // Chips fly out of the cut toward the player and up.
        instance.Aim(instance.chips, impactPoint, towardPlayer + Vector3.up * 0.6f);
        instance.chips.Emit(Random.Range(ChopChips.x, ChopChips.y + 1));
        if (Random.value < TwigChance)
        {
            instance.Aim(instance.twigs, impactPoint, towardPlayer + Vector3.up);
            instance.twigs.Emit(1);
        }

        instance.Aim(instance.dust, impactPoint, towardPlayer);
        instance.dust.Emit(Random.Range(ChopDust.x, ChopDust.y + 1));

        if (dropsLeaves)
            instance.EmitCanopyLeaves(treeBounds, leafColor, Random.Range(ChopLeaves.x, ChopLeaves.y + 1));
    }

    /// <summary>Just wood chips (used by fence/tower hammering). toward = main direction (zero = straight up).</summary>
    public static void PlayChips(Vector3 at, Vector3 toward, int count)
    {
        if (!EnsureInstance())
            return;
        instance.Aim(instance.chips, at, toward + Vector3.up * 0.8f);
        instance.chips.Emit(count);
    }

    /// <summary>Just dust puffs drifting out and up from around a point (used by structure hits).</summary>
    public static void PlayDust(Vector3 at, float spread, int count, Vector2 size)
    {
        if (!EnsureInstance())
            return;
        var emit = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        for (int i = 0; i < count; i++)
        {
            Vector2 flat = Random.insideUnitCircle;
            emit.position = at + new Vector3(flat.x, 0f, flat.y) * spread;
            emit.velocity = new Vector3(flat.x * 1.5f, Random.Range(0.3f, 1f), flat.y * 1.5f);
            emit.startSize = Random.Range(size.x, size.y);
            instance.dust.Emit(emit, 1);
        }
    }

    /// <summary>The last hit: the tree falls away from the player. Call before the node is deactivated.</summary>
    public static void PlayFall(ResourceNode node, Vector3 fallDirection, AudioClip[] thudSounds, float thudVolume)
    {
        MeshRenderer source = node != null ? node.GetComponentInChildren<MeshRenderer>() : null;
        MeshFilter sourceMesh = source != null ? source.GetComponent<MeshFilter>() : null;
        if (sourceMesh == null || sourceMesh.sharedMesh == null || !EnsureInstance())
            return;

        fallDirection.y = 0f;
        if (fallDirection.sqrMagnitude < 0.0001f)
            fallDirection = Vector3.forward;

        // Pivot at the node root (the base); the mesh keeps its offset/scale relative to the root.
        Transform root = node.transform;
        var pivot = new GameObject(node.name + " (Falling)").transform;
        pivot.SetPositionAndRotation(root.position, root.rotation);
        pivot.localScale = root.lossyScale;

        var visual = new GameObject("Visual", typeof(MeshFilter), typeof(MeshRenderer));
        visual.layer = source.gameObject.layer;
        visual.transform.SetParent(pivot, false);
        visual.transform.localPosition = root.InverseTransformPoint(source.transform.position);
        visual.transform.localRotation = Quaternion.Inverse(root.rotation) * source.transform.rotation;
        visual.transform.localScale = source.transform.lossyScale;
        if (root.lossyScale.x != 0f)
            visual.transform.localScale /= root.lossyScale.x;
        visual.GetComponent<MeshFilter>().sharedMesh = sourceMesh.sharedMesh;
        MeshRenderer renderer = visual.GetComponent<MeshRenderer>();
        renderer.sharedMaterials = source.sharedMaterials;
        renderer.shadowCastingMode = source.shadowCastingMode;
        renderer.receiveShadows = source.receiveShadows;

        instance.StartCoroutine(instance.FallRoutine(pivot, source.bounds, fallDirection.normalized,
            node.DropsLeaves, node.LeafColor, thudSounds, thudVolume));
    }

    private static bool EnsureInstance()
    {
        if (instance != null)
            return true;

        GameObject prefab = Resources.Load<GameObject>("TreeChop");
        if (prefab == null)
            return false;
        instance = Instantiate(prefab).AddComponent<TreeChopFX>();
        return true;
    }

    private void Awake()
    {
        chips = Find("Chips");
        twigs = Find("Twigs");
        leaves = Find("Leaves");
        dust = Find("Dust");
    }

    private ParticleSystem Find(string childName)
    {
        Transform child = transform.Find(childName);
        ParticleSystem ps = child != null ? child.GetComponent<ParticleSystem>() : null;
        if (ps == null)
        {
            Debug.LogError($"[TreeChopFX] Resources/TreeChop is missing child particle system '{childName}'.", this);
            return null;
        }

        // Alive forever, emitting only on demand; particles stay where they were spawned.
        ParticleSystem.MainModule main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.loop = true;
        main.stopAction = ParticleSystemStopAction.None;
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = false;
        ps.Play();
        return ps;
    }

    private void Aim(ParticleSystem ps, Vector3 position, Vector3 direction)
    {
        ps.transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction));
    }

    // Leaves let go anywhere in the upper part of the crown and flutter down (noise/rotation from the prefab).
    private void EmitCanopyLeaves(Bounds tree, Color leafColor, int count)
    {
        Vector3 min = tree.min, max = tree.max;
        var emit = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        for (int i = 0; i < count; i++)
        {
            emit.position = new Vector3(
                Mathf.Lerp(min.x, max.x, Random.Range(0.2f, 0.8f)),
                Mathf.Lerp(min.y, max.y, Random.Range(0.45f, 0.9f)),
                Mathf.Lerp(min.z, max.z, Random.Range(0.2f, 0.8f)));
            emit.velocity = new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(-0.3f, 0.2f), Random.Range(-0.4f, 0.4f));
            emit.startColor = LeafShade(leafColor);
            leaves.Emit(emit, 1);
        }
    }

    private static Color LeafShade(Color leafColor)
    {
        Color c = leafColor * Random.Range(0.8f, 1.2f);
        c.a = 1f;
        return c;
    }

    private IEnumerator FallRoutine(Transform pivot, Bounds treeBounds, Vector3 fallDirection, bool dropsLeaves,
        Color leafColor, AudioClip[] thudSounds, float thudVolume)
    {
        Quaternion upright = pivot.rotation;
        Vector3 axis = Vector3.Cross(Vector3.up, fallDirection);

        // Tip over: angle grows with t^2 so it starts slow and slams down.
        for (float t = 0f; t < FallSeconds; t += Time.deltaTime)
        {
            float k = t / FallSeconds;
            pivot.rotation = Quaternion.AngleAxis(FallAngle * k * k, axis) * upright;
            yield return null;
        }

        pivot.rotation = Quaternion.AngleAxis(FallAngle, axis) * upright;
        Thud(pivot.position, treeBounds, fallDirection, dropsLeaves, leafColor, thudSounds, thudVolume);

        // Small bounce off the ground.
        for (float t = 0f; t < BounceSeconds; t += Time.deltaTime)
        {
            float lift = Mathf.Sin(t / BounceSeconds * Mathf.PI) * BounceAngle;
            pivot.rotation = Quaternion.AngleAxis(FallAngle - lift, axis) * upright;
            yield return null;
        }

        pivot.rotation = Quaternion.AngleAxis(FallAngle, axis) * upright;
        yield return new WaitForSeconds(RestSeconds);

        // Sink as deep as the crown is wide, easing in.
        float depth = Mathf.Max(treeBounds.extents.x, treeBounds.extents.z) * 2f + 0.5f;
        Vector3 start = pivot.position;
        for (float t = 0f; t < SinkSeconds; t += Time.deltaTime)
        {
            float k = t / SinkSeconds;
            pivot.position = start + Vector3.down * depth * k * k;
            yield return null;
        }

        Destroy(pivot.gameObject);
    }

    private void Thud(Vector3 basePosition, Bounds treeBounds, Vector3 fallDirection, bool dropsLeaves, Color leafColor,
        AudioClip[] thudSounds, float thudVolume)
    {
        float length = treeBounds.size.y;
        Vector3 tip = basePosition + fallDirection * length;
        Vector3 side = Vector3.Cross(Vector3.up, fallDirection);

        // Dust puffs along the trunk where it hit the ground, rising a little.
        var emit = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        for (int i = 0; i < ThudDustPuffs; i++)
        {
            float along = Random.Range(0.15f, 1f);
            emit.position = Vector3.Lerp(basePosition, tip, along) + side * Random.Range(-1f, 1f) + Vector3.up * 0.2f;
            Vector2 flat = Random.insideUnitCircle * 1.5f;
            emit.velocity = new Vector3(flat.x, Random.Range(0.3f, 1f), flat.y);
            emit.startSize = Random.Range(ThudDustSize.x, ThudDustSize.y);
            dust.Emit(emit, 1);
        }

        // Leaves burst out of the crown where it landed (outer 60% of the trunk length).
        if (dropsLeaves)
        {
            emit = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int i = 0; i < ThudLeaves; i++)
            {
                emit.position = Vector3.Lerp(basePosition, tip, Random.Range(0.4f, 1f)) + side * Random.Range(-1.5f, 1.5f) + Vector3.up * 0.8f;
                Vector2 flat = Random.insideUnitCircle.normalized * Random.Range(1f, 3.5f);
                emit.velocity = new Vector3(flat.x, Random.Range(2f, 4.5f), flat.y);
                emit.startColor = LeafShade(leafColor);
                leaves.Emit(emit, 1);
            }
        }

        // Splinters from the cut.
        Aim(chips, basePosition + Vector3.up * 0.8f, Vector3.up);
        chips.Emit(ThudChips);

        CameraFollow.Shake(basePosition + fallDirection * length * 0.5f, ThudShake);
        SfxPlayer.Play(SfxCategory.Player, thudSounds, basePosition + fallDirection * length * 0.5f, thudVolume);
    }
}
