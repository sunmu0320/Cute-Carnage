using UnityEngine;

// Cosmetic only. Shot timing and damage stay in ArrowTower and SimpleProjectile.
[DisallowMultipleComponent]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public sealed class SlingshotTowerVisual : MonoBehaviour
{
    [SerializeField] ArrowTower tower;
    [SerializeField] Transform frame;
    [SerializeField] Transform leftArm, rightArm;
    [SerializeField] Transform leftTip, rightTip;
    [SerializeField] Transform holder, leftSocket, rightSocket, stone;
    [SerializeField] Transform release;

    const int Segments = 6;
    const int Stride = 4;
    const int StripSize = (Segments + 1) * Stride;
    const float Recover = .44f;
    readonly Vector3[] vertices = new Vector3[StripSize * 2];
    Mesh bands;
    Vector3 resting, stoneScale;
    Quaternion frameRotation, leftRest, rightRest;
    float elapsed = Recover;
    bool atRest;

    void Awake()
    {
        resting = holder.localPosition;
        stoneScale = stone.localScale;
        frameRotation = frame.localRotation;
        leftRest = leftArm.localRotation;
        rightRest = rightArm.localRotation;
        bands = new Mesh { name = "T1 elastic bands" };
        bands.MarkDynamic();
        var indices = new int[2 * Segments * Stride * 6];
        int cursor = 0;
        for (int strip = 0; strip < 2; strip++)
        for (int i = 0; i < Segments; i++)
        for (int edge = 0; edge < Stride; edge++)
        {
            int first = strip * StripSize + i * Stride;
            int a = first + edge;
            int b = first + (edge + 1) % Stride;
            indices[cursor++] = a;
            indices[cursor++] = b;
            indices[cursor++] = a + Stride;
            indices[cursor++] = b;
            indices[cursor++] = b + Stride;
            indices[cursor++] = a + Stride;
        }
        var uv = new Vector2[vertices.Length];
        // Swatch centered in the dark rubber region of the 1024px atlas.
        for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(.4375f, .875f);
        bands.vertices = vertices;
        bands.uv = uv;
        bands.triangles = indices;
        GetComponent<MeshFilter>().sharedMesh = bands;
    }

    void OnEnable()
    {
        tower.Fired += OnFired;
        elapsed = Recover;
        Pose(0f, 0f, 0f, 1f);
        atRest = true;
    }

    void OnDisable()
    {
        if (tower) tower.Fired -= OnFired;
    }

    void OnDestroy()
    {
        if (bands) Destroy(bands);
    }

    void OnFired()
    {
        elapsed = 0f;
        atRest = false;
    }

    void LateUpdate()
    {
        if (elapsed < Recover)
        {
            float t = elapsed;
            elapsed = Mathf.Min(Recover, t + Time.deltaTime);
            float wobble = Mathf.Sin(t * 53f) * Mathf.Exp(-t * 14f);
            float travel = 1f - Mathf.SmoothStep(0f, 1f, (t - .07f) / .35f);
            float size = Mathf.SmoothStep(0f, 1f, (t - .22f) / .16f);
            Pose(travel + .065f * wobble, wobble, 0f, size);
            return;
        }

        float remaining = tower.SecondsUntilShot;
        if (remaining < .15f)
        {
            atRest = false;
            float travel = Mathf.SmoothStep(0f, 1f, 1f - remaining / .075f);
            float tension = Mathf.Sin(Mathf.PI * Mathf.Clamp01(remaining / .15f));
            Pose(travel, 0f, tension, 1f);
        }
        else if (!atRest)
        {
            Pose(0f, 0f, 0f, 1f);
            atRest = true;
        }
    }

    void Pose(float travel, float wobble, float tension, float size)
    {
        // The visual release marker is fixed to the frame. The loaded stone
        // disappears on the exact frame the gameplay projectile is spawned.
        // Express the stone's offset in the frame's space, including the holder's tilt and scale.
        Vector3 stoneOffset = holder.localRotation * Vector3.Scale(holder.localScale, stone.localPosition);
        holder.localPosition = Vector3.LerpUnclamped(resting, release.localPosition - stoneOffset, travel)
            - Vector3.forward * (.08f * tension);
        stone.localScale = stoneScale * size;
        if (stone.gameObject.activeSelf != (size > 0f)) stone.gameObject.SetActive(size > 0f);
        frame.localRotation = frameRotation * Quaternion.Euler(-4f * wobble, 0f, 0f);
        float bend = 2.2f * tension - 3f * wobble;
        leftArm.localRotation = leftRest * Quaternion.Euler(0f, 0f, -bend);
        rightArm.localRotation = rightRest * Quaternion.Euler(0f, 0f, bend);
        Strip(0, leftTip, leftSocket, wobble);
        Strip(StripSize, rightTip, rightSocket, wobble);
        bands.vertices = vertices;
        bands.RecalculateNormals();
        bands.RecalculateBounds();
    }

    void Strip(int start, Transform tip, Transform socket, float wobble)
    {
        Vector3 a = transform.InverseTransformPoint(tip.position);
        Vector3 b = transform.InverseTransformPoint(socket.position);
        Vector3 side = Vector3.Cross(Vector3.up, b - a).normalized * .035f;
        Vector3 up = Vector3.up * .056f;
        for (int i = 0; i <= Segments; i++)
        {
            float t = i / (float)Segments;
            Vector3 p = Vector3.Lerp(a, b, t) + Vector3.up * (.12f * wobble * Mathf.Sin(Mathf.PI * t));
            int k = start + i * Stride;
            vertices[k] = p - side - up;
            vertices[k + 1] = p + side - up;
            vertices[k + 2] = p + side + up;
            vertices[k + 3] = p - side + up;
        }
    }
}
