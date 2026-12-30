using UnityEngine;

/// <summary>Reaches both arms out to something held in front of the body. Call from LateUpdate, after the Animator.</summary>
public sealed class CarryArms
{
    private const float ElbowDrop = 0.25f;
    private readonly Animator animator;

    public CarryArms(Animator animator) => this.animator = animator;

    public void Reach(Vector3 leftHand, Vector3 rightHand)
    {
        if (animator == null || !animator.isHuman) return;
        Reach(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, leftHand);
        Reach(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, rightHand);
    }

    private void Reach(HumanBodyBones upperBone, HumanBodyBones lowerBone, HumanBodyBones handBone, Vector3 target)
    {
        Transform upper = animator.GetBoneTransform(upperBone), lower = animator.GetBoneTransform(lowerBone), hand = animator.GetBoneTransform(handBone);
        upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, target + Vector3.down * ElbowDrop - upper.position) * upper.rotation;
        lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, target - lower.position) * lower.rotation;
    }
}
