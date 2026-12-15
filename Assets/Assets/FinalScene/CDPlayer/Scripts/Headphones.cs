using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// The headphones: let go of them close to your head and they snap on, grab them off your head to take them off.
// While they're on you hear the CD player (see CDPlayer) and the annoyance spikes go away.
public class Headphones : MonoBehaviour
{
    [SerializeField] AnnoyanceSpikes spikes;
    [SerializeField] Vector3 onHead = new Vector3(0f, -0.04f, -0.015f);   // where they sit, seen from the camera
    [SerializeField] float snapDistance = 0.2f;                           // how close to your head you let go of them

    public bool worn;

    // The head is a socket on the camera, made here so the XR rig doesn't need changing.
    // It only takes things on the "Headphones" interaction layer, so a CD or the notebook never ends up on your head.
    void Start()
    {
        GameObject head = new GameObject("Headphones Socket");
        head.SetActive(false);
        head.transform.SetParent(Camera.main.transform, false);
        head.transform.localPosition = onHead;

        SphereCollider area = head.AddComponent<SphereCollider>();
        area.isTrigger = true;
        area.radius = snapDistance;
        head.AddComponent<Rigidbody>().isKinematic = true;

        XRSocketInteractor socket = head.AddComponent<XRSocketInteractor>();
        socket.interactionLayers = InteractionLayerMask.GetMask("Headphones");
        socket.showInteractableHoverMeshes = false;
        socket.selectEntered.AddListener(PutOn);
        socket.selectExited.AddListener(TakeOff);
        head.SetActive(true);
    }

    void PutOn(SelectEnterEventArgs args)
    {
        worn = true;
    }

    void TakeOff(SelectExitEventArgs args)
    {
        worn = false;
    }

    void Update()
    {
        spikes.SetShown(!worn);
    }
}
