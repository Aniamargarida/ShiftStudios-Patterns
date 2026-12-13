using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// For an object that is "out of place": its <see cref="AnnoyanceSpikes"/> show while it isn't sitting in a socket
/// (like the office's SnapSlots), and go away while it is. Held in the hand still counts as out of place.
/// Put it next to the object's XR Grab Interactable and AnnoyanceSpikes.
/// </summary>
[RequireComponent(typeof(AnnoyanceSpikes))]
public class AnnoyedUntilInPlace : MonoBehaviour
{
    [Tooltip("Empty = the XR interactable on this object (or its parents).")]
    [SerializeField] XRBaseInteractable interactable;

    AnnoyanceSpikes spikes;

    void Awake()
    {
        spikes = GetComponent<AnnoyanceSpikes>();
        if (interactable == null) interactable = GetComponentInParent<XRBaseInteractable>();
    }

    void Update() => spikes.SetShown(!IsInPlace());

    bool IsInPlace()
    {
        if (interactable == null) return false;
        foreach (var interactor in interactable.interactorsSelecting)
            if (interactor is XRSocketInteractor) return true;
        return false;
    }
}
