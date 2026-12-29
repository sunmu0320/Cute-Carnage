using System.Collections;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Outdoor background sound: one looping wind for Day and one for Night (2D, crossfaded on
/// GameManager.OnPhaseChanged), plus single bird calls around the player by Day only (3D, through SfxPlayer's
/// Ambience category, so they never push out combat sounds). GameOver keeps the current wind.
/// Inside an IndoorAudioZone the wind is quieter and low-passed; checked twice a second, not per frame.
/// </summary>
public class AmbiencePlayer : MonoBehaviour
{
    [SerializeField] private AudioMixerGroup output;
    [SerializeField, Tooltip("The scene's AudioListener object (sits at the player).")] private Transform listener;

    [Header("Wind (2D loops)")]
    [SerializeField] private AudioClip dayWind;
    [SerializeField] private AudioClip nightWind;
    [SerializeField, Range(0f, 1f)] private float dayWindVolume = 0.2f;
    [SerializeField, Range(0f, 1f)] private float nightWindVolume = 0.35f;
    [SerializeField, Min(0.01f)] private float crossfadeSeconds = 3f;

    [Header("Indoors")]
    [SerializeField, Range(0f, 1f)] private float indoorVolume = 0.5f;
    [SerializeField] private float indoorCutoffHz = 700f;

    [Header("Birds (Day only)")]
    [SerializeField] private AudioClip[] birdCalls;
    [SerializeField, Range(0f, 1f)] private float birdVolume = 0.3f;
    [SerializeField, Tooltip("Random silence between calls (seconds, min to max).")] private Vector2 birdGap = new Vector2(4f, 13f);
    [SerializeField, Tooltip("How far from the player a call comes from (m, min to max).")] private Vector2 birdDistance = new Vector2(8f, 20f);

    private const float OpenCutoffHz = 22000f;
    private static readonly WaitForSeconds IndoorCheck = new WaitForSeconds(0.5f);

    private AudioSource day, night;
    private AudioLowPassFilter dayFilter, nightFilter;
    private float nightAmount; // 0 = day wind, 1 = night wind
    private float indoorAmount;
    private Coroutine phaseFade, indoorFade, birds;

    private void Awake()
    {
        day = CreateLoop("DayWind", dayWind, out dayFilter);
        night = CreateLoop("NightWind", nightWind, out nightFilter);
        Apply();
    }

    private void Start()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnPhaseChanged += HandlePhaseChanged;
            HandlePhaseChanged(GameManager.Instance.CurrentPhase); // GameManager.Start may already have announced it
        }

        StartCoroutine(WatchIndoors());
    }

    private void OnDestroy()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnPhaseChanged -= HandlePhaseChanged;
        }
    }

    private void HandlePhaseChanged(GameManager.GamePhase phase)
    {
        bool isDay = phase == GameManager.GamePhase.Day;
        if (birds != null)
        {
            StopCoroutine(birds);
            birds = null;
        }

        if (isDay && birdCalls != null && birdCalls.Length > 0)
        {
            birds = StartCoroutine(SingBirds());
        }

        if (isDay || phase == GameManager.GamePhase.Night)
        {
            if (phaseFade != null)
            {
                StopCoroutine(phaseFade);
            }

            phaseFade = StartCoroutine(FadePhase(isDay ? 0f : 1f));
        }
    }

    private AudioSource CreateLoop(string childName, AudioClip clip, out AudioLowPassFilter filter)
    {
        var go = new GameObject(childName);
        go.transform.SetParent(transform, false);
        AudioSource s = go.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.clip = clip;
        s.loop = true;
        s.spatialBlend = 0f;
        s.priority = 0; // never dropped when hundreds of sounds play
        s.outputAudioMixerGroup = output;
        filter = go.AddComponent<AudioLowPassFilter>();
        return s;
    }

    private IEnumerator FadePhase(float target)
    {
        while (!Mathf.Approximately(nightAmount, target))
        {
            nightAmount = Mathf.MoveTowards(nightAmount, target, Time.unscaledDeltaTime / crossfadeSeconds);
            Apply();
            yield return null;
        }
    }

    private IEnumerator WatchIndoors()
    {
        bool wasInside = false;
        while (listener != null)
        {
            bool inside = IndoorAudioZone.At(listener.position) != null;
            if (inside != wasInside)
            {
                wasInside = inside;
                if (indoorFade != null)
                {
                    StopCoroutine(indoorFade);
                }

                indoorFade = StartCoroutine(FadeIndoor(inside ? 1f : 0f));
            }

            yield return IndoorCheck;
        }
    }

    private IEnumerator FadeIndoor(float target)
    {
        while (!Mathf.Approximately(indoorAmount, target))
        {
            indoorAmount = Mathf.MoveTowards(indoorAmount, target, Time.unscaledDeltaTime / 0.6f);
            Apply();
            yield return null;
        }
    }

    private void Apply()
    {
        // Equal-power crossfade, so the wind does not dip halfway.
        float indoor = Mathf.Lerp(1f, indoorVolume, indoorAmount);
        SetLoop(day, dayWindVolume * indoor * Mathf.Cos(nightAmount * Mathf.PI * 0.5f));
        SetLoop(night, nightWindVolume * indoor * Mathf.Sin(nightAmount * Mathf.PI * 0.5f));
        dayFilter.cutoffFrequency = nightFilter.cutoffFrequency = OpenCutoffHz * Mathf.Pow(indoorCutoffHz / OpenCutoffHz, indoorAmount);
    }

    private static void SetLoop(AudioSource source, float volume)
    {
        source.volume = volume;
        bool audible = source.clip != null && volume > 0.001f;
        if (audible && !source.isPlaying)
        {
            source.Play();
        }
        else if (!audible && source.isPlaying)
        {
            source.Pause();
        }
    }

    private IEnumerator SingBirds()
    {
        int last = -1;
        while (listener != null)
        {
            yield return new WaitForSeconds(Random.Range(birdGap.x, birdGap.y));
            int pick = Random.Range(0, birdCalls.Length);
            if (pick == last)
            {
                pick = (pick + 1) % birdCalls.Length; // not the same call twice in a row
            }

            last = pick;
            float angle = Random.Range(0f, Mathf.PI * 2f);
            Vector3 position = listener.position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * Random.Range(birdDistance.x, birdDistance.y);
            if (IndoorAudioZone.At(position) == null)
            {
                SfxPlayer.Play(SfxCategory.Ambience, birdCalls[pick], position, birdVolume, 0.5f, 0.06f);
            }
        }
    }
}
