using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A box marking the inside of a building for sound. SfxPlayer checks it once when each sound starts:
/// sounds made inside echo (GameMixer 'Indoor' group reverb), and sounds on the other side of the walls from
/// the listener are muffled (SfxSettings). No collider, so it never touches physics, raycasts or triggers.
/// </summary>
public class IndoorAudioZone : MonoBehaviour
{
    private static readonly List<IndoorAudioZone> zones = new List<IndoorAudioZone>();

    [SerializeField] private Vector3 center;
    [SerializeField] private Vector3 size = new Vector3(10f, 6f, 10f);

    private void OnEnable() => zones.Add(this);
    private void OnDisable() => zones.Remove(this);

    /// <summary>The zone containing the point, or null when outdoors.</summary>
    public static IndoorAudioZone At(Vector3 worldPoint)
    {
        foreach (IndoorAudioZone zone in zones)
        {
            Vector3 local = zone.transform.InverseTransformPoint(worldPoint) - zone.center;
            Vector3 half = zone.size * 0.5f;
            if (Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z)
            {
                return zone;
            }
        }

        return null;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(0.3f, 0.7f, 1f, 0.8f);
        Gizmos.DrawWireCube(center, size);
    }
}
