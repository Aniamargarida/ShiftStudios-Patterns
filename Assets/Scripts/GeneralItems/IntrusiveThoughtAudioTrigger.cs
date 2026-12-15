using UnityEngine;

/// <summary>
/// Plays an intrusive-thought dialogue line when the player walks into this zone.
///  - Uses this GameObject's Collider as the area (the same one the hesitation zone already uses).
///  - The player counts as inside when their head (the XR camera) is in the area, so hands,
///    held objects and the rig's other colliders can't set it off, and no tags are needed.
///  - Plays once per scene load by default. Leaving the zone doesn't stop the line.
/// Assign the dialogue clip on the Audio Source.
/// </summary>
[RequireComponent(typeof(Collider))]
public class IntrusiveThoughtAudioTrigger : MonoBehaviour
{
    [Tooltip("The Audio Source that plays the dialogue. Its Audio Clip is the recording.")]
    [SerializeField] private AudioSource audioSource;

    [Tooltip("Play the dialogue only the first time the player enters, until the scene is loaded again.")]
    [SerializeField] private bool playOnlyOnce = true;

    [Tooltip("The player's head. Empty = the Main Camera.")]
    [SerializeField] private Transform playerHead;

    private Collider area;
    private bool wasInside;
    private bool hasPlayed;

    private void Awake()
    {
        area = GetComponent<Collider>();
    }

    private void Start()
    {
        if (playerHead == null && Camera.main != null)
            playerHead = Camera.main.transform;

        if (audioSource == null)
            Debug.LogWarning("[IntrusiveThoughtAudioTrigger] No Audio Source assigned.", this);
        if (playerHead == null)
            Debug.LogWarning("[IntrusiveThoughtAudioTrigger] No player head found (no Main Camera).", this);
    }

    private void Update()
    {
        if (playerHead == null || area == null || !area.enabled)
            return;

        bool inside = Contains(playerHead.position);
        if (inside && !wasInside)
            OnPlayerEntered();
        wasInside = inside;
    }

    private void OnPlayerEntered()
    {
        if (playOnlyOnce && hasPlayed)
            return;
        if (audioSource == null || audioSource.clip == null)
            return;
        if (audioSource.isPlaying)
            return;   // already speaking: let it finish

        audioSource.Play();
        hasPlayed = true;
    }

    private bool Contains(Vector3 point) => (area.ClosestPoint(point) - point).sqrMagnitude < 1e-6f;

    private void Reset()
    {
        audioSource = GetComponent<AudioSource>();
    }
}
