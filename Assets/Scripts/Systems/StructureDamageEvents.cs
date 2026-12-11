using System;
using UnityEngine;

/// <summary>Raised by fences, towers and the base core whenever they take damage (UI hit-direction indicator, camera kick).
/// hitDirection = attacker -> structure on the ground plane (normalized), or zero when the attacker is unknown (debug damage).</summary>
public static class StructureDamageEvents
{
    public static event Action<Component, Vector3> Damaged;

    public static void Report(Component structure, Vector3? attackerPosition = null)
    {
        Vector3 hitDirection = Vector3.zero;
        if (attackerPosition.HasValue)
            hitDirection = Vector3.ProjectOnPlane(structure.transform.position - attackerPosition.Value, Vector3.up).normalized;
        Damaged?.Invoke(structure, hitDirection);
    }
}
