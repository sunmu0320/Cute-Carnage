using System;
using System.Collections;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Everything build mode draws: the build area ring, the "can't build here" paint, the see-through preview of
/// the thing being placed, and a red tint on whatever is in the way.</summary>
public sealed class BuildOverlay
{
    private const int RingPoints = 96;
    private const float PaintCell = 0.4f;
    private const double PaintMsPerFrame = 4;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"), ColorId = Shader.PropertyToID("_Color");
    private static readonly Color BlockerTint = new Color(1f, 0.25f, 0.2f);

    private readonly TowerPadRegistry registry;
    private readonly LineRenderer ring;
    private readonly Material ghostMaterial;
    private readonly Transform ghost, footprint;
    private readonly GameObject paint;
    private readonly Texture2D paintTexture;
    private readonly Color32[] paintPixels;
    private readonly MaterialPropertyBlock tint = new MaterialPropertyBlock();
    private IEnumerator painting;       // unfinished paint job
    private bool painted;
    private Transform ghostModel;
    private GameObject blocker;
    private Renderer[] blockerRenderers = new Renderer[0];

    public BuildOverlay(TowerPadRegistry registry, Material material, float ringWidth)
    {
        this.registry = registry;

        ring = new GameObject("BuildAreaRing").AddComponent<LineRenderer>();
        ring.sharedMaterial = material;
        ring.loop = true;
        ring.widthMultiplier = ringWidth;
        ring.alignment = LineAlignment.TransformZ; // lies flat on the ground
        ring.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ring.positionCount = RingPoints;
        for (int i = 0; i < RingPoints; i++)
        {
            Vector3 p = registry.Center + Quaternion.Euler(0f, i * 360f / RingPoints, 0f) * Vector3.forward * registry.BuildRadius;
            ring.SetPosition(i, registry.GroundPoint(p) + Vector3.up * 0.14f);
        }

        ghostMaterial = new Material(material);
        ghost = new GameObject("BuildPreview").transform;
        footprint = Primitive(PrimitiveType.Cube, "Footprint", ghost, ghostMaterial).transform;

        int size = Mathf.CeilToInt(2f * registry.BuildRadius / PaintCell);
        paintPixels = new Color32[size * size];
        paintTexture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        Renderer quad = Primitive(PrimitiveType.Quad, "BuildBlockedPaint", null, new Material(material) { mainTexture = paintTexture });
        quad.transform.SetPositionAndRotation(registry.GroundPoint(registry.Center) + Vector3.up * 0.08f, Quaternion.Euler(90f, 0f, 0f));
        quad.transform.localScale = new Vector3(size * PaintCell, size * PaintCell, 1f);
        paint = quad.gameObject;
        Show(false, false);
    }

    public void Show(bool area, bool preview)
    {
        ring.enabled = area;
        paint.SetActive(area && painted);
        ghost.gameObject.SetActive(preview);
        if (area) return;
        SetBlocker(null);
        painting = null;
        painted = false; // things may have moved by the next time
    }

    public void Destroy()
    {
        SetBlocker(null);
        if (ring != null) Object.Destroy(ring.gameObject);
        if (ghost != null) Object.Destroy(ghost.gameObject);
        if (paint != null) Object.Destroy(paint);
        Object.Destroy(paintTexture);
        Object.Destroy(ghostMaterial);
    }

    public void SetRingColor(Color color) => ring.startColor = ring.endColor = color;

    public void SetGhostPose(Vector3 position, Quaternion rotation, Color color)
    {
        ghost.SetPositionAndRotation(position, rotation);
        ghostMaterial.color = color;
    }

