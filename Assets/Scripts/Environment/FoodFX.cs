using System.Collections;
using UnityEngine;

/// <summary>
/// Food can pickup effects. One shared copy of Resources/FoodPickup (child particle systems Dust, Stars) is created
/// on first use and only Emits on demand, like ScrapFX. Module settings live in the prefab.
/// Pull: a little brown dust at the can's base (the can's tip is SimpleShake.Wobble, done by the caller).
/// Collect: a copy of the can hops up with squash and stretch and pops at the top into twinkle stars and a white
/// puff (the real node is already depleted). The "flies into the HUD" part is ResourcePickupFX.
/// The idle glint on cans is a looping child particle system on the food prefabs (FoodGlint).
/// </summary>
public class FoodFX : MonoBehaviour
{
    private static FoodFX instance;

    private static readonly Vector2Int PullDust = new Vector2Int(2, 3);
    private static readonly Color PullDustColor = new Color(0.62f, 0.5f, 0.38f);

    private const float SquashSeconds = 0.08f;
    private const float HopSeconds = 0.3f;
    private const float HopHeight = 0.7f;
    private const float PopSeconds = 0.1f;
    private const int PopStars = 8;
    private const int PopPuffs = 4;
    private static readonly Color PopPuffColor = new Color(0.95f, 0.93f, 0.9f);

    private ParticleSystem dust, stars;

    public static void PlayPull(Bounds can)
    {
        if (!EnsureInstance())
            return;
        Vector3 basePos = new Vector3(can.center.x, can.min.y + 0.05f, can.center.z);
        instance.EmitPuffs(basePos, Random.Range(PullDust.x, PullDust.y + 1), PullDustColor, 0.25f, 0.4f, can.extents.x);
    }

    /// <summary>The last rattle. Call before the node is deactivated.</summary>
    public static void PlayCollect(ResourceNode node, AudioClip[] sounds, float volume)
    {
        if (node == null || !EnsureInstance())
            return;

        Transform proxy = ScrapFX.CopyVisual(node);
        if (proxy != null)
            instance.StartCoroutine(instance.HopRoutine(proxy, ScrapFX.BoundsOf(node)));
        SfxPlayer.Play(SfxCategory.Player, sounds, node.transform.position, volume);
    }

    private static bool EnsureInstance()
    {
        if (instance != null)
            return true;

        GameObject prefab = Resources.Load<GameObject>("FoodPickup");
        if (prefab == null)
            return false;
        instance = Instantiate(prefab).AddComponent<FoodFX>();
        return true;
    }

    private void Awake()
    {
        dust = Find("Dust");
        stars = Find("Stars");
    }

    private ParticleSystem Find(string childName)
    {
        Transform child = transform.Find(childName);
        ParticleSystem ps = child != null ? child.GetComponent<ParticleSystem>() : null;
        if (ps == null)
        {
            Debug.LogError($"[FoodFX] Resources/FoodPickup is missing child particle system '{childName}'.", this);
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

    private void EmitPuffs(Vector3 at, int count, Color color, float sizeMin, float sizeMax, float spread)
    {
        var emit = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        for (int i = 0; i < count; i++)
        {
            Vector2 flat = Random.insideUnitCircle;
            emit.position = at + new Vector3(flat.x, 0f, flat.y) * spread;
            emit.velocity = new Vector3(flat.x * 0.6f, Random.Range(0.2f, 0.6f), flat.y * 0.6f);
            emit.startSize = Random.Range(sizeMin, sizeMax);
            emit.startColor = color;
            dust.Emit(emit, 1);
        }
    }

    private void EmitStars(Vector3 at, int count)
    {
        var emit = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        for (int i = 0; i < count; i++)
        {
            Vector3 dir = Random.onUnitSphere;
            dir.y = Mathf.Abs(dir.y) * 0.8f + 0.2f;
            emit.position = at;
            emit.velocity = dir.normalized * Random.Range(1.2f, 2.5f);
            stars.Emit(emit, 1);
        }
    }

    // Squash, spring up stretched, pop at the top.
    private IEnumerator HopRoutine(Transform pivot, Bounds can)
    {
        Vector3 start = pivot.position;
        for (float t = 0f; t < SquashSeconds; t += Time.deltaTime)
        {
            float k = t / SquashSeconds;
            pivot.localScale = new Vector3(Mathf.Lerp(1f, 1.2f, k), Mathf.Lerp(1f, 0.7f, k), Mathf.Lerp(1f, 1.2f, k));
            yield return null;
        }

        for (float t = 0f; t < HopSeconds; t += Time.deltaTime)
        {
            float k = t / HopSeconds;
            float rise = 1f - (1f - k) * (1f - k); // fast up, slowing at the top
            pivot.position = start + Vector3.up * HopHeight * rise;
            float stretch = Mathf.Lerp(1.3f, 1f, k);
            pivot.localScale = new Vector3(1f / Mathf.Sqrt(stretch), stretch, 1f / Mathf.Sqrt(stretch));
            pivot.Rotate(Vector3.up, 540f * Time.deltaTime, Space.World);
            yield return null;
        }

        Vector3 popAt = pivot.position + Vector3.up * can.extents.y;
        EmitStars(popAt, PopStars);
        EmitPuffs(popAt, PopPuffs, PopPuffColor, 0.3f, 0.5f, 0.1f);

        Vector3 scale = pivot.localScale;
        for (float t = 0f; t < PopSeconds; t += Time.deltaTime)
        {
            pivot.localScale = scale * (1f - t / PopSeconds);
            yield return null;
        }
        Destroy(pivot.gameObject);
    }
}
