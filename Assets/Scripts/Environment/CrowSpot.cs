using UnityEngine;

/// <summary>A place where one CrowFlock can sit. Move the object to move the spot; perches are offsets from it.</summary>
public class CrowSpot : MonoBehaviour
{
    [SerializeField, Tooltip("Where single crows stand, relative to this object.")] private Vector3[] perches;
    [SerializeField, Tooltip("The flock flies off when the player comes this close (m).")] private float scareRadius = 12f;

    public int PerchCount => perches.Length;
    public float ScareRadius => scareRadius;
    public bool Taken { get; set; }

    public Vector3 Perch(int index) => transform.position + perches[index % perches.Length];

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, scareRadius);
        if (perches == null) return;
        foreach (Vector3 perch in perches) Gizmos.DrawSphere(transform.position + perch, 0.15f);
    }
}
