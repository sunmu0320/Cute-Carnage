using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Small centred "Really Remove?" window with the refund. Opened by the structure panel's Remove button.</summary>
[DefaultExecutionOrder(100)] // after PauseMenuUI, so Esc closes this window without pausing
public class RemoveConfirmUI : MonoBehaviour
{
    public static RemoveConfirmUI Instance { get; private set; }

    [SerializeField] private GameObject window;
    [SerializeField] private TextMeshProUGUI woodText;
    [SerializeField] private TextMeshProUGUI scrapText;
    [SerializeField] private Button removeButton;
    [SerializeField] private Button keepButton;

    private IPlacedSlot slot;
    private PlayerInteractor player;
    private int openedFrame;

    public bool IsOpen => window.activeSelf;

    private void Awake()
    {
        Instance = this;
        removeButton.onClick.AddListener(Remove);
        keepButton.onClick.AddListener(Close);
        window.SetActive(false);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void Open(IPlacedSlot target, PlayerInteractor interactor)
    {
        slot = target;
        player = interactor;
        openedFrame = Time.frameCount;
        slot.GetRefund(out int wood, out int scrap);
        woodText.text = $"+{wood}";
        scrapText.text = $"+{scrap}";
        window.SetActive(true);
    }

    public void Close()
    {
        slot = null;
        if (window != null) window.SetActive(false);
    }

    private bool IsValid => slot as Component != null && player != null && player.isActiveAndEnabled
        && GameManager.Instance != null && GameManager.Instance.IsDay && player.IsInteractableInRange(slot);

    private void Update()
    {
        if (!IsOpen || Time.timeScale <= 0f) return;
        if (!IsValid || Input.GetKeyDown(KeyCode.Escape)) Close();
        else if (Time.frameCount != openedFrame && Input.GetKeyDown(KeyCode.X)) Remove(); // not the X that opened it
    }

    private void Remove()
    {
        if (IsValid) TowerPadRegistry.Instance.Demolish(slot, player.ResourceManager);
        Close();
    }
}
