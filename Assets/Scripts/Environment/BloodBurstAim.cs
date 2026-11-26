using UnityEngine;

/// <summary>Turns the camera-facing blood splash so it sprays back toward where the projectile came from.
/// The parent hit effect is spawned facing the projectile's travel direction.</summary>
[RequireComponent(typeof(ParticleSystem))]
public class BloodBurstAim : MonoBehaviour
{
    [Tooltip("Screen angle (degrees, counter-clockwise from right) the splash points in its texture.")]
    [SerializeField] private float textureAngle = 38f;
    [Tooltip("Random spread (degrees) either side of the aimed direction.")]
    [SerializeField] private float jitter = 15f;

    /// <summary>Called by BloodHitFX right before each emit (rotation is stored per particle at birth).</summary>
    public void Aim()
    {
        Camera cam = Camera.main;
        if (cam == null)
            return;

        Vector3 back = -transform.parent.forward;
        float target = Mathf.Atan2(Vector3.Dot(back, cam.transform.up), Vector3.Dot(back, cam.transform.right)) * Mathf.Rad2Deg;
        float rotation = (textureAngle - target) * Mathf.Deg2Rad; // particle rotation is clockwise
        float spread = jitter * Mathf.Deg2Rad;

        ParticleSystem.MainModule main = GetComponent<ParticleSystem>().main;
        main.startRotation = new ParticleSystem.MinMaxCurve(rotation - spread, rotation + spread);
    }
}
