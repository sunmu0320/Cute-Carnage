using UnityEngine;

// Scene references remain serialized on PlayerInteractor to preserve existing scene overrides.
internal sealed class GatherProgressPresenter : System.IDisposable
{
    readonly WorldGatherBar prefab;
    readonly RectTransform canvas;
    readonly RectTransform root;
    WorldGatherBar bar;
    Transform buildAnchor;
    ResourceNode preview;
    float visibleUntil;

    // After a cancel the gauge lingers this long even if the player leaves the prompt range.
    public void KeepAfterCancel(ResourceNode node, float duration)
    {
        if (!node || !node.isActiveAndEnabled || node.CurrentDurability <= 0) return;
        visibleUntil = Time.time + duration;
        Preview(node);
    }

    // nearby = the node currently showing the [E] prompt. A partially gathered one shows its gauge too.
    public void UpdatePreview(ResourceNode nearby)
    {
        if (nearby && nearby.GatherProgress > 0f)
        {
            Preview(nearby);
            return;
        }
        if (preview && preview.isActiveAndEnabled && preview.CurrentDurability > 0 &&
            Time.time < visibleUntil) return;
        if (!ReferenceEquals(preview, null))
        {
            preview = null;
            if (bar) bar.HideInstant();
        }
    }

    void Preview(ResourceNode node)
    {
        if (preview == node)
        {
            SetProgress(node.GatherProgress);
            return;
        }
        preview = node;
        Show(node.GatherBarAnchor != null ? node.GatherBarAnchor : node.transform, node.GatherProgress);
    }

    public GatherProgressPresenter(WorldGatherBar prefab, RectTransform canvas, RectTransform root)
    {
        this.prefab = prefab;
        this.canvas = canvas;
        this.root = root;
    }

    public void ShowBuild(Vector3 position)
    {
        if (buildAnchor == null)
            buildAnchor = new GameObject("BuildBarAnchor").transform;
        buildAnchor.position = position;
        Show(buildAnchor, 0f);
    }

    public void Show(Transform anchor, float progress)
    {
        if (prefab == null || anchor == null)
            return;
        if (canvas == null || root == null)
        {
            Debug.LogWarning("Missing progress overlay canvas or UI root.");
            return;
        }
        if (bar == null)
            bar = Object.Instantiate(prefab, root);
        bar.Initialize(canvas, anchor);
        bar.SetProgress(progress);
        bar.Show();
    }

    public void SetProgress(float progress)
    {
        if (bar != null)
            bar.SetProgress(progress);
    }

    public void Hide()
    {
        preview = null;
        visibleUntil = 0f;
        if (bar != null)
            bar.HideInstant();
    }

    public void Dispose()
    {
        if (bar != null)
            Object.Destroy(bar.gameObject);
        if (buildAnchor != null)
            Object.Destroy(buildAnchor.gameObject);
    }
}
