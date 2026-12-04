using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Repair preview on an HP bar: a Filled Image drawn behind the real HP fill, reaching from the current HP to
/// current + repair amount, so only the part a repair would restore shows - pale green blinking, red when the
/// player can't afford it. Driven by <see cref="WorldGatherBar"/> and <see cref="StructureActionPanelUI"/>.
/// </summary>
[RequireComponent(typeof(Image))]
public class RepairPreviewFill : MonoBehaviour
{
    [SerializeField] Color affordColor = new Color(0.75f, 1f, 0.7f, 1f);
    [SerializeField] Color cannotAffordColor = new Color(1f, 0.35f, 0.3f, 1f);
    [SerializeField, Range(0f, 1f)] float minAlpha = 0.3f;
    [SerializeField, Range(0f, 1f)] float maxAlpha = 0.8f;
    [SerializeField, Min(0.1f)] float pulseSeconds = 1.2f;

    Image image;
    Color baseColor;

    Image Img => image != null ? image : image = GetComponent<Image>();

    /// <summary>Shows current..current+extra (both 0..1 of max HP); extra &lt;= 0 hides it.</summary>
    public void Set(float current, float extra, bool canAfford)
    {
        bool show = extra > 0f;
        if (gameObject.activeSelf != show)
            gameObject.SetActive(show);
        if (!show)
            return;
        Img.fillAmount = Mathf.Clamp01(current + extra);
        baseColor = canAfford ? affordColor : cannotAffordColor;
    }

    // Decorative blink only while the preview is visible (CLAUDE.md rule 6 exception, like the HUD clouds).
    void Update()
    {
        float t = 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.PI * 2f / pulseSeconds);
        Color c = baseColor;
        c.a = Mathf.Lerp(minAlpha, maxAlpha, t);
        Img.color = c;
    }
}