    /// <summary>Copies the meshes of a model into the preview. <paramref name="toRoot"/> takes world points to the space of
    /// the slot that is placed; the footprint is the ground it needs (its size and middle in that space).</summary>
    public void SetGhostModel(GameObject model, Matrix4x4 toRoot, Vector3 footprintMiddle, Vector3 footprintSize)
    {
        footprint.localPosition = footprintMiddle;
        footprint.localScale = footprintSize;
        if (ghostModel != null) Object.Destroy(ghostModel.gameObject);
        ghostModel = new GameObject("Model").transform;
        ghostModel.SetParent(ghost, false);
        if (model == null) return;

        LODGroup lods = model.GetComponentInChildren<LODGroup>(true);
        Renderer[] renderers = lods != null ? lods.GetLODs()[0].renderers : model.GetComponentsInChildren<Renderer>();
        foreach (Renderer source in renderers)
        {
            Mesh mesh = source is SkinnedMeshRenderer skin ? skin.sharedMesh
                : source is MeshRenderer && source.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
            if (mesh == null) continue;
            var part = new GameObject(source.name, typeof(MeshFilter), typeof(MeshRenderer));
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            var materials = new Material[mesh.subMeshCount];
            for (int i = 0; i < materials.Length; i++) materials[i] = ghostMaterial;
            Renderer copy = part.GetComponent<Renderer>();
            copy.sharedMaterials = materials;
            copy.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Matrix4x4 local = toRoot * source.transform.localToWorldMatrix;
            part.transform.SetParent(ghostModel, false);
            part.transform.localPosition = local.GetColumn(3);
            part.transform.localRotation = local.rotation;
            part.transform.localScale = local.lossyScale;
        }
    }

    /// <summary>Paints every spot with a reason (null = free). Spots blocked by something the player can move get their own
    /// colour. Checking them all takes too long for one frame, so <see cref="ContinuePaint"/> does it in slices.</summary>
    public void Paint(Func<Vector3, string> reasonAt, Color blocked, Color movable) =>
        painting = PaintRows(reasonAt, blocked, movable);

    public void ContinuePaint()
    {
        double start = Time.realtimeSinceStartupAsDouble;
        while (painting != null && (Time.realtimeSinceStartupAsDouble - start) * 1000 < PaintMsPerFrame)
            if (!painting.MoveNext()) painting = null;
    }

    private IEnumerator PaintRows(Func<Vector3, string> reasonAt, Color blocked, Color movable)
    {
        int size = paintTexture.width;
        Color32 clear = new Color(blocked.r, blocked.g, blocked.b, 0f), fixedColor = blocked, movableColor = movable;
        Vector3 corner = registry.Center - new Vector3(size, 0f, size) * (PaintCell * 0.5f);
        for (int z = 0; z < size; z++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector3 p = corner + new Vector3(x + 0.5f, 0f, z + 0.5f) * PaintCell;
                string reason = registry.InRange(p) ? reasonAt(p) : null;
                paintPixels[z * size + x] = reason == null ? clear : TowerPadRegistry.IsMovable(reason) ? movableColor : fixedColor;
            }
            yield return null;
        }
        paintTexture.SetPixels32(paintPixels);
        paintTexture.Apply(false);
        painted = true;
    }

    /// <summary>Tints the object that is in the way; null clears it.</summary>
    public void SetBlocker(GameObject target)
    {
        if (target == blocker) return;
        foreach (Renderer r in blockerRenderers)
            if (r != null) r.SetPropertyBlock(null);
        blocker = target;
        blockerRenderers = target != null ? target.GetComponentsInChildren<Renderer>() : new Renderer[0];
        if (target != null && blockerRenderers.Length == 0 && target.transform.parent != null)
            blockerRenderers = target.transform.parent.GetComponents<Renderer>();
        tint.SetColor(BaseColorId, BlockerTint);
        tint.SetColor(ColorId, BlockerTint);
        foreach (Renderer r in blockerRenderers) r.SetPropertyBlock(tint);
    }

    private static Renderer Primitive(PrimitiveType type, string name, Transform parent, Material material)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.name = name;
        go.transform.SetParent(parent, false);
        Renderer renderer = go.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return renderer;
    }
}
