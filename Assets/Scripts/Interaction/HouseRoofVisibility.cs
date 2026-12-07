using UnityEngine;

public class HouseRoofVisibility : MonoBehaviour
{
    [Header("Roof Settings")]
    [Tooltip("The GameObject representing the roof of the house.")]
    [SerializeField] private GameObject roofObject;
    [Tooltip("Keep the roof's shadow when hidden (renderers switch to Shadows Only instead of deactivating the roof).")]
    [SerializeField] private bool keepShadows;

    private Renderer[] roofRenderers;

    [Header("State")]
    [SerializeField] private int playersInsideCount = 0;

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            playersInsideCount++;
            UpdateRoofVisibility();
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            playersInsideCount--;
            if (playersInsideCount < 0)
            {
                playersInsideCount = 0;
            }
            UpdateRoofVisibility();
        }
    }

    private void UpdateRoofVisibility()
    {
        if (roofObject == null) return;
        bool show = playersInsideCount == 0;
        if (!keepShadows)
        {
            roofObject.SetActive(show);
            return;
        }
        if (roofRenderers == null) roofRenderers = roofObject.GetComponentsInChildren<Renderer>(true);
        foreach (var r in roofRenderers)
        {
            // Renderers that cast no shadow (skylight glass) have nothing to leave behind: switch them off.
            if (r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off) r.enabled = show;
            else r.shadowCastingMode = show ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
        }
    }

    // Helper to validate and auto-find roof object in parent hierarchy in Editor
    private void OnValidate()
    {
        if (roofObject == null)
        {
            Transform parent = transform.parent;
            if (parent != null)
            {
                Transform roofTransform = parent.Find("Roof1");
                if (roofTransform != null)
                {
                    roofObject = roofTransform.gameObject;
                }
            }
        }
    }
}
