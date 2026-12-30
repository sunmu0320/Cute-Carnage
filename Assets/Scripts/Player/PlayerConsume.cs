using UnityEngine;

/// <summary>
/// Eats one stored food per key press. Food fills hunger; when the player is already nearly full
/// (above max hunger minus half of what one food gives) it heals the same amount of HP instead.
/// The eating motion plays on its own upper-body layer, so the player can keep walking.
/// </summary>
public class PlayerConsume : MonoBehaviour
{
    [Header("References")]
    [SerializeField]
    private ResourceManager resourceManager;

    [SerializeField]
    private HungerSystem hungerSystem;

    [Header("Consume Input")]
    [SerializeField]
    private KeyCode consumeKey = KeyCode.Q;

    [SerializeField, Tooltip("What one food gives: hunger, or HP when the player is already nearly full.")]
    private float hungerRestoreAmount = 20f;

    [SerializeField, Tooltip("Shortest time between two foods. The eating motion also has to finish first.")]
    private float consumeCooldownSeconds = 0.5f;

    [Header("Eating motion")]
    [SerializeField, Tooltip("Can held in the hand while eating.")]
    private GatherToolData heldFood;

    [SerializeField, Tooltip("Animator layer with the 'Eat' state.")]
    private string eatLayerName = "Eat";

    [SerializeField, Min(0.1f), Tooltip("Length of the eating clip (seconds).")]
    private float eatSeconds = 1f;

    [SerializeField, Min(0.01f), Tooltip("Blend in/out time of the motion (seconds).")]
    private float eatBlendSeconds = 0.12f;

    [SerializeField, Min(0f), Tooltip("When the can reaches the mouth: the eating sound starts here (seconds).")]
    private float biteSeconds = 0.3f;

    [SerializeField]
    private AudioClip[] eatSounds;

    [SerializeField, Range(0f, 1f)]
    private float eatVolume = 0.35f;

    [Header("Debug")]
    [SerializeField]
    private bool logWhenNoFood = true;

    private static readonly int EatState = Animator.StringToHash("Eat");
    private PlayerHealth health;
    private PlayerInteractor interactor;
    private PlayerGatherEquipment equipment;
    private Animator animator;
    private int eatLayer = -1;
    private float nextAllowedConsumeTime;
    private float eatTime;
    private bool bitten;

    /// <summary>True while the eating motion plays (the hands are busy, so no shooting).</summary>
    public bool IsEating { get; private set; }

    private void Awake()
    {
        health = GetComponent<PlayerHealth>();
        interactor = GetComponent<PlayerInteractor>();
        equipment = GetComponent<PlayerGatherEquipment>();
    }

    private void Start()
    {
        animator = interactor != null ? interactor.WorkAnimator : GetComponentInChildren<Animator>();
        eatLayer = animator != null ? animator.GetLayerIndex(eatLayerName) : -1;
    }

    private void OnDisable()
    {
        // Pausing disables input while time is frozen: keep the motion and finish it on resume.
        bool gameEnded = GameManager.Instance != null &&
            (GameManager.Instance.IsGameOver || GameManager.Instance.IsVictory);
        if (gameObject.activeInHierarchy && Time.timeScale == 0f && !gameEnded)
            return;
        StopEating();
    }

    private void Update()
    {
        if (IsEating)
            TickEating();

        if (!Input.GetKeyDown(consumeKey) || IsEating || Time.time < nextAllowedConsumeTime)
            return;

        TryConsume();
    }

    /// <summary>Food heals instead of filling hunger once more than half of it would be wasted.</summary>
    internal static bool FoodHeals(float hunger, float maxHunger, float foodAmount) =>
        hunger > maxHunger - foodAmount * 0.5f;

    private void TryConsume()
    {
        if (resourceManager == null || hungerSystem == null)
        {
            Debug.LogWarning("PlayerConsume is missing ResourceManager or HungerSystem reference.");
            return;
        }

        if (health != null && health.IsDead)
            return;

        bool heals = FoodHeals(hungerSystem.CurrentHunger, hungerSystem.MaxHunger, hungerRestoreAmount);
        if (heals && (health == null || health.CurrentHealth >= health.MaxHealth))
            return; // full stomach and full HP: don't waste the food

        if (!resourceManager.TrySpendResource(ResourceType.Food, 1))
        {
            if (logWhenNoFood)
                Debug.Log("No food available to consume.");
            return;
        }

        if (heals)
            health.Heal(Mathf.RoundToInt(hungerRestoreAmount));
        else
            hungerSystem.RestoreHunger(hungerRestoreAmount);

        nextAllowedConsumeTime = Time.time + Mathf.Max(0f, consumeCooldownSeconds);
        StartEating();
    }

    private void StartEating()
    {
        // Hands are busy with a tool: the food still counts, only without the motion.
        if (eatLayer < 0 || ((interactor != null && interactor.IsBusy) || BuildModeController.IsCarrying))
        {
            PlayEatSound();
            return;
        }

        IsEating = true;
        bitten = false;
        eatTime = 0f;
        animator.Play(EatState, eatLayer, 0f);
        if (equipment != null)
            equipment.Equip(heldFood);
    }

    private void TickEating()
    {
        // Starting to gather or build takes the hands over.
        if ((interactor != null && interactor.IsBusy) || BuildModeController.IsCarrying)
        {
            StopEating();
            return;
        }

        eatTime += Time.deltaTime;
        if (!bitten && eatTime >= biteSeconds)
        {
            bitten = true;
            PlayEatSound();
        }

        if (eatTime >= eatSeconds)
        {
            StopEating();
            return;
        }

        float blend = Mathf.Min(eatTime, eatSeconds - eatTime) / eatBlendSeconds;
        animator.SetLayerWeight(eatLayer, Mathf.Clamp01(blend));
    }

    private void StopEating()
    {
        if (!IsEating)
            return;

        IsEating = false;
        if (animator != null)
            animator.SetLayerWeight(eatLayer, 0f);
        if (equipment != null && equipment.CurrentTool == heldFood) // not a tool equipped by new work
            equipment.Unequip();
    }

    private void PlayEatSound() =>
        SfxPlayer.Play(SfxCategory.Player, eatSounds, transform.position + Vector3.up, eatVolume);
}
