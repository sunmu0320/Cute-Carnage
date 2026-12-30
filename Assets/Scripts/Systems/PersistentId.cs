using System;
using UnityEngine;

[DisallowMultipleComponent]
public class PersistentId : MonoBehaviour
{
    [SerializeField]
    private string persistentId;

    public string Id => persistentId;

    /// <summary>For objects created during play (tower pads): a fresh id, or the saved one on restore.</summary>
    public void AssignRuntimeId(string id) => persistentId = id;

    private void Reset()
    {
        TryAssignIdInEditor();
    }

    private void OnValidate()
    {
        TryAssignIdInEditor();
    }

    private void Awake()
    {
        if (string.IsNullOrWhiteSpace(persistentId))
        {
            Debug.LogWarning($"[PersistentId] '{name}' has an empty ID. Assign one in the editor.", this);
        }
    }

    private void TryAssignIdInEditor()
    {
#if UNITY_EDITOR
        if (Application.isPlaying)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(persistentId))
        {
            return;
        }

        persistentId = Guid.NewGuid().ToString("N");
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }
}
