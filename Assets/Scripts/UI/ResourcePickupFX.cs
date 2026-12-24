using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// "You got it" feedback when a resource node is gathered (called from ResourceNode.OnInteract, after the amount
/// is already added). A few 3D tokens pop out of the node and bounce, get sucked into the player, then each turns
/// into its 2D HUD icon that flies into the matching HUD slot; the slot icon bumps on arrival.
/// The resource total is real immediately — only the HUD number lags: HUDController subtracts PendingDisplay(type)
/// until each icon lands. Tokens are temporary Unity primitives (wood = light-brown cylinder, scrap = grey disc,
/// food = red sphere) until real models exist.
/// </summary>
public class ResourcePickupFX : MonoBehaviour
{
    private static ResourcePickupFX instance;

    // One token per resource gained (so +1 / +2 / upgraded yields read at a glance), capped for big amounts.
    private const int MaxTokens = 8;
    private const float TokenSizeMultiplier = 5f;
    private const float TokenStagger = 0.08f;
    private const float PopSeconds = 0.55f;
    private static readonly Vector2 PopUpSpeed = new Vector2(3f, 4f);
    private static readonly Vector2 PopSideSpeed = new Vector2(0.8f, 1.5f);
    private const float PopGravity = 14f;
    private const float Bounce = 0.35f;
    private const float SuckSeconds = 0.3f;
    private const float PlayerChestHeight = 1.0f;
    private const float IconFlySeconds = 0.5f;
    private const float IconArcPixels = 80f;
    private const float IconStartScale = 1.5f;
    private const float BumpScale = 1.35f;
    private const float BumpSeconds = 0.2f;

    private readonly Dictionary<ResourceType, int> pending = new Dictionary<ResourceType, int>();
    private readonly Dictionary<ResourceType, Material> materials = new Dictionary<ResourceType, Material>();
    private readonly Dictionary<RectTransform, Coroutine> bumps = new Dictionary<RectTransform, Coroutine>();
    private readonly Dictionary<RectTransform, Vector3> iconBaseScale = new Dictionary<RectTransform, Vector3>();
    private readonly Dictionary<ResourceType, (AudioClip[] clips, float volume)> arrivalSounds = new Dictionary<ResourceType, (AudioClip[], float)>();
    private HUDController hud;

    /// <summary>Fires when PendingDisplay of any type changes.</summary>
    public static event System.Action PendingChanged;

    /// <summary>Amount already added to the ResourceManager whose HUD icons haven't landed yet.</summary>
    public static int PendingDisplay(ResourceType type)
    {
        return instance != null && instance.pending.TryGetValue(type, out int value) ? value : 0;
    }

    /// <summary>UI sound played each time an icon of this type lands in its HUD slot (same moment the
    /// slot bumps and the HUD number goes up). Set before the node pays out.</summary>
    public static void SetArrivalSound(ResourceType type, AudioClip[] clips, float volume)
    {
        EnsureInstance();
        instance.arrivalSounds[type] = (clips, volume);
    }

    public static void Play(ResourceType type, int amount, Vector3 origin, Transform player)
    {
        if (amount <= 0 || player == null)
            return;
        EnsureInstance();

        instance.pending[type] = PendingDisplay(type) + amount;
        PendingChanged?.Invoke();
        int tokens = Mathf.Min(amount, MaxTokens);
        for (int i = 0; i < tokens; i++)
        {
            // One resource per token; past the cap the last token carries the rest.
            int share = i == tokens - 1 ? amount - (tokens - 1) : 1;
            instance.StartCoroutine(instance.TokenRoutine(type, share, origin, player, i * TokenStagger));
        }
    }

    private static void EnsureInstance()
    {
        if (instance == null)
            instance = new GameObject("ResourcePickupFX").AddComponent<ResourcePickupFX>();
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
        foreach (Material m in materials.Values)
            Destroy(m);
    }

    private IEnumerator TokenRoutine(ResourceType type, int share, Vector3 origin, Transform player, float delay)
    {
        if (delay > 0f)
            yield return new WaitForSeconds(delay);

        Transform token = CreateToken(type);
        token.position = origin;
        Quaternion spinAxis = Random.rotation;
        float spinSpeed = Random.Range(360f, 720f);

        // Pop out and bounce once on the node's ground level.
        Vector2 flat = Random.insideUnitCircle.normalized * Random.Range(PopSideSpeed.x, PopSideSpeed.y);
        Vector3 velocity = new Vector3(flat.x, Random.Range(PopUpSpeed.x, PopUpSpeed.y), flat.y);
        // origin is 0.6 m above the node base; keep the token's body above the ground when it bounces.
        float groundY = origin.y - 0.6f + token.GetComponent<Renderer>().bounds.extents.y;
        Vector3 pos = origin;
        for (float t = 0f; t < PopSeconds && player != null; t += Time.deltaTime)
        {
            velocity.y -= PopGravity * Time.deltaTime;
            pos += velocity * Time.deltaTime;
            if (pos.y < groundY && velocity.y < 0f)
            {
                pos.y = groundY;
                velocity.y = -velocity.y * Bounce;
                velocity.x *= 0.6f;
                velocity.z *= 0.6f;
            }
            token.position = pos;
            token.rotation = Quaternion.AngleAxis(spinSpeed * t, spinAxis * Vector3.up) * spinAxis;
            yield return null;
        }

        // Sucked into the player's chest.
        Vector3 from = token.position;
        Vector3 baseScale = token.localScale;
        for (float t = 0f; t < SuckSeconds && player != null; t += Time.deltaTime)
        {
            float k = t / SuckSeconds;
            token.position = Vector3.Lerp(from, player.position + Vector3.up * PlayerChestHeight, k * k);
            token.localScale = baseScale * (1f - 0.5f * k);
            yield return null;
        }

        Vector3 handoff = player != null ? player.position + Vector3.up * PlayerChestHeight : token.position;
        Destroy(token.gameObject);
        yield return IconRoutine(type, handoff);
        Release(type, share);
    }

