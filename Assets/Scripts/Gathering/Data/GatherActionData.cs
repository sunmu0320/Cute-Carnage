using UnityEngine;

[CreateAssetMenu(fileName = "GatherAction", menuName = "Cute Carnage/Gathering/Action")]
public sealed class GatherActionData : ScriptableObject
{
    [Header("Action")]
    [SerializeField] ResourceType resourceType;
    [SerializeField] GatherToolData requiredTool;
    [SerializeField, Tooltip("Reference for Animator setup, including the temporary pickup clip.")]
    AnimationClip clip;
    [SerializeField, Min(.01f)] float basePlaybackSpeed = 1f;
    [SerializeField] bool finishRecovery = true;
    [SerializeField, Tooltip("Zero uses animation events. Positive values are seconds per action at 1x for temporary clips."), Min(0)]
    float timedHitInterval;

    [Header("Presentation")]
    [SerializeField, Min(0)] float impactHeight;
    [SerializeField, Tooltip("Tilt in degrees on regular and final hits.")] Vector2 wobbleAngles;
    [SerializeField] AudioClip[] hitSounds = System.Array.Empty<AudioClip>();
    [SerializeField, Range(0, 1)] float hitVolume = .7f;
    [SerializeField] AudioClip[] completeSounds = System.Array.Empty<AudioClip>();
    [SerializeField, Range(0, 1)] float completeVolume = .5f;
    [SerializeField, Tooltip("UI (2D) sound when the resource icon lands in its HUD slot and the count goes up.")]
    AudioClip[] arrivalSounds = System.Array.Empty<AudioClip>();
    [SerializeField, Range(0, 1)] float arrivalVolume = .5f;

    // ResourceType orders Food before Scrap. Never cast its integer to an Animator ID.
    public GatherActionType ActionType => resourceType switch
    {
        ResourceType.Wood => GatherActionType.Wood,
        ResourceType.Scrap => GatherActionType.Scrap,
        ResourceType.Food => GatherActionType.Food,
        _ => GatherActionType.None
    };

    public ResourceType ResourceType => resourceType;
    public GatherToolData RequiredTool => requiredTool;
    public AnimationClip Clip => clip;
    public float BasePlaybackSpeed => Mathf.Max(.01f, basePlaybackSpeed);
    public bool FinishRecovery => finishRecovery;
    public float TimedHitInterval => timedHitInterval;
    public float ImpactHeight => impactHeight;
    public Vector2 WobbleAngles => wobbleAngles;
    public AudioClip[] HitSounds => hitSounds;
    public float HitVolume => hitVolume;
    public AudioClip[] CompleteSounds => completeSounds;
    public float CompleteVolume => completeVolume;
    public AudioClip[] ArrivalSounds => arrivalSounds;
    public float ArrivalVolume => arrivalVolume;
}
