using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class PlayerGatherEquipment : MonoBehaviour
{
    [SerializeField] Transform rightSocket;
    [SerializeField] Transform leftSocket;
    [SerializeField] GameObject heldItemRoot;

    readonly Dictionary<GameObject, GameObject> models = new();
    GameObject activeModel;
    internal Transform ImpactPoint { get; private set; }
    bool restoreHeldItem;
    public GatherToolData CurrentTool { get; private set; }

    internal void Equip(GatherToolData tool)
    {
        Unequip();
        if (!isActiveAndEnabled || !tool) return;

        CurrentTool = tool;
        restoreHeldItem = heldItemRoot && heldItemRoot.activeSelf;
        if (restoreHeldItem) heldItemRoot.SetActive(false);

        // A tool can contribute stats before its art is ready.
        var prefab = tool.ToolPrefab;
        if (!prefab) return;
        var socket = tool.AttachmentSocket == GatherToolSocket.LeftHand ? leftSocket : rightSocket;
        if (!socket)
        {
            Debug.LogWarning($"Missing {tool.AttachmentSocket} socket for {tool.name}", this);
            return;
        }

        if (!models.TryGetValue(prefab, out activeModel) || !activeModel)
        {
            // Prepare the visual while inactive so it never participates in physics.
            var staging = new GameObject("Gather tool staging");
            staging.SetActive(false);
            activeModel = Instantiate(prefab, staging.transform, false);
            activeModel.SetActive(false);
            foreach (var collider in activeModel.GetComponentsInChildren<Collider>(true))
                collider.enabled = false;
            foreach (var body in activeModel.GetComponentsInChildren<Rigidbody>(true))
            {
                body.isKinematic = true;
                body.detectCollisions = false;
            }
            models[prefab] = activeModel;
            activeModel.transform.SetParent(socket, false);
            Destroy(staging);
        }
        var grip = activeModel.transform;
        ImpactPoint = grip.Find("ImpactPoint");
        if (grip.parent != socket) grip.SetParent(socket, false);
        grip.SetLocalPositionAndRotation(tool.LocalPosition, tool.LocalRotation);
        grip.localScale = tool.LocalScale;
        activeModel.SetActive(true);
    }

    /// <summary>Puts the weapon away without taking a tool (both hands needed). Unequip brings it back.</summary>
    internal void EmptyHands()
    {
        Unequip();
        restoreHeldItem = heldItemRoot && heldItemRoot.activeSelf;
        if (restoreHeldItem) heldItemRoot.SetActive(false);
    }

    internal void Unequip()
    {
        if (activeModel) activeModel.SetActive(false);
        activeModel = null;
        ImpactPoint = null;
        CurrentTool = null;
        if (restoreHeldItem && heldItemRoot) heldItemRoot.SetActive(true);
        restoreHeldItem = false;
    }

    void OnDisable() => Unequip();

    void OnDestroy()
    {
        foreach (var model in models.Values)
            if (model) Destroy(model);
    }
}
