using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// One cup (from VR_Development_3-interactions): filled by the coffee maker, pours out when tipped.
// At your mouth you drink, anywhere else it spills.
// "Axis" is a child whose green Y axis runs up through the middle of the cup, from the bottom; the house
// cups come from Blender lying on their side, so they need it. All heights and radii are along that axis.
public class Cup : MonoBehaviour
{
    [SerializeField] Transform axis;                 // empty = this object
    [SerializeField] Transform coffee;               // flat disc that is the coffee surface (child of Axis)
    [SerializeField] ParticleSystem pourDrops;
    [SerializeField] AudioSource spillSound;
    [SerializeField] AnimationCurve insideRadius;    // inside radius of the cup at fill 0..1
    [SerializeField] float bottomHeight = 0.02f;
    [SerializeField] float fullHeight = 0.045f;
    [SerializeField] float rimHeight = 0.075f;
    [SerializeField] float rimRadius = 0.05f;
    [SerializeField] float pourSpeed = 0.6f;

    XRGrabInteractable grab;
    CoffeeMoment moment;
    float fill;
    bool wasPouring;

    void Start()
    {
        grab = GetComponent<XRGrabInteractable>();
        moment = FindFirstObjectByType<CoffeeMoment>();
        if (axis == null) axis = transform;
        SetFill(0f);
    }

    public void AddCoffee(float amount)
    {
        SetFill(fill + amount);
    }

    public bool IsFull()
    {
        return fill >= 0.95f;
    }

    public bool InHand()
    {
        return grab.isSelected && !(grab.firstInteractorSelecting is XRSocketInteractor);
    }

    void Update()
    {
        Vector3 up = axis.up;
        float tilt = Vector3.Angle(up, Vector3.up);
        bool pouring = fill > 0f && tilt > Mathf.Lerp(105f, 45f, fill);

        bool spilling = false;
        if (pouring)
        {
            SetFill(fill - pourSpeed * Time.deltaTime);

            Vector3 rim = axis.position + up * rimHeight;
            Camera cam = Camera.main;
            bool atMouth = false;
            if (cam != null)
            {
                Transform head = cam.transform;
                Vector3 mouth = head.position - head.up * 0.08f;
                atMouth = Vector3.Distance(rim, mouth) < 0.12f;
            }
            if (atMouth)
            {
                PokeButton.Haptic(grab, 0.2f, 0.05f);
                if (moment != null) moment.Drink();
            }
            else
            {
                spilling = true;
                Vector3 downhill = Vector3.ProjectOnPlane(Vector3.down, up).normalized;
                pourDrops.transform.position = rim + downhill * rimRadius;
                pourDrops.Emit(1);
            }
        }
        else if (wasPouring && fill <= 0f)
        {
            if (moment != null) moment.CupEmptied(this);
        }
        wasPouring = pouring;

        if (spillSound != null)
        {
            if (spilling && !spillSound.isPlaying) spillSound.Play();
            if (!spilling && spillSound.isPlaying) spillSound.Stop();
        }
    }

    void SetFill(float value)
    {
        fill = Mathf.Clamp01(value);
        coffee.gameObject.SetActive(fill > 0.001f);
        float width = insideRadius.Evaluate(fill) * 2f;
        coffee.localPosition = new Vector3(0f, bottomHeight + fill * fullHeight, 0f);
        coffee.localScale = new Vector3(width, 0.001f, width);
    }
}
