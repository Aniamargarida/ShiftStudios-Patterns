using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// A push button (from VR_Development_3-interactions, used for the coffee maker's BREW button).
// Press it with your hand (grab it, poke it with a finger, or point the ray at it and pull the trigger):
// the cap sinks in, the controller buzzes and "pressed" fires once. Needs an XR Simple Interactable on
// the same object. This script also has the Haptic functions the other scripts use to buzz a controller.
public class PokeButton : MonoBehaviour
{
    [SerializeField] Transform cap;                 // the part that sinks in (empty = this object)
    [SerializeField] float pressDepth = 0.006f;     // how far it sinks, in metres
    [SerializeField] float hapticAmplitude = 0.4f;  // how hard the controller buzzes (0 to 1)
    [SerializeField] Vector3 localPressDirection = Vector3.back;   // which way it sinks, in this object's own axes

    public UnityEvent pressed;

    XRSimpleInteractable button;
    Vector3 upPosition, downPosition;

    void Start()
    {
        button = GetComponent<XRSimpleInteractable>();
        button.selectEntered.AddListener(OnPressed);

        if (cap == null) cap = transform;
        upPosition = cap.localPosition;

        // InverseTransformVector turns the metres into the cap's own units, however the model is scaled.
        Vector3 sink = transform.TransformDirection(localPressDirection).normalized * pressDepth;
        downPosition = upPosition + (cap.parent ? cap.parent.InverseTransformVector(sink) : sink);
    }

    void OnPressed(SelectEnterEventArgs args)
    {
        if (button.interactorsSelecting.Count > 1) return;   // two hands at the same time is still one press

        Haptic(args.interactorObject, hapticAmplitude, 0.06f);
        pressed.Invoke();
    }

    // The cap is down while something presses it, and back up when it lets go.
    void Update()
    {
        cap.localPosition = button.isSelected ? downPosition : upPosition;
    }

    // Buzzes the controller of one hand.
    // Sockets also "select" things, but they have no controller, so they're skipped.
    public static void Haptic(IXRInteractor hand, float strength, float seconds)
    {
        if (hand == null || hand is XRSocketInteractor) return;

        HapticImpulsePlayer player = hand.transform.GetComponentInParent<HapticImpulsePlayer>();
        if (player != null) player.SendHapticImpulse(strength, seconds);
    }

    // Buzzes every hand that is holding this object.
    public static void Haptic(XRBaseInteractable heldObject, float strength, float seconds)
    {
        foreach (IXRSelectInteractor hand in heldObject.interactorsSelecting)
            Haptic(hand, strength, seconds);
    }
}
