using UnityEngine;

/// <summary>
/// Idle twinkle on a food can so it's easy to spot. Looping particle system on a child of the food prefab;
/// plays only during Day (food can't be gathered at night). Switched by GameManager.OnPhaseChanged, no polling.
/// Hidden automatically when the node is depleted (the whole node is deactivated).
/// </summary>
[RequireComponent(typeof(ParticleSystem))]
public class FoodGlint : MonoBehaviour
{
    private ParticleSystem glint;
    private GameManager subscribed;

    private void Awake()
    {
        glint = GetComponent<ParticleSystem>();
    }

    private void OnEnable()
    {
        subscribed = GameManager.Instance;
        if (subscribed != null)
            subscribed.OnPhaseChanged += HandlePhaseChanged;
        Apply(subscribed == null || subscribed.IsDay);
    }

    private void OnDisable()
    {
        if (subscribed != null)
            subscribed.OnPhaseChanged -= HandlePhaseChanged;
        subscribed = null;
    }

    private void HandlePhaseChanged(GameManager.GamePhase phase) => Apply(phase == GameManager.GamePhase.Day);

    private void Apply(bool day)
    {
        if (day && !glint.isPlaying)
            glint.Play();
        else if (!day && glint.isPlaying)
            glint.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }
}
