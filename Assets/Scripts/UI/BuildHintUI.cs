using TMPro;
using UnityEngine;

/// <summary>Key hints at the bottom of the screen while placing or carrying a tower, plus why a spot is refused.</summary>
public class BuildHintUI : MonoBehaviour
{
    public static BuildHintUI Instance { get; private set; }

    [SerializeField] private GameObject root;
    [SerializeField] private TextMeshProUGUI keysText;
    [SerializeField] private TextMeshProUGUI reasonText;

    private void Awake()
    {
        Instance = this;
        Hide();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void Show(string keys, string reason)
    {
        if (!root.activeSelf) root.SetActive(true);
        keysText.text = keys; // TMP ignores an unchanged string
        reasonText.text = reason ?? "";
    }

    public void Hide() => root.SetActive(false);
}
