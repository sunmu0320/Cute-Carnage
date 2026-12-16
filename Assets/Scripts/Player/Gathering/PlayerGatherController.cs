using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class PlayerGatherController : MonoBehaviour
{
    static readonly int FoodHeight = Animator.StringToHash("FoodHeight");
    [Header("Gathering Actions")]
    [SerializeField] GatherActionData woodAction;
    [SerializeField] GatherActionData scrapAction;
    [SerializeField] GatherActionData foodAction;

    [Header("Gathering Events")]
    [UnityEngine.Serialization.FormerlySerializedAs("chopFallbackSeconds")]
    [SerializeField, Tooltip("Fallback interval if an animation contact event is missing.")]
    float hitFallbackSeconds = 2.5f;

    public ResourceNode CurrentNode { get; private set; }
    bool hitPending;
    internal bool HasPendingHit => hitPending;
    int lastHitCycle = -1;
    int hitStateHash;
    AnimationClip expectedClip;
    PlayerGatherEquipment equipment;
    // Warn once per action so a broken clip setup is visible without flooding the console.
    readonly System.Collections.Generic.HashSet<GatherActionData> warnedFallback = new();

    void Awake() => equipment = GetComponent<PlayerGatherEquipment>();

    internal void OnGatherHit(AnimationClip clip, int stateHash, int cycle)
    {
        if (CurrentNode == null || !expectedClip || cycle <= lastHitCycle) return;
        // Food uses Mid as its timing reference. Both weighted children may fire
        // at the same time, so accept the first event per cycle from this state.
        if (CurrentNode.ResourceType == ResourceType.Food
            ? stateHash != PlayerChopEventRelay.FoodState
            : clip != expectedClip) return;
        hitStateHash = stateHash;
        lastHitCycle = cycle;
        hitPending = true;
    }

    internal bool TryStart(PlayerInteractor player, PlayerWorkSession work, ResourceNode node)
    {
        if (!isActiveAndEnabled || work.IsBusy || player.ResourceManager == null ||
            Time.timeScale <= 0f || GameManager.Instance == null || !GameManager.Instance.IsDay ||
            !InReach(player, node, 0f))
            return false;

        var action = node.ResourceType switch
        {
            ResourceType.Wood => woodAction,
            ResourceType.Scrap => scrapAction,
            ResourceType.Food => foodAction,
            _ => null
        };
        if (!action || !action.RequiredTool || action.ResourceType != node.ResourceType)
        {
            Debug.LogError($"Invalid gathering action for {node.ResourceType}.", this);
            return false;
        }
        var stats = GatherStatCalculator.Calculate(action);
        if (action.ActionType == GatherActionType.Food && player.WorkAnimator)
        {
            // Sample once before the can starts shaking. Ignore the glint and UI.
            var can = node.GetComponentInChildren<MeshRenderer>();
            float height = (can ? can.bounds.center.y : node.transform.position.y) - transform.position.y;
            player.WorkAnimator.SetFloat(FoodHeight, height);
        }
        work.BeginGather(Gather(player, work.Progress, node, action, stats),
            node.transform.position - transform.position, action.ActionType, stats.PlaybackSpeed);
        return true;
    }

    internal bool InReach(PlayerInteractor player, ResourceNode node, float tolerance)
    {
        if (node == null || !node.CanInteract(player))
            return false;
        Vector3 delta = node.transform.position - transform.position;
        delta.y = 0f;
        float radius = node.GatherDistance + tolerance;
        return delta.sqrMagnitude <= radius * radius;
    }

    IEnumerator Gather(PlayerInteractor player, GatherProgressPresenter progress,
        ResourceNode node, GatherActionData action, GatherStats stats)
    {
        CurrentNode = node;
        expectedClip = action.TimedHitInterval <= 0f ? action.Clip : null;
        lastHitCycle = -1;
        hitPending = false;
        try
        {
            if (equipment) equipment.Equip(action.RequiredTool);
            progress.Show(node.GatherBarAnchor != null ? node.GatherBarAnchor : node.transform,
                node.GatherProgress);
            var shake = node.GetComponentInChildren<SimpleShake>();
            var renderer = node.GetComponentInChildren<Renderer>();
            var trunk = shake != null ? shake.GetComponent<Collider>() : null;
            float timer = 0f;
            float interval = action.TimedHitInterval;
            // Begin runs immediately. The current frame's delta predates the request.
            float lastTick = Time.time;
            while (isActiveAndEnabled && InReach(player, node, .5f))
            {
                float now = Time.time;
                timer += (now - lastTick) * stats.PlaybackSpeed;
                lastTick = now;
                bool due = interval > 0f ? timer >= interval : hitPending || timer >= hitFallbackSeconds;
                if (due)
                {
                    if (interval <= 0f && !hitPending && warnedFallback.Add(action))
                        Debug.LogWarning($"[Gather] {action.name}: no hit event arrived in {hitFallbackSeconds}s, " +
                            "using the fallback timer. Check that the Animator state's clip matches the action's Clip " +
                            "and that the clip has an AnimationEvent_GatherHit/ChopHit event.", action);
                    hitPending = false;
                    timer = interval > 0f ? timer - interval : 0f;
                    if (!node.TryApplyWork(player, stats.Power))
                        yield break;
                    progress.SetProgress(node.GatherProgress);
                    bool last = node.CurrentDurability == 0;
                    PlayHit(node, action, shake, renderer, trunk, last);
                    if (last)
                    {
                        // Copy the source visuals before the payout deactivates the node.
                        PlayCompletion(node, action);
                        node.Interact(player);
                        // The node is already depleted. Keep the grip and movement lock
                        // through the remainder of this swing, independent of node range.
                        if (action.FinishRecovery &&
                            lastHitCycle >= 0 && action.Clip)
                        {
                            progress.Hide();
                            CurrentNode = null;
                            var animator = player.WorkAnimator;
                            float remaining = action.Clip.length;
                            while (isActiveAndEnabled && animator && animator.isActiveAndEnabled && remaining > 0f)
                            {
                                var state = animator.GetCurrentAnimatorStateInfo(0);
                                if (state.fullPathHash != hitStateHash ||
                                    state.normalizedTime >= lastHitCycle + 1) break;
                                remaining -= Time.deltaTime * stats.PlaybackSpeed;
                                yield return null;
                            }
                        }
                        yield break;
                    }
                }
                yield return null;
            }
        }
        finally
        {
            if (equipment) equipment.Unequip();
            expectedClip = null;
            hitPending = false;
            CurrentNode = null;
        }
    }

    void PlayHit(ResourceNode node, GatherActionData action, SimpleShake shake,
        Renderer visual, Collider trunk, bool last)
    {
        Vector3 origin = node.transform.position;
        Vector3 soundPosition = origin;
        if (node.ResourceType == ResourceType.Wood)
        {
            Vector3 towardPlayer = transform.position - origin;
            towardPlayer.y = 0f;
            float height = origin.y + action.ImpactHeight;
            if (trunk != null)
                soundPosition = trunk.ClosestPoint(origin + towardPlayer + Vector3.up * action.ImpactHeight);
            soundPosition.y = height;
            if (shake != null && !last)
                shake.Wobble(-towardPlayer, action.WobbleAngles.x, .6f);
            TreeChopFX.PlayChop(soundPosition, towardPlayer,
                visual != null ? visual.bounds : new Bounds(origin, Vector3.one),
                node.DropsLeaves, node.LeafColor);
        }
        else
        {
            Bounds bounds = ScrapFX.BoundsOf(node);
            soundPosition = bounds.center;
            if (node.ResourceType == ResourceType.Food)
            {
                if (shake != null && !last)
                    shake.Wobble(Random.insideUnitSphere, action.WobbleAngles.x, .4f);
                FoodFX.PlayPull(bounds);
            }
            else
            {
                if (shake != null && !last)
                    shake.Shake(.2f, .06f);
                var tip = equipment ? equipment.ImpactPoint : null;
                ScrapFX.PlayImpact(bounds, transform.position - bounds.center, tip, last);
            }
        }
        SfxPlayer.Play(SfxCategory.Player, action.HitSounds, soundPosition, action.HitVolume);
    }

    void PlayCompletion(ResourceNode node, GatherActionData action)
    {
        var clips = action.CompleteSounds;
        float volume = action.CompleteVolume;
        ResourcePickupFX.SetArrivalSound(node.ResourceType, action.ArrivalSounds, action.ArrivalVolume);
        switch (node.ResourceType)
        {
            case ResourceType.Wood:
                TreeChopFX.PlayFall(node, node.transform.position - transform.position, clips, volume);
                break;
            case ResourceType.Food:
                FoodFX.PlayCollect(node, clips, volume);
                break;
            case ResourceType.Scrap:
                ScrapFX.PlayCollect(node, clips, volume);
                break;
        }
    }
}
