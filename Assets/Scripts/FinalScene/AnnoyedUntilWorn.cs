using UnityEngine;

/// <summary>
/// The headphones nag until they are on: their <see cref="AnnoyanceSpikes"/> show while
/// <see cref="CDHeadphones.IsWorn"/> is false and go away once they are put on.
/// Taking them off again brings the spikes back.
/// Put it next to the headphones' CDHeadphones and AnnoyanceSpikes.
/// </summary>
[RequireComponent(typeof(AnnoyanceSpikes))]
public class AnnoyedUntilWorn : MonoBehaviour
{
    [Tooltip("Empty = the CDHeadphones on this object (or its parents).")]
    [SerializeField] CDHeadphones headphones;

    AnnoyanceSpikes spikes;

    void Awake()
    {
        spikes = GetComponent<AnnoyanceSpikes>();
        if (headphones == null) headphones = GetComponentInParent<CDHeadphones>();
    }

    void Update() => spikes.SetShown(headphones == null || !headphones.IsWorn);
}
