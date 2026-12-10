using UnityEngine;
using UnityEngine.Audio;

// Put this on the notebook. When a hand (tag Player) touches it, the gaze effect fades away.
// The touch sound only plays once the notebook is glowing, and only repeats after a delay.
public class NotebookTouch : MonoBehaviour
{
    public GazeTrigger gazeTrigger;   // drag the Gaze Zone here
    public AudioSource clip;

    [Header("Sound")]
    [Tooltip("The notebook's GlowEffect. Leave empty if it is on this object or a parent.")]
    public GlowEffect notebookGlow;
    [Tooltip("Seconds before the sound can play again.")]
    public float repeatDelay = 5f;

    float nextSoundTime;

    void Awake()
    {
        if (notebookGlow == null)
            notebookGlow = GetComponentInParent<GlowEffect>();

        if (notebookGlow == null)
            Debug.LogWarning("NotebookTouch: no GlowEffect found, the sound will not play.", this);
    }

    void OnTriggerEnter(Collider other)
    {
        // the collider itself or one of its parents has the Player tag
        for (Transform t = other.transform; t != null; t = t.parent)
        {
            if (!t.CompareTag("Player")) continue;

            gazeTrigger.FadeAway();
            PlaySound();
            return;
        }
    }

    void PlaySound()
    {
        // GlowEffect turns itself on when the glow starts
        bool glowing = notebookGlow != null && notebookGlow.enabled;
        if (clip == null || !glowing || Time.time < nextSoundTime) return;

        clip.Play();
        nextSoundTime = Time.time + repeatDelay;
    }
}