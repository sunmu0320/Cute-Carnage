using System.Collections;
using UnityEngine;

/// <summary>One decorative crow: sits and now and then pecks, looks round or turns; TakeOff flaps away and
/// disappears, Land flies in and sits down. CrowFlock decides when and where. Moves only while an action plays (rule 6: pure decoration).</summary>
public class Crow : MonoBehaviour
{
    [Header("Sitting")]
    [SerializeField] private GameObject sitRoot;
    [SerializeField] private Transform body;
    [SerializeField] private Transform head;
    [SerializeField] private Renderer bodyRenderer;

    [Header("Flying")]
    [SerializeField] private GameObject flyRoot;
    [SerializeField] private Transform armLeft;
    [SerializeField] private Transform armRight;
    [SerializeField] private Transform handLeft;
    [SerializeField] private Transform handRight;

    [Header("Tuning")]
    [SerializeField, Tooltip("Seconds between idle moves (min to max).")] private Vector2 idleGap = new Vector2(0.8f, 3.5f);
    [SerializeField] private float flySpeed = 9f;
    [SerializeField] private float climbSpeed = 3.2f;
    [SerializeField] private float flySeconds = 4.5f;
    [SerializeField, Tooltip("Wing beats per second.")] private float flapRate = 4.2f;

    [Header("Sound")]
    [SerializeField] private AudioClip[] takeOffSounds;
    [SerializeField, Range(0f, 1f)] private float takeOffVolume = 0.5f;

    private const float TakeOffRange = 0.6f; // of the Ambience range: heard 3-18 m
    private const float LandDistance = 42f, LandHeight = 14f; // start far enough to be off screen at every zoom
    private const float StandBody = -17f, StandHead = 17f; // nose-up body, level head (degrees)
    private const float PeckBody = 24f, PeckHead = 38f;

    private Vector3 homePosition;
    private float headYaw;

    private bool Flying => flyRoot.activeSelf;

    public void SitAt(Vector3 position, Quaternion rotation)
    {
        StopAllCoroutines();
        homePosition = position;
        transform.SetPositionAndRotation(position, rotation);
        headYaw = 0f;
        Pose(0f);
        flyRoot.SetActive(false);
        sitRoot.SetActive(true);
        StartCoroutine(Idle());
    }

    public void Hide()
    {
        StopAllCoroutines();
        flyRoot.SetActive(false);
        sitRoot.SetActive(false);
    }

    /// <summary>Does nothing visible for a crow that is not there (gone, or not flown in yet).</summary>
    public void TakeOff(Vector3 direction, float delay)
    {
        StopAllCoroutines();
        if (sitRoot.activeSelf || Flying)
        {
            StartCoroutine(FlyAway(direction, Flying ? 0f : delay));
        }
    }

    /// <summary>Flies in towards position along direction, starting LandDistance away, and sits down.</summary>
    public void Land(Vector3 position, Vector3 direction, float delay)
    {
        Hide();
        StartCoroutine(FlyIn(position, direction, delay));
    }

    // 0 = standing, 1 = beak at the ground
    private void Pose(float peck)
    {
        body.localRotation = Quaternion.Euler(Mathf.Lerp(StandBody, PeckBody, peck), 0f, 0f);
        head.localRotation = Quaternion.Euler(0f, headYaw * (1f - peck), 0f) * Quaternion.Euler(Mathf.Lerp(StandHead, PeckHead, peck), 0f, 0f);
    }

