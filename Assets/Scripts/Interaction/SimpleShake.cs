using UnityEngine;
using System.Collections;

public class SimpleShake : MonoBehaviour
{
    Vector3 originalPos;
    Quaternion originalRot;

    void Awake()
    {
        originalPos = transform.localPosition;
        originalRot = transform.localRotation;
    }

    // Coroutines die when the node is deactivated (depleted mid-shake); put the visual back so a regrown
    // node starts upright.
    void OnDisable()
    {
        transform.localPosition = originalPos;
        transform.localRotation = originalRot;
    }

    public void Shake(float duration, float strength)
    {
        StopAllCoroutines();
        StartCoroutine(ShakeRoutine(duration, strength));
    }

    /// <summary>Chop reaction: tips away from awayDirection's source around the parent's origin (the tree's
    /// base), then swings back and forth a few times, fading out.</summary>
    public void Wobble(Vector3 awayDirection, float angle, float duration)
    {
        awayDirection.y = 0f;
        if (awayDirection.sqrMagnitude < 0.0001f)
            return;

        StopAllCoroutines();
        StartCoroutine(WobbleRoutine(awayDirection.normalized, angle, duration));
    }

    IEnumerator ShakeRoutine(float duration, float strength)
    {
        float time = 0f;

        while (time < duration)
        {
            time += Time.deltaTime;

            // Small random offset
            Vector3 offset = Random.insideUnitSphere * strength;

            // Optional: reduce vertical movement for top-down
            offset.y *= 0.3f;

            transform.localPosition = originalPos + offset;

            yield return null;
        }

        // Reset
        transform.localPosition = originalPos;
        transform.localRotation = originalRot;
    }

    IEnumerator WobbleRoutine(Vector3 away, float angle, float duration)
    {
        Transform parent = transform.parent;
        Vector3 axis = Vector3.Cross(Vector3.up, away);
        if (parent != null)
            axis = parent.InverseTransformDirection(axis);

        const float SwingsPerSecond = 3f;
        for (float time = 0f; time < duration; time += Time.deltaTime)
        {
            float fade = 1f - time / duration;
            float current = angle * Mathf.Sin(time * SwingsPerSecond * 2f * Mathf.PI) * fade * fade;
            Quaternion tilt = Quaternion.AngleAxis(current, axis);
            // Rotating the local position too pivots around the parent's origin (the base) instead of mid-trunk.
            transform.localPosition = tilt * originalPos;
            transform.localRotation = tilt * originalRot;
            yield return null;
        }

        transform.localPosition = originalPos;
        transform.localRotation = originalRot;
    }
}
