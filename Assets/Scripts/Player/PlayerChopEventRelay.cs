using UnityEngine;

/// <summary>Forward gathering events only. StructureWork also emits the legacy chop event.</summary>
public class PlayerChopEventRelay : MonoBehaviour
{
    static readonly int WoodState = Animator.StringToHash("Base Layer.GatherWood");
    static readonly int ScrapState = Animator.StringToHash("Base Layer.GatherScrap");
    internal static readonly int FoodState = Animator.StringToHash("Base Layer.GatherFood");
    private PlayerInteractor interactor;

    private void Awake()
    {
        interactor = GetComponentInParent<PlayerInteractor>();
    }

    public void AnimationEvent_ChopHit(AnimationEvent contact) => AnimationEvent_GatherHit(contact);

    public void AnimationEvent_GatherHit(AnimationEvent contact)
    {
        if (interactor == null || !contact.isFiredByAnimator) return;
        var state = contact.animatorStateInfo;
        if (state.fullPathHash == WoodState || state.fullPathHash == ScrapState ||
            state.fullPathHash == FoodState)
            interactor.OnGatherHit(contact.animatorClipInfo.clip, state.fullPathHash,
                Mathf.FloorToInt(state.normalizedTime));
    }
}
