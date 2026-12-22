using UnityEngine;

// Visual feedback only. ArrowTower owns targeting, projectile spawning and cooldown.
[DisallowMultipleComponent]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public sealed class WoodenBowVisual : MonoBehaviour
{
    [SerializeField] ArrowTower tower;
    [SerializeField] Transform leftArm, rightArm;
    [SerializeField] Transform leftTip, rightTip, center;
    [Header("T3 and T4 draw pose")]
    [SerializeField] SkinnedMeshRenderer limbs;
    [SerializeField] Transform drawnTip, railEnd, loadedArrow;
    [SerializeField] float arrowHalfLength;

    const int Sides = 6;
    const int Steps = 4;
    const int Half = (Steps + 1) * Sides;
    const float DrawTime = .24f;
    const float ReturnTime = .32f;
    const float Radius = .049f;

    readonly Vector3[] vertices = new Vector3[Half * 2];
    readonly Vector3[] normals = new Vector3[Half * 2];
    readonly Vector2[] circle = new Vector2[Sides];
    Quaternion leftRest, rightRest;
    Mesh cord;
    float elapsed;
    bool atRest;

    void Awake()
    {
        if (!limbs)
        {
            leftRest = leftArm.localRotation;
            rightRest = rightArm.localRotation;
        }
        cord = new Mesh { name = "Tower bowstring" };
        cord.MarkDynamic();

        for (int i = 0; i < Sides; i++)
        {
            float angle = i * Mathf.PI * 2f / Sides;
            circle[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }

        var indices = new int[2 * Steps * Sides * 6];
        int cursor = 0;
        for (int strip = 0; strip < 2; strip++)
        for (int i = 0; i < Steps; i++)
        for (int j = 0; j < Sides; j++)
        {
            int start = strip * Half + i * Sides;
            int a = start + j;
            int b = start + (j + 1) % Sides;
            indices[cursor++] = a;
            indices[cursor++] = b;
            indices[cursor++] = a + Sides;
            indices[cursor++] = b;
            indices[cursor++] = b + Sides;
            indices[cursor++] = a + Sides;
        }

        // Sample the same dark swatch as T1 on the shared atlas.
        var uv = new Vector2[vertices.Length];
        for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(.4375f, .875f);
        Pose(0f, 0f);
        atRest = true;
        cord.uv = uv;
        cord.triangles = indices;
        GetComponent<MeshFilter>().sharedMesh = cord;
    }

    void OnEnable()
    {
        tower.Fired += OnFired;
        elapsed = ReturnTime;
        if (!atRest) Pose(0f, 0f);
        atRest = true;
    }

    void OnDisable()
    {
        if (tower) tower.Fired -= OnFired;
    }

    void OnDestroy()
    {
        if (cord) Destroy(cord);
    }

    void OnFired()
    {
        elapsed = 0f;
        atRest = false;
    }

    void LateUpdate()
    {
        if (elapsed < ReturnTime)
        {
            float t = elapsed;
            elapsed += Time.deltaTime;
            float snap = 1f - Mathf.SmoothStep(0f, 1f, t / .055f);
            float vibration = Mathf.Sin(t * 66f) * Mathf.Exp(-t * 15f);
            Pose(limbs ? 0f : snap, vibration);
            return;
        }

        float remaining = tower.SecondsUntilShot;
        if (limbs && remaining < .52f)
        {
            atRest = false;
            // Finish the draw, hold briefly, then move the arrow forward before Fired.
            float draw = remaining < .075f
                ? Mathf.SmoothStep(0f, 1f, remaining / .075f)
                : Mathf.SmoothStep(0f, 1f, (.52f - remaining) / .335f);
            Pose(draw, 0f, Mathf.SmoothStep(0f, 1f, (.52f - remaining) / .065f));
        }
        else if (!limbs && remaining < DrawTime)
        {
            atRest = false;
            Pose(Mathf.SmoothStep(0f, 1f, 1f - remaining / DrawTime), 0f);
        }
        else if (!atRest)
        {
            Pose(0f, 0f);
            atRest = true;
        }
    }

    void Pose(float draw, float vibration, float arrowVisibility = 0f)
    {
        Vector3 mid = transform.InverseTransformPoint(center.position);
        Vector3 left, right;
        if (limbs)
        {
            // The rest and drawn markers are in the bowstring object's local space.
            limbs.SetBlendShapeWeight(0, 100f * draw);
            right = Vector3.Lerp(rightTip.localPosition, drawnTip.localPosition, draw);
            left = new Vector3(-right.x, right.y, right.z);
            mid = Vector3.Lerp(mid, railEnd.localPosition, draw);
            mid.z += .19f * vibration;
            loadedArrow.localPosition = mid + Vector3.forward * (arrowHalfLength * arrowVisibility);
            loadedArrow.localScale = Vector3.one * arrowVisibility;
            if (loadedArrow.gameObject.activeSelf != (arrowVisibility > 0f))
                loadedArrow.gameObject.SetActive(arrowVisibility > 0f);
        }
        else
        {
            float flex = 1.65f * draw - 1.3f * vibration;
            leftArm.localRotation = leftRest * Quaternion.Euler(0f, -flex, 0f);
            rightArm.localRotation = rightRest * Quaternion.Euler(0f, flex, 0f);
            mid.z += .25f * vibration - 1.02f * draw;
            left = transform.InverseTransformPoint(leftTip.position);
            right = transform.InverseTransformPoint(rightTip.position);
        }
        WriteHalf(0, left, mid, vibration);
        WriteHalf(Half, right, mid, vibration);
        cord.vertices = vertices;
        cord.normals = normals;
        cord.RecalculateBounds();
    }

    void WriteHalf(int first, Vector3 from, Vector3 to, float vibration)
    {
        Vector3 direction = (to - from).normalized;
        Vector3 side = Vector3.Cross(Vector3.up, direction).normalized;
        Vector3 up = Vector3.Cross(direction, side);
        for (int i = 0; i <= Steps; i++)
        {
            float u = i / (float)Steps;
            Vector3 p = Vector3.Lerp(from, to, u);
            p.y += .052f * vibration * Mathf.Sin(u * Mathf.PI);
            for (int j = 0; j < Sides; j++)
            {
                int k = first + i * Sides + j;
                normals[k] = side * circle[j].x + up * circle[j].y;
                vertices[k] = p + Radius * normals[k];
            }
        }
    }
}
