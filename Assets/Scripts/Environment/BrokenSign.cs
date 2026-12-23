using UnityEngine;

/// <summary>
/// Decorative broken sign: one loose part swings on its last screw. The sign is unlit (no power).
/// Reads no game state (CLAUDE.md rule 6 exception), so it runs the same in Day and Night.
/// </summary>
public class BrokenSign : MonoBehaviour
{
    [Tooltip("Pivot on the screw; swings around its local Z.")]
    [SerializeField] Transform loosePart;
    [SerializeField] float swayDegrees = 3f;
    [SerializeField] float swaySpeed = 1.6f;

    Quaternion looseRest;

    void Awake()
    {
        if (loosePart != null) looseRest = loosePart.localRotation;
    }

    void Update()
    {
        if (loosePart == null) return;
        float angle = Mathf.Sin(Time.time * swaySpeed) * swayDegrees;
        loosePart.localRotation = looseRest * Quaternion.AngleAxis(angle, Vector3.forward);
    }
}
