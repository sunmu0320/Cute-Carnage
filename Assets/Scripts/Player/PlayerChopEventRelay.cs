using UnityEngine;

/// <summary>Receives the logging clip's axe-contact animation event (set in logging.fbx import settings) on
/// the Animator's object and forwards it to PlayerInteractor, which counts it as one chop.</summary>
public class PlayerChopEventRelay : MonoBehaviour
{
    private PlayerInteractor interactor;

    private void Awake()
    {
        interactor = GetComponentInParent<PlayerInteractor>();
    }

    public void AnimationEvent_ChopHit()
    {
        if (interactor != null)
            interactor.OnChopHit();
    }
}
