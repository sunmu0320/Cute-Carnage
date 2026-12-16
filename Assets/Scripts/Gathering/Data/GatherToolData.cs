using UnityEngine;

[CreateAssetMenu(fileName = "GatherTool", menuName = "Cute Carnage/Gathering/Tool")]
public sealed class GatherToolData : ScriptableObject
{
    [Header("Identity")]
    [SerializeField, Tooltip("Stable save key, independent of display name.")] string toolId;
    [SerializeField] string displayName;
    [SerializeField] GatherToolType toolType;
    [SerializeField] Sprite icon;

    [Header("Visual")]
    [SerializeField, Tooltip("Optional until a tool model is available.")] GameObject toolPrefab;
    [SerializeField] GatherToolSocket attachmentSocket;
    [SerializeField] Vector3 localPosition;
    [SerializeField] Vector3 localRotation;
    [SerializeField] Vector3 localScale = Vector3.one;

    [Header("Base Stats")]
    [SerializeField, Min(1)] int gatherPower = 2;
    [SerializeField, Min(.01f)] float gatherSpeed = 1f;

    public string ToolId => toolId;
    public string DisplayName => displayName;
    public GatherToolType ToolType => toolType;
    public Sprite Icon => icon;
    public GameObject ToolPrefab => toolPrefab;
    public GatherToolSocket AttachmentSocket => attachmentSocket;
    public Vector3 LocalPosition => localPosition;
    public Quaternion LocalRotation => Quaternion.Euler(localRotation);
    public Vector3 LocalScale => localScale;
    public int GatherPower => Mathf.Max(1, gatherPower);
    public float GatherSpeed => Mathf.Max(.01f, gatherSpeed);
}
