using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>A few crows that rest together on a random free CrowSpot (siblings of this object). A new Day = new spot.
/// They fly off when the player comes near or after a while on their own, then land somewhere else; none at Night.
/// Decoration only: not saved, no gameplay effect. Keep it on the Ignore Raycast layer like HomeFogZone.</summary>
[RequireComponent(typeof(SphereCollider))]
public class CrowFlock : MonoBehaviour
{
    [SerializeField, Tooltip("Longest wait before a startled crow leaves (seconds).")] private float maxDelay = 0.55f;
    [SerializeField, Tooltip("Seconds until a flock that left lands on another spot (min to max).")] private Vector2 awaySeconds = new Vector2(12f, 30f);
    [SerializeField, Tooltip("Seconds a flock rests before it moves on by itself (min to max).")] private Vector2 restSeconds = new Vector2(50f, 140f);
    [SerializeField, Range(0f, 1f), Tooltip("Chance to land near the player, so the landing is seen.")] private float landNearChance = 0.5f;

    private const float MinPlayerDistance = 16f; // never land closer than this; keep above every CrowSpot scare radius
    private const float NearDistance = 32f;      // "near the player" for landNearChance
    private const float OffScreen = 50f;         // from here on crows may simply appear

    private readonly List<CrowSpot> choices = new List<CrowSpot>();
    private Crow[] crows;
    private CrowSpot[] spots;
    private CrowSpot spot;
    private SphereCollider trigger;
    private Transform player;
    private Coroutine routine;

    private void Awake()
    {
        crows = GetComponentsInChildren<Crow>();
        spots = transform.parent.GetComponentsInChildren<CrowSpot>();
        trigger = GetComponent<SphereCollider>();
        GameObject found = GameObject.FindGameObjectWithTag("Player");
        player = found != null ? found.transform : null;
    }

    private void Start()
    {
        if (GameManager.Instance != null) GameManager.Instance.OnPhaseChanged += HandlePhaseChanged;
        if (GameManager.Instance == null || GameManager.Instance.IsDay) HandlePhaseChanged(GameManager.GamePhase.Day);
    }

    private void OnDestroy()
    {
        if (GameManager.Instance != null) GameManager.Instance.OnPhaseChanged -= HandlePhaseChanged;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        Leave(other.transform.position, maxDelay);
        Run(MoveOn());
    }

    private void HandlePhaseChanged(GameManager.GamePhase phase)
    {
        if (phase == GameManager.GamePhase.Night)
        {
            Run(null);
            Leave(RandomSide(), 3f);
        }
        else if (phase == GameManager.GamePhase.Day)
        {
            Settle(false);
        }
    }

    private void Run(IEnumerator next)
    {
        if (routine != null) StopCoroutine(routine);
        routine = next != null ? StartCoroutine(next) : null;
    }

    private IEnumerator MoveOn()
    {
        yield return new WaitForSeconds(Random.Range(awaySeconds.x, awaySeconds.y));
        routine = null; // Settle starts the next one
        Settle(Random.value < landNearChance);
    }

    private IEnumerator Rest()
    {
        yield return new WaitForSeconds(Random.Range(restSeconds.x, restSeconds.y));
        Leave(RandomSide(), 1.5f);
        routine = StartCoroutine(MoveOn());
    }

    /// <summary>Takes a new spot: far from the player the crows are just there, otherwise they fly in.</summary>
    private void Settle(bool nearPlayer)
    {
        CrowSpot next = Pick(nearPlayer);
        if (spot != null) spot.Taken = false;
        spot = next;
        if (spot == null)
        {
            trigger.enabled = false;
            foreach (Crow crow in crows) crow.Hide();
            Run(MoveOn());
            return;
        }

        spot.Taken = true;
        transform.position = spot.transform.position;
        trigger.radius = spot.ScareRadius;
        trigger.enabled = true;

        // Fly in from the side away from the player, so the start of the flight is off screen.
        Vector3 inward = player != null ? player.position - spot.transform.position : Vector3.forward;
        inward.y = 0f;
        bool appear = player == null || inward.sqrMagnitude > OffScreen * OffScreen;
        inward = Quaternion.Euler(0f, Random.Range(-35f, 35f), 0f) * inward.normalized;
        int first = Random.Range(0, spot.PerchCount);
        for (int i = 0; i < crows.Length; i++)
        {
            Vector3 perch = spot.Perch(first + i);
            if (appear) crows[i].SitAt(perch, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            else crows[i].Land(perch, Quaternion.Euler(0f, Random.Range(-12f, 12f), 0f) * inward, Random.Range(0f, 2.5f));
        }

        Run(Rest());
    }

    private CrowSpot Pick(bool nearPlayer)
    {
        choices.Clear();
        foreach (CrowSpot s in spots)
        {
            float distance = player != null ? Vector3.Distance(player.position, s.transform.position) : OffScreen;
            if (!s.Taken && s.PerchCount >= crows.Length && distance > MinPlayerDistance && (!nearPlayer || distance < NearDistance)) choices.Add(s);
        }

        if (choices.Count > 0) return choices[Random.Range(0, choices.Count)];
        return nearPlayer ? Pick(false) : null;
    }

    private Vector3 RandomSide()
    {
        Vector2 side = Random.insideUnitCircle.normalized * 5f;
        return transform.position + new Vector3(side.x, 0f, side.y);
    }

    private void Leave(Vector3 from, float longestDelay)
    {
        trigger.enabled = false; // the spot stays taken until the next one is picked, so they never come straight back
        foreach (Crow crow in crows)
        {
            Vector3 away = crow.transform.position - from;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
            crow.TakeOff(Quaternion.Euler(0f, Random.Range(-30f, 30f), 0f) * away.normalized, Random.Range(0f, longestDelay));
        }
    }
}
