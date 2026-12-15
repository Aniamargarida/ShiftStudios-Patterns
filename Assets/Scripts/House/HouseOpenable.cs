using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Door, lid, drawer or sliding panel in the house that you open by grabbing it and pulling.
/// While a hand holds it, the part follows the hand along its own path: a hinged part turns around its
/// hinge as far as the hand has moved around it, a sliding part moves as far as the hand has moved along
/// the slide. Let go and it stays where it is. It never goes past closed (0) or fully open (1).
/// The hinge (pivot + axis) and the slide are stored in the parent's space, so the house can be moved
/// or rotated without breaking anything. Its colliders are the ones under this object.
/// </summary>
public class HouseOpenable : XRSimpleInteractable
{
    public enum MotionType { Hinge, Slide }

    [Header("Motion")]
    public MotionType motion = MotionType.Hinge;
    [Tooltip("Degrees the part turns around the hinge when fully open (the sign picks the direction).")]
    public float openAngle = 90f;
    [Tooltip("Open when the scene starts.")]
    public bool startOpen;

    [Header("Set up by the House tools (parent space)")]
    [SerializeField] Vector3 localPivot;
    [SerializeField] Vector3 localAxis = Vector3.up;
    [SerializeField] Vector3 localSlide;
    [SerializeField] Vector3 closedLocalPosition;
    [SerializeField] Quaternion closedLocalRotation = Quaternion.identity;

    float amount;            // 0 = closed, 1 = fully open
    Transform hand;          // attach point of the hand holding it, or null
    Vector3 grabHand;        // Slide: where the hand was when it took hold
    Vector3 grabDirection;   // Hinge: direction from the hinge to the hand when it took hold
    float grabAmount;

    /// <summary>How far open the part is, 0 (closed) to 1 (fully open).</summary>
    public float Amount => amount;

    /// <summary>True while the part is more than half open.</summary>
    public bool IsOpen => amount > 0.5f;

    /// <summary>Editor helper: call with the part in its closed pose. Values are world-space.</summary>
    public void SetupHinge(Vector3 worldPivot, Vector3 worldAxis, float angle, bool open)
    {
        motion = MotionType.Hinge;
        CaptureClosed();
        var p = transform.parent;
        localPivot = p ? p.InverseTransformPoint(worldPivot) : worldPivot;
        localAxis = (p ? p.InverseTransformDirection(worldAxis) : worldAxis).normalized;
        openAngle = angle;
        startOpen = open;
    }

    /// <summary>Editor helper: call with the part in its closed pose. Offset is world-space.</summary>
    public void SetupSlide(Vector3 worldOffset, bool open)
    {
        motion = MotionType.Slide;
        CaptureClosed();
        var p = transform.parent;
        localSlide = p ? p.InverseTransformVector(worldOffset) : worldOffset;
        startOpen = open;
    }

    void CaptureClosed()
    {
        closedLocalPosition = transform.localPosition;
        closedLocalRotation = transform.localRotation;
    }

    protected override void Awake()
    {
        base.Awake();
        amount = startOpen ? 1f : 0f;
        Apply(amount);
    }

    protected override void OnSelectEntered(SelectEnterEventArgs args)
    {
        base.OnSelectEntered(args);
        TakeHold(args.interactorObject);
    }

    protected override void OnSelectExited(SelectExitEventArgs args)
    {
        base.OnSelectExited(args);
        if (isSelected) TakeHold(firstInteractorSelecting);   // the other hand still holds it
        else hand = null;
    }

    // Remembers where the hand took hold, so the part moves with the hand instead of jumping to it.
    void TakeHold(IXRSelectInteractor interactor)
    {
        hand = interactor.GetAttachTransform(this);
        grabAmount = amount;
        grabHand = hand.position;
        grabDirection = FromHinge(hand.position);
        Haptic(interactor, 0.15f, 0.04f);
    }

    public override void ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase updatePhase)
    {
        base.ProcessInteractable(updatePhase);
        if (updatePhase != XRInteractionUpdateOrder.UpdatePhase.Dynamic || hand == null) return;

        float target;
        if (motion == MotionType.Hinge)
        {
            // how far the hand has gone around the hinge since it took hold
            Vector3 now = FromHinge(hand.position);
            if (now.sqrMagnitude < 0.0004f || grabDirection.sqrMagnitude < 0.0004f) return;   // hand on the hinge line
            float turned = Vector3.SignedAngle(grabDirection, now, WorldAxis());
            target = grabAmount + turned / openAngle;
        }
        else
        {
            // how far the hand has gone along the slide since it took hold
            Vector3 slide = transform.parent ? transform.parent.TransformVector(localSlide) : localSlide;
            if (slide.sqrMagnitude < 1e-6f) return;
            target = grabAmount + Vector3.Dot(hand.position - grabHand, slide) / slide.sqrMagnitude;
        }

        float before = amount;
        amount = Mathf.Clamp01(target);
        Apply(amount);

        // a small bump in the hand when it reaches fully closed or fully open
        if ((amount == 0f || amount == 1f) && before != amount) Haptic(firstInteractorSelecting, 0.3f, 0.05f);
    }

    Vector3 WorldAxis() => transform.parent ? transform.parent.TransformDirection(localAxis) : localAxis;

    Vector3 FromHinge(Vector3 worldPoint)
    {
        Vector3 pivot = transform.parent ? transform.parent.TransformPoint(localPivot) : localPivot;
        return Vector3.ProjectOnPlane(worldPoint - pivot, WorldAxis());
    }

    /// <summary>Puts the part at k (0 closed .. 1 open) straight away, e.g. from another script.</summary>
    public void SetAmount(float k)
    {
        amount = Mathf.Clamp01(k);
        Apply(amount);
    }

    /// <summary>Places the part at k (0 closed .. 1 open) without changing the stored amount.</summary>
    public void Apply(float k)
    {
        if (motion == MotionType.Hinge)
        {
            var q = Quaternion.AngleAxis(openAngle * k, localAxis);
            transform.localPosition = localPivot + q * (closedLocalPosition - localPivot);
            transform.localRotation = q * closedLocalRotation;
        }
        else
        {
            transform.localPosition = closedLocalPosition + localSlide * k;
            transform.localRotation = closedLocalRotation;
        }
    }

    // Buzzes the controller of the hand (sockets have no controller, so they're skipped).
    static void Haptic(IXRInteractor interactor, float strength, float seconds)
    {
        if (interactor == null || interactor is XRSocketInteractor) return;
        var player = interactor.transform.GetComponentInParent<HapticImpulsePlayer>();
        if (player != null) player.SendHapticImpulse(strength, seconds);
    }
}
