using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>"YOU DIED" screen content: dark shade fades in, then blood runs down from the top edge and out of the
/// letters (UI/BloodFlow reads the Image alpha as flow progress). Plays once each time it is shown.</summary>
public class DeathScreenUI : MonoBehaviour
{
    [SerializeField] private Image shade;
    [SerializeField] private Image bloodTop;
    [SerializeField] private Image title;
    [SerializeField] private Image[] splats;
    [Header("Seconds")]
    [SerializeField, Min(0.01f)] private float shadeSeconds = 0.8f;
    [SerializeField, Min(0.01f)] private float bloodSeconds = 4f;
    [SerializeField] private float titleDelay = 0.4f;
    [SerializeField, Min(0.01f)] private float titleSeconds = 2.6f;
    [Tooltip("First corner splat; the others follow 0.35 s apart.")]
    [SerializeField] private float splatDelay = 0.25f;

    private void OnEnable() => StartCoroutine(Play());

    private IEnumerator Play()
    {
        float end = Mathf.Max(shadeSeconds, bloodSeconds, titleDelay + titleSeconds);
        for (float t = 0f; t < end; t += Time.unscaledDeltaTime)
        {
            Show(t);
            yield return null;
        }
        Show(end);
    }

    private void Show(float t)
    {
        SetAlpha(shade, Mathf.SmoothStep(0f, 1f, t / shadeSeconds));
        SetAlpha(bloodTop, Flow(t / bloodSeconds));
        SetAlpha(title, Flow((t - titleDelay) / titleSeconds));
        for (int i = 0; i < splats.Length; i++)
            SetAlpha(splats[i], Flow((t - splatDelay - i * 0.35f) / 0.3f));
    }

    // Runs fast at first, then slows down like thick liquid.
    private static float Flow(float t) => 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 2f);

    private static void SetAlpha(Image image, float alpha)
    {
        Color c = image.color;
        c.a = alpha;
        image.color = c;
    }
}
