using UnityEngine;

// Leonor's therapist animations (idle and talking) are standing ones. This bends the legs every frame, after the
// animation has played, so the therapist sits in the chair while the upper body still moves along with the animation.
public class SittingLegs : MonoBehaviour
{
    [SerializeField] Animator animator;
    [SerializeField] float hipBend = 68f;    // degrees the upper legs come forward
    [SerializeField] float kneeBend = 62f;   // degrees the lower legs go back down

    void LateUpdate()
    {
        Bend(HumanBodyBones.LeftUpperLeg, hipBend);
        Bend(HumanBodyBones.RightUpperLeg, hipBend);
        Bend(HumanBodyBones.LeftLowerLeg, -kneeBend);
        Bend(HumanBodyBones.RightLowerLeg, -kneeBend);
    }

    // Turns a leg bone around the body's left-right axis (positive = forward).
    void Bend(HumanBodyBones bone, float degrees)
    {
        Transform leg = animator.GetBoneTransform(bone);
        leg.Rotate(transform.right, -degrees, Space.World);
    }
}
