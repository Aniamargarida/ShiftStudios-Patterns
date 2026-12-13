using UnityEngine;
using UnityEngine.Audio;

// Put this on the notebook. When a hand (tag Player) touches it, the gaze effect fades away
// and the notebook stops glowing.
// The touch sound only plays once the notebook has glowed, and only repeats after a delay.
public class NotebookTouch : MonoBehaviour
{
    public GazeTrigger gazeTrigger;   // drag the Gaze Zone here
    public AudioSource clip;

    [Header("Sound")]
    [Tooltip("The notebook's GlowEffect. Leave empty if it is on this object or a parent.")]
    public GlowEffect notebookGlow;
    [Tooltip("Seconds before the sound can play again.")]
    public float repeatDelay = 5f;

    [Header("When it can be touched")]
    [Tooltip("Leave empty to find the puzzle in the scene.")]
    public SnapPuzzleManager puzzle;
    [Tooltip("Available once this many rounds are done.")]
    public int availableFromRound = 1;
    [Tooltip("Not available anymore once this many rounds are done.")]
    public int unavailableFromRound = 2;

    float nextSoundTime;
    bool hasGlowed;

    void Awake()
    {
        if (notebookGlow == null)
            notebookGlow = GetComponentInParent<GlowEffect>();

        if (puzzle == null)
            puzzle = FindFirstObjectByType<SnapPuzzleManager>();

        if (notebookGlow == null)
            Debug.LogWarning("NotebookTouch: no GlowEffect found, the sound will not play.", this);
    }

    void OnTriggerEnter(Collider other)
    {
        // only available after the first try, and not anymore after the second one is completed
        if (puzzle != null && (puzzle.RoundsCompleted < availableFromRound || puzzle.RoundsCompleted >= unavailableFromRound)) return;

        // the collider itself or one of its parents has the Player tag
        for (Transform t = other.transform; t != null; t = t.parent)
        {
            if (!t.CompareTag("Player")) continue;

            gazeTrigger.FadeAway();
            PlaySound();
            if (notebookGlow != null) notebookGlow.StopGlow();
            return;
        }
    }

    void PlaySound()
    {
        // GlowEffect turns itself on when the glow starts
        if (notebookGlow != null && notebookGlow.enabled) hasGlowed = true;

        if (clip == null || !hasGlowed || Time.time < nextSoundTime) return;

        clip.Play();
        nextSoundTime = Time.time + repeatDelay;
    }
}