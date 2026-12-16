using UnityEngine;
using UnityEngine.Events;

// Simple physical button. The player's hand/controller touches it and it moves down.
// Needs: a Collider (Is Trigger) on this object. The hand needs a Collider +
// kinematic Rigidbody and the tag "Hand".
public class Button : MonoBehaviour
{
    public Transform visual;          // the part that moves (leave empty to move this object)
    public float pressDepth = 0.01f;  // how far it goes down (meters)
    public string handTag = "Hand";
    public UnityEvent onPressed;

    Vector3 startPos;
    bool pressed;

    void Start()
    {
        if (visual == null) visual = transform;
        startPos = visual.localPosition;
    }

    void OnTriggerEnter(Collider other)
    {
        if (pressed || !other.CompareTag(handTag)) return;

        pressed = true;
        visual.localPosition = startPos - new Vector3(0, pressDepth, 0);
        onPressed.Invoke();
    }

    void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag(handTag)) return;

        pressed = false;
        visual.localPosition = startPos;
    }
}