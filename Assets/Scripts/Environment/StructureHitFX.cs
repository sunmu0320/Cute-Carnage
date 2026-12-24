using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Zombie hits on fences and towers. Hit: wood chips and a little dust at the contact point, and the visual rocks
/// away from the attacker. Break: chips and dust burst out of the whole structure plus one camera kick.
/// Particles are TreeChopFX's shared chips/dust; this only aims them and runs the rocking. Update is on only while
/// something rocks (decorative, rule 6 exception).
/// </summary>
public class StructureHitFX : MonoBehaviour
{
    // Hit
    private const float MinInterval = 0.35f;        // per structure; keeps a full siege under the 300-chip cap
    private static readonly Vector2Int HitChips = new Vector2Int(5, 8);
    private const int HitDust = 3;
    private static readonly Vector2 HitDustSize = new Vector2(0.5f, 0.9f);
    private const float HitHeight = 1.3f;           // m above the attacker's feet, capped at the top edge so planks don't hide the chips
    private const float PushThrough = 0.3f;         // chips come out on the far side, where the player can see them

    // Rock
    private const float RockAngle = 3.5f;
    private const float RockSeconds = 0.3f;
    private const float RockSwings = 2f;

    // Break
    private const int BreakSpots = 9;
    private const int BreakChipsPerSpot = 5;
    private static readonly Vector2 BreakDustSize = new Vector2(0.8f, 1.4f);
    private const float BreakShake = 1f;            // fraction of CameraFollow.kickDistance (a fence hit is 0.3)

    private class Rock
    {
        public Transform visual;
        public Vector3 restPosition, axis;
        public Quaternion restRotation;
        public float time;
    }

    private static StructureHitFX instance;
    private static readonly Dictionary<Transform, float> nextPlay = new Dictionary<Transform, float>();
    private readonly List<Rock> rocks = new List<Rock>();

    /// <summary>Call before a break disables the collider. body = the collider the zombies hit; attacker null = debug damage.</summary>
    public static void Play(Transform visual, Collider body, Vector3? attacker, bool broke)
    {
        if (visual == null || body == null)
            return;

        EnsureInstance();
        if (broke)
        {
            instance.Stop(visual);
            nextPlay.Remove(visual);
            PlayBreak(body);
            return;
        }

        if (nextPlay.TryGetValue(visual, out float next) && Time.time < next)
            return;
        nextPlay[visual] = Time.time + MinInterval;

        Vector3 from = attacker ?? body.bounds.center + Vector3.forward;
        Vector3 contact = ContactPoint(body, from);
        // Toward the contact, not the center: a hit near a fence's end must tip it back, not seesaw it lengthwise.
        Vector3 push = Vector3.ProjectOnPlane(contact - from, Vector3.up);
        if (push.sqrMagnitude < 0.0001f) // attacker inside the collider
            push = Vector3.ProjectOnPlane(body.bounds.center - from, Vector3.up);
        push.Normalize();
        TreeChopFX.PlayChips(contact + push * PushThrough, push, Random.Range(HitChips.x, HitChips.y + 1));
        TreeChopFX.PlayDust(contact, 0.2f, HitDust, HitDustSize);
        instance.StartRock(visual, push);
    }

    private static Vector3 ContactPoint(Collider body, Vector3 from)
    {
        Vector3 at = body.ClosestPoint(from + Vector3.up * HitHeight);
        at.y = Mathf.Min(from.y + HitHeight, body.bounds.max.y);
        return at;
    }

    private static void PlayBreak(Collider body)
    {
        Bounds box = body.bounds;
        for (int i = 0; i < BreakSpots; i++)
        {
            // Snapping a random point in the box to the collider keeps the burst on a diagonal fence.
            Vector3 at = body.ClosestPoint(new Vector3(
                Random.Range(box.min.x, box.max.x), Random.Range(box.center.y, box.max.y), Random.Range(box.min.z, box.max.z)));
            Vector2 side = Random.insideUnitCircle;
            TreeChopFX.PlayChips(at, new Vector3(side.x, 0f, side.y), BreakChipsPerSpot);
            TreeChopFX.PlayDust(at, 0.6f, 2, BreakDustSize);
        }
        CameraFollow.Shake(box.center, BreakShake);
    }

    private static void EnsureInstance()
    {
        if (instance != null)
            return;
        nextPlay.Clear(); // new scene: old structures are gone
        instance = new GameObject(nameof(StructureHitFX)).AddComponent<StructureHitFX>();
        instance.enabled = false;
    }

    private void StartRock(Transform visual, Vector3 push)
    {
        Rock rock = rocks.Find(r => r.visual == visual);
        if (rock == null)
        {
            rock = new Rock { visual = visual, restPosition = visual.localPosition, restRotation = visual.localRotation };
            rocks.Add(rock);
        }

        Vector3 axis = Vector3.Cross(Vector3.up, push);
        rock.axis = visual.parent != null ? visual.parent.InverseTransformDirection(axis) : axis;
        rock.time = 0f;
        enabled = true;
    }

    private void Stop(Transform visual)
    {
        int i = rocks.FindIndex(r => r.visual == visual);
        if (i < 0)
            return;
        visual.localPosition = rocks[i].restPosition;
        visual.localRotation = rocks[i].restRotation;
        rocks.RemoveAt(i);
    }

    private void Update()
    {
        for (int i = rocks.Count - 1; i >= 0; i--)
        {
            Rock r = rocks[i];
            if (r.visual == null) // upgraded or cleared while rocking
            {
                rocks.RemoveAt(i);
                continue;
            }

            r.time += Time.deltaTime;
            float k = r.time / RockSeconds;
            if (k >= 1f)
            {
                Stop(r.visual);
                continue;
            }

            // Pivots on the parent's origin (the base), away from the attacker first, fading out.
            float fade = (1f - k) * (1f - k);
            Quaternion tilt = Quaternion.AngleAxis(RockAngle * fade * Mathf.Sin(k * RockSwings * 2f * Mathf.PI), r.axis);
            r.visual.localPosition = tilt * r.restPosition;
            r.visual.localRotation = tilt * r.restRotation;
        }

        if (rocks.Count == 0)
            enabled = false;
    }
}