    private IEnumerator Idle()
    {
        while (true)
        {
            yield return new WaitForSeconds(Random.Range(idleGap.x, idleGap.y));
            if (!bodyRenderer.isVisible)
            {
                continue;
            }

            float pick = Random.value;
            if (pick < 0.5f)
            {
                for (int i = Random.Range(1, 4); i > 0; i--)
                {
                    for (float t = 0f; t < 1f; t += Time.deltaTime / 0.42f)
                    {
                        Pose(Mathf.Sin(t * Mathf.PI));
                        yield return null;
                    }

                    Pose(0f);
                }
            }
            else if (pick < 0.85f)
            {
                float from = headYaw, to = Random.Range(-55f, 55f);
                for (float t = 0f; t < 1f; t += Time.deltaTime / 0.14f) // birds snap their heads
                {
                    headYaw = Mathf.Lerp(from, to, t);
                    Pose(0f);
                    yield return null;
                }
            }
            else
            {
                Quaternion from = transform.rotation, to = from * Quaternion.Euler(0f, Random.Range(-60f, 60f), 0f);
                for (float t = 0f; t < 1f; t += Time.deltaTime / 0.22f) // small turning hop on the spot
                {
                    transform.SetPositionAndRotation(homePosition + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.1f), Quaternion.Slerp(from, to, t));
                    yield return null;
                }

                transform.SetPositionAndRotation(homePosition, to);
            }
        }
    }

    private void Flap(float beat)
    {
        float arm = 12f + 42f * Mathf.Sin(beat), hand = 24f * Mathf.Sin(beat - 1f);
        armRight.localRotation = Quaternion.Euler(0f, 0f, arm);
        armLeft.localRotation = Quaternion.Euler(0f, 0f, -arm);
        handRight.localRotation = Quaternion.Euler(0f, 0f, hand);
        handLeft.localRotation = Quaternion.Euler(0f, 0f, -hand);
    }

    private IEnumerator FlyAway(Vector3 direction, float delay)
    {
        yield return new WaitForSeconds(delay);
        sitRoot.SetActive(false);
        flyRoot.SetActive(true);
        SfxPlayer.Play(SfxCategory.Ambience, takeOffSounds, transform.position, takeOffVolume, 0.03f, 0.08f, TakeOffRange);
        Quaternion heading = Quaternion.LookRotation(direction);
        float beat = 0f;
        for (float t = 0f; t < flySeconds; t += Time.deltaTime)
        {
            float start = Mathf.Clamp01(t / 0.8f);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, heading, 540f * Time.deltaTime);
            Vector3 forward = transform.forward;
            forward.y = 0f;
            transform.position += (forward.normalized * Mathf.Lerp(2f, flySpeed, start) + Vector3.up * climbSpeed) * Time.deltaTime;
            beat += Time.deltaTime * flapRate * Mathf.Lerp(1.6f, 1f, start) * Mathf.PI * 2f; // quicker beats to get off the ground
            Flap(beat);
            yield return null;
        }

        flyRoot.SetActive(false);
    }

    private IEnumerator FlyIn(Vector3 target, Vector3 direction, float delay)
    {
        yield return new WaitForSeconds(delay);
        Quaternion heading = Quaternion.LookRotation(direction);
        float seconds = LandDistance * 1.3f / flySpeed, beat = Random.Range(0f, 6f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
        {
            LandPose(target, heading, t, out Vector3 position, out Quaternion rotation);
            transform.SetPositionAndRotation(position, rotation);
            flyRoot.SetActive(true);
            beat += Time.deltaTime * flapRate * Mathf.Lerp(0.8f, 1.7f, Mathf.InverseLerp(0.7f, 0.9f, t)) * Mathf.PI * 2f; // brakes with quick beats
            Flap(beat);
            yield return null;
        }

        SitAt(target, heading);
    }

    /// <summary>Landing path, t 0..1: slows down, stays high over roofs and drops at the end, body tipped back to brake.</summary>
    public static void LandPose(Vector3 target, Quaternion heading, float t, out Vector3 position, out Quaternion rotation)
    {
        float s = 1f - Mathf.Pow(1f - t, 1.5f);
        position = target + heading * new Vector3(0f, LandHeight * (1f - s * s * s), -LandDistance * (1f - s));
        rotation = heading * Quaternion.Euler(Mathf.Lerp(8f, -32f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 0.95f, t))), 0f, 0f);
    }
}