    // The HUD icon flies from the player's screen position into its slot.
    private IEnumerator IconRoutine(ResourceType type, Vector3 worldFrom)
    {
        if (hud == null)
            hud = FindFirstObjectByType<HUDController>();
        RectTransform target = hud != null ? hud.GetResourceIcon(type) : null;
        Camera cam = Camera.main;
        Image targetImage = target != null ? target.GetComponent<Image>() : null;
        if (target == null || cam == null || targetImage == null || !target.gameObject.activeInHierarchy)
            yield break;

        Canvas canvas = target.GetComponentInParent<Canvas>().rootCanvas;
        var icon = new GameObject("PickupIcon", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        icon.SetParent(canvas.transform, false);
        icon.SetAsLastSibling();
        Image image = icon.GetComponent<Image>();
        image.sprite = targetImage.sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
        icon.sizeDelta = target.rect.size;

        Camera uiCam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        Vector2 start = cam.WorldToScreenPoint(worldFrom);
        for (float t = 0f; t < IconFlySeconds; t += Time.deltaTime)
        {
            if (target == null)
                break;
            float k = t / IconFlySeconds;
            float eased = 1f - (1f - k) * (1f - k);
            Vector2 end = RectTransformUtility.WorldToScreenPoint(uiCam, target.position);
            Vector2 screen = Vector2.Lerp(start, end, eased) + Vector2.up * Mathf.Sin(k * Mathf.PI) * IconArcPixels;
            if (RectTransformUtility.ScreenPointToWorldPointInRectangle((RectTransform)canvas.transform, screen, uiCam, out Vector3 world))
                icon.position = world;
            icon.localScale = Vector3.one * Mathf.Lerp(IconStartScale, 1f, eased);
            yield return null;
        }

        Destroy(icon.gameObject);
        if (target != null)
            Bump(target);
        if (arrivalSounds.TryGetValue(type, out var sound))
            SfxPlayer.Play(SfxCategory.UI, sound.clips, Vector3.zero, sound.volume);
    }

    private void Release(ResourceType type, int share)
    {
        if (!pending.TryGetValue(type, out int value))
            return;
        pending[type] = Mathf.Max(0, value - share);
        PendingChanged?.Invoke();
    }

    private void Bump(RectTransform icon)
    {
        if (!iconBaseScale.ContainsKey(icon))
            iconBaseScale[icon] = icon.localScale;
        if (bumps.TryGetValue(icon, out Coroutine running) && running != null)
            StopCoroutine(running);
        bumps[icon] = StartCoroutine(BumpRoutine(icon, iconBaseScale[icon]));
    }

    private IEnumerator BumpRoutine(RectTransform icon, Vector3 baseScale)
    {
        for (float t = 0f; t < BumpSeconds && icon != null; t += Time.deltaTime)
        {
            float k = t / BumpSeconds;
            icon.localScale = baseScale * Mathf.Lerp(BumpScale, 1f, k * k);
            yield return null;
        }
        if (icon != null)
            icon.localScale = baseScale;
    }

    // Temporary primitive tokens until real models exist.
    private Transform CreateToken(ResourceType type)
    {
        PrimitiveType shape;
        Vector3 scale;
        switch (type)
        {
            case ResourceType.Wood: shape = PrimitiveType.Cylinder; scale = new Vector3(0.14f, 0.13f, 0.14f); break; // short log
            case ResourceType.Scrap: shape = PrimitiveType.Cylinder; scale = new Vector3(0.2f, 0.025f, 0.2f); break; // disc
            default: shape = PrimitiveType.Sphere; scale = Vector3.one * 0.17f; break;
        }

        GameObject go = GameObject.CreatePrimitive(shape);
        Destroy(go.GetComponent<Collider>());
        go.name = type + "Token";
        go.transform.localScale = scale * TokenSizeMultiplier;
        Renderer renderer = go.GetComponent<Renderer>();
        renderer.sharedMaterial = MaterialFor(type);
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go.transform;
    }

    private Material MaterialFor(ResourceType type)
    {
        if (materials.TryGetValue(type, out Material m))
            return m;

        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        Color color;
        float smoothness, metallic = 0f;
        switch (type)
        {
            case ResourceType.Wood: color = new Color(0.78f, 0.58f, 0.36f); smoothness = 0.15f; break;
            case ResourceType.Scrap: color = new Color(0.6f, 0.62f, 0.65f); smoothness = 0.6f; metallic = 0.6f; break;
            default: color = new Color(0.85f, 0.18f, 0.15f); smoothness = 0.45f; break;
        }
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", smoothness);
        m.SetFloat("_Metallic", metallic);
        materials[type] = m;
        return m;
    }
}
