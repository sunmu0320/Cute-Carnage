using UnityEngine;

/// <summary>A slot the player put down (tower pad or fence): it can be carried, removed and refunded.
/// TowerPadRegistry creates and removes these.</summary>
public interface IPlacedSlot : IInteractable
{
    Transform transform { get; }
    string PersistentSlotId { get; }

    /// <summary>What stands here now; it may be a separate scene object.</summary>
    GameObject Model { get; }

    /// <summary>Something was built here, so removing it pays resources back.</summary>
    bool HasStructure { get; }

    /// <summary>75% of the install cost plus every upgrade paid so far (repairs not counted), rounded per resource.</summary>
    void GetRefund(out int wood, out int scrap);

    /// <summary>Moves the slot and what stands on it.</summary>
    void SetPose(Vector3 position, Quaternion rotation);

    /// <summary>While carried, nothing collides with the slot or what stands on it.</summary>
    void SetCarried(bool carried);
}
