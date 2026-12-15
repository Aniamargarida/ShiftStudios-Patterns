using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// The CD player's volume: a knob you grab and slide along a track from Low to High, value 0 to 1
// (the Slide part of GrabDrag from VR_Development_3-interactions). It's its own kind of interactable
// (it inherits from XRBaseInteractable), so the knob doesn't fly to your hand: it only follows your hand along the track.
public class VolumeSlider : XRBaseInteractable
{
    [SerializeField] Transform knob;    // the part that moves (empty = this object)
    [SerializeField] Transform low;
    [SerializeField] Transform high;
    [SerializeField] float value = 0.5f;

    public UnityEvent<float> valueChanged;

    Transform hand;      // the hand's attach point while it holds the knob, or null
    Vector3 grabPoint;
    float grabValue;

    protected override void Awake()
    {
        base.Awake();
        if (knob == null) knob = transform;
        PlaceKnob();
    }

    void Start()
    {
        valueChanged.Invoke(value);   // so the CD player starts at the slider's volume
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

    // Remembers where the hand took hold, so the knob moves along with the hand instead of jumping to it.
    void TakeHold(IXRSelectInteractor interactor)
    {
        hand = interactor.GetAttachTransform(this);
        grabPoint = hand.position;
        grabValue = value;
    }

    void LateUpdate()
    {
        if (hand == null) return;
        Vector3 track = high.position - low.position;
        float moved = Vector3.Dot(hand.position - grabPoint, track) / track.sqrMagnitude;   // in track lengths
        SetValue(grabValue + moved);
    }

    public void SetValue(float newValue)
    {
        newValue = Mathf.Clamp01(newValue);
        if (newValue == value) return;
        value = newValue;
        PlaceKnob();
        valueChanged.Invoke(value);
    }

    void PlaceKnob()
    {
        knob.localPosition = Vector3.Lerp(low.localPosition, high.localPosition, value);
    }
}
