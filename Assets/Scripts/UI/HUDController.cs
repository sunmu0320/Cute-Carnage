using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public class HUDController : MonoBehaviour
{
    [Header("Player HP (Top Left)")]
    [SerializeField] private TextMeshProUGUI hpText;
    [Tooltip("Optional. Filled (Horizontal) Image for the HP gauge.")]
    [SerializeField] private Image hpBarFillImage;

    [Header("Player Hunger (Top Left, below HP)")]
    [Tooltip("Optional. If assigned, HUD shows current/max hunger on hungerText.")]
    [SerializeField] private HungerSystem hungerSystem;

    [Tooltip("Optional. TMP line directly under HP; format: Hunger 80 / 100.")]
    [SerializeField] private TextMeshProUGUI hungerText;
    [Tooltip("Optional. Filled (Horizontal) Image for the hunger (satiety) gauge.")]
    [SerializeField] private Image hungerBarFillImage;

    [Header("Gameplay Sources (Optional)")]
    [Tooltip("Optional. If assigned, HUD will read current/max HP from this component.")]
    [SerializeField] private PlayerHealth playerHealth;
    [Tooltip("Optional. If assigned, HUD will read Food/Scrap/Wood totals from this component.")]
    [SerializeField] private ResourceManager resourceManager;

    [Header("Base HP (Bottom Center)")]
    [Tooltip("Optional. If assigned, HUD will read current/max HP from this BaseCore.")]
    [SerializeField] private BaseCore baseCore;
    [Tooltip("Optional. Filled Image used for the fixed Screen Space Base HP bar.")]
    [SerializeField] private Image baseHpBarFillImage;
    [Tooltip("Optional. Root hidden while no valid BaseCore exists.")]
    [SerializeField] private GameObject baseHpBarRoot;
    [Tooltip("Optional. TMP centred on the Base HP bar; format: 150 / 200.")]
    [SerializeField] private TextMeshProUGUI baseHpText;

    [Header("Resources (Bottom Left) - No Fuel")]
    [SerializeField] private TextMeshProUGUI foodText;
    [SerializeField] private TextMeshProUGUI scrapText;
    [SerializeField] private TextMeshProUGUI woodText;

    // What the listeners below are currently attached to.
    private PlayerHealth boundHealth;
    private HungerSystem boundHunger;
    private ResourceManager boundResources;
    private BaseCore boundBase;
    private bool subscribedToPhaseChanges;

    private void Awake() => ApplyPlaceholderText();

    private void OnEnable()
    {
        if (!Application.isPlaying)
            return;

        ResourcePickupFX.PendingChanged += RefreshResources;
        ConnectSources();
    }

    // Again once every Awake in the scene has run: GameManager.Instance and starting values exist by now.
    private void Start()
    {
        if (Application.isPlaying)
            ConnectSources();
    }

    private void OnDisable()
    {
        if (!Application.isPlaying)
            return;

        ResourcePickupFX.PendingChanged -= RefreshResources;
        if (subscribedToPhaseChanges && GameManager.Instance != null)
            GameManager.Instance.OnPhaseChanged -= HandlePhaseChanged;
        subscribedToPhaseChanges = false;
        Unbind();
    }

    private void HandlePhaseChanged(GameManager.GamePhase phase) => ConnectSources();

    /// <summary>Finds any missing source, listens to it and shows its current value. Runs on enable, start and
    /// phase change only; in between, each value updates from its own change event.</summary>
    private void ConnectSources()
    {
        if (!subscribedToPhaseChanges && GameManager.Instance != null)
        {
            GameManager.Instance.OnPhaseChanged += HandlePhaseChanged;
            subscribedToPhaseChanges = true;
        }

        if (playerHealth == null)
            playerHealth = FindFirstObjectByType<PlayerHealth>();
        if (hungerSystem == null)
            hungerSystem = FindFirstObjectByType<HungerSystem>();
        if (resourceManager == null)
            resourceManager = ResourceManager.FindInActiveLoadedScene();
        if (!IsValidActiveSceneBaseCore(baseCore))
            baseCore = FindBaseCoreInActiveScene();

        Unbind();
        boundHealth = playerHealth;
        boundHunger = hungerSystem;
        boundResources = resourceManager;
        boundBase = baseCore;
        if (boundHealth != null) boundHealth.onHealthChanged.AddListener(UpdateHP);
        if (boundHunger != null) boundHunger.OnHungerChanged += RefreshHunger;
        if (boundResources != null) boundResources.OnResourcesChanged += RefreshResources;
        if (boundBase != null) boundBase.OnHpChanged += RefreshBaseHp;

        if (playerHealth != null)
            UpdateHP(playerHealth.CurrentHealth, playerHealth.MaxHealth);
        RefreshHunger();
        RefreshResources();
        RefreshBaseHp();
    }

    private void Unbind()
    {
        if (boundHealth != null) boundHealth.onHealthChanged.RemoveListener(UpdateHP);
        if (boundHunger != null) boundHunger.OnHungerChanged -= RefreshHunger;
        if (boundResources != null) boundResources.OnResourcesChanged -= RefreshResources;
        if (boundBase != null) boundBase.OnHpChanged -= RefreshBaseHp;
        boundHealth = null;
        boundHunger = null;
        boundResources = null;
        boundBase = null;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        // Keep the UI foundation visible even before Play Mode.
        // This is safe because everything is null-checked.
        ApplyPlaceholderText();
    }
#endif

    /// <summary>The slot icon (sibling "Icon" of the count text) that pickup icons fly into.</summary>
    public RectTransform GetResourceIcon(ResourceType type)
    {
        TextMeshProUGUI text = type == ResourceType.Food ? foodText : type == ResourceType.Scrap ? scrapText : woodText;
        if (text == null)
            return null;
        Transform icon = text.transform.parent != null ? text.transform.parent.Find("Icon") : null;
        return icon != null ? (RectTransform)icon : text.rectTransform;
    }

    public void UpdateHP(int current, int max)
    {
        SetTextOrIgnore(hpText, $"{current} / {max}");
        SetFillOrIgnore(hpBarFillImage, current, max);
    }

    private void ApplyPlaceholderText()
    {
        SetTextOrIgnore(hpText, "100 / 100");
        SetTextOrIgnore(hungerText, GetFallbackHungerText());
        SetTextOrIgnore(foodText, "0");
        SetTextOrIgnore(scrapText, "0");
        SetTextOrIgnore(woodText, "0");
    }

    private void RefreshResources()
    {
        SetTextOrIgnore(foodText, ShownAmount(ResourceType.Food));
        SetTextOrIgnore(scrapText, ShownAmount(ResourceType.Scrap));
        SetTextOrIgnore(woodText, ShownAmount(ResourceType.Wood));
    }

    // Pickup icons still flying to the HUD: their amount is shown when they land.
    private string ShownAmount(ResourceType type) => resourceManager == null
        ? "0"
        : Mathf.Max(0, resourceManager.GetAmount(type) - ResourcePickupFX.PendingDisplay(type)).ToString();

    private void RefreshHunger()
    {
        int current = hungerSystem != null ? Mathf.RoundToInt(hungerSystem.CurrentHunger) : 100;
        int max = hungerSystem != null ? Mathf.RoundToInt(hungerSystem.MaxHunger) : 100;
        SetTextOrIgnore(hungerText, $"{current} / {max}");
        SetFillOrIgnore(hungerBarFillImage, current, max);
    }

    private void RefreshBaseHp()
    {
        bool hasBase = IsValidActiveSceneBaseCore(baseCore);
        if (baseHpBarRoot != null)
            baseHpBarRoot.SetActive(hasBase);
        if (!hasBase)
            return;

        if (baseHpBarFillImage != null)
            baseHpBarFillImage.fillAmount = baseCore.MaxHp > 0f ? Mathf.Clamp01(baseCore.CurrentHp / baseCore.MaxHp) : 0f;
        // Ceil so a non-destroyed base never reads 0.
        SetTextOrIgnore(baseHpText, $"{Mathf.CeilToInt(baseCore.CurrentHp)} / {Mathf.RoundToInt(baseCore.MaxHp)}");
    }

    private static BaseCore FindBaseCoreInActiveScene()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        BaseCore[] candidates = FindObjectsByType<BaseCore>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < candidates.Length; i++)
        {
            if (IsBaseCoreInScene(candidates[i], activeScene))
                return candidates[i];
        }

        return null;
    }

    private static bool IsValidActiveSceneBaseCore(BaseCore candidate)
    {
        return candidate != null
            && candidate.isActiveAndEnabled
            && candidate.gameObject.activeInHierarchy
            && IsBaseCoreInScene(candidate, SceneManager.GetActiveScene());
    }

    private static bool IsBaseCoreInScene(BaseCore candidate, Scene scene)
    {
        return candidate != null
            && scene.IsValid()
            && scene.isLoaded
            && candidate.gameObject.scene == scene;
    }

    private static string GetFallbackHungerText() => "100 / 100";

    private static void SetFillOrIgnore(Image target, int current, int max)
    {
        if (target == null)
            return;

        target.fillAmount = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;
    }

    private static void SetTextOrIgnore(TextMeshProUGUI target, string value)
    {
        if (target == null)
            return;

        target.text = value;
    }

}

