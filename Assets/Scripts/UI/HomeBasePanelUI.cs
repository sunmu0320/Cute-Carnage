using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Home base window (day only): base level, tower limit, upgrade and build buttons.
/// Values refresh on events while open; Update only reads keys and closes the window when the player leaves.</summary>
[DefaultExecutionOrder(100)] // after PlayerInteractor, like StructureActionPanelUI
public class HomeBasePanelUI : MonoBehaviour
{
    public static HomeBasePanelUI Instance { get; private set; }

    [SerializeField] private GameObject window;
    [SerializeField] private TextMeshProUGUI levelText;
    [SerializeField] private TextMeshProUGUI towersText;
    [SerializeField] private TextMeshProUGUI nextText;
    [SerializeField] private Button upgradeButton;
    [SerializeField] private GameObject costRoot;
    [SerializeField] private TextMeshProUGUI woodText;
    [SerializeField] private TextMeshProUGUI scrapText;
    [SerializeField] private Button buildButton;
    [SerializeField] private Button closeButton;
    [SerializeField, Min(0.5f), Tooltip("The window closes when the player is farther than this from the base.")]
    private float stayOpenDistance = 4f;

    private HomeBaseInteractable target;
    private PlayerInteractor player;
    private ResourceManager resources;
    private int openedFrame;

    public bool IsOpen => window.activeSelf;

    private void Awake()
    {
        Instance = this;
        upgradeButton.onClick.AddListener(Upgrade);
        buildButton.onClick.AddListener(Build);
        closeButton.onClick.AddListener(Close);
        window.SetActive(false);
    }

    private void OnDestroy()
    {
        Close();
        if (Instance == this) Instance = null;
    }

    public void Open(HomeBaseInteractable homeBase, PlayerInteractor interactor)
    {
        if (IsOpen || TowerPadRegistry.Instance == null) return;
        target = homeBase;
        player = interactor;
        resources = interactor.ResourceManager;
        openedFrame = Time.frameCount;
        TowerPadRegistry.Instance.OnChanged += Refresh;
        if (resources != null) resources.OnResourcesChanged += Refresh;
        window.SetActive(true);
        Refresh();
    }

    public void Close()
    {
        if (TowerPadRegistry.Instance != null) TowerPadRegistry.Instance.OnChanged -= Refresh;
        if (resources != null) resources.OnResourcesChanged -= Refresh;
        resources = null;
        if (window != null) window.SetActive(false);
    }

    private void Update()
    {
        if (!IsOpen || Time.timeScale <= 0f) return;
        if (Input.GetKeyDown(KeyCode.Escape) || player == null || !player.isActiveAndEnabled
            || !target.CanInteract(player) || target.DistanceTo(player.transform.position) > stayOpenDistance)
        {
            Close();
            return;
        }

        if (Time.frameCount != openedFrame && Input.GetKeyDown(KeyCode.E) && upgradeButton.interactable)
            Upgrade();
    }

    private void Upgrade() => TowerPadRegistry.Instance.TryUpgradeBase(resources);

    private void Build()
    {
        if (BuildModeController.Instance != null) BuildModeController.Instance.BeginPlacing(); // closes this window
    }

    private void Refresh()
    {
        TowerPadRegistry registry = TowerPadRegistry.Instance;
        TowerPadRegistry.BaseLevel? next = registry.NextLevel;
        levelText.text = $"LV {registry.Level}";
        towersText.text = $"{registry.Count} / {registry.MaxTowers}";
        nextText.text = next != null ? $"{next.Value.maxTowers}" : "MAX";
        costRoot.SetActive(next != null);
        upgradeButton.interactable = next != null && resources != null
            && resources.HasResource(ResourceType.Wood, next.Value.woodCost)
            && resources.HasResource(ResourceType.Scrap, next.Value.scrapCost);
        if (next == null) return;
        woodText.text = next.Value.woodCost.ToString();
        scrapText.text = next.Value.scrapCost.ToString();
    }
}
