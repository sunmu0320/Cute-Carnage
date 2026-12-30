using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Swaps the HUD's paper panels and text between the day (light) and night (dark) look.
/// Runs once per phase change; GameOver/Victory keep whatever was showing. Lists are filled by PaperUISkin.</summary>
public class PaperHudTheme : MonoBehaviour
{
    [SerializeField] private Image[] sheets;
    [SerializeField] private Image[] clouds;
    [SerializeField] private Graphic[] stains;
    [SerializeField] private TextMeshProUGUI[] texts;
    [SerializeField] private Sprite daySheet;
    [SerializeField] private Sprite nightSheet;
    [SerializeField] private Sprite dayCloud;
    [SerializeField] private Sprite nightCloud;
    [Tooltip("Night clouds are light on dark, which reads much stronger; keep the alpha low.")]
    [SerializeField] private Color nightCloudTint = new Color(1f, 1f, 1f, 0.35f);
    [SerializeField] private Color dayStain = new Color32(134, 84, 30, 56);
    [SerializeField] private Color nightStain = new Color32(16, 8, 10, 74);
    [SerializeField] private Color dayText = new Color32(0x33, 0x29, 0x1F, 0xFF);
    [SerializeField] private Color nightText = new Color32(0xF3, 0xE6, 0xC6, 0xFF);

    private bool started;
    private bool subscribed;

    private void Start()
    {
        started = true;
        Subscribe();
    }

    private void OnEnable()
    {
        if (started)
            Subscribe();
    }

    private void OnDisable()
    {
        if (subscribed && GameManager.Instance != null)
            GameManager.Instance.OnPhaseChanged -= HandlePhaseChanged;
        subscribed = false;
    }

    private void Subscribe()
    {
        if (subscribed || GameManager.Instance == null)
            return;

        GameManager.Instance.OnPhaseChanged += HandlePhaseChanged;
        subscribed = true;
        HandlePhaseChanged(GameManager.Instance.CurrentPhase);
    }

    private void HandlePhaseChanged(GameManager.GamePhase phase)
    {
        if (phase == GameManager.GamePhase.Day)
            Apply(false);
        else if (phase == GameManager.GamePhase.Night)
            Apply(true);
    }

    public void Apply(bool night)
    {
        foreach (Image sheet in sheets) sheet.sprite = night ? nightSheet : daySheet;
        foreach (Image cloud in clouds)
        {
            cloud.sprite = night ? nightCloud : dayCloud;
            cloud.color = night ? nightCloudTint : Color.white;
        }
        foreach (Graphic stain in stains) stain.color = night ? nightStain : dayStain;
        foreach (TextMeshProUGUI text in texts) text.color = night ? nightText : dayText;
    }
}
