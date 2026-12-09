using UnityEngine;

/// <summary>Placeholder tier number above a tower (until real tier art exists): turns to face the main camera once
/// on spawn - the game camera keeps a fixed angle, so no per-frame billboard is needed.</summary>
public class TierLabel : MonoBehaviour
{
    void Start()
    {
        Camera cam = Camera.main;
        if (cam != null)
            transform.rotation = cam.transform.rotation;
    }
}
