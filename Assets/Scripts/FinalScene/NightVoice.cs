using System.Collections;
using UnityEngine;

// John/Jane's voice in the final scene (scene 5), on one 2D AudioSource.
// SleepSceneFlow calls StartThoughts when you lie down and StopThoughts when the music starts.
// If you wait too long, it hints at what to do next, and it reacts when you let go of the volume knob.
public class NightVoice : MonoBehaviour
{
    [SerializeField] AudioSource voice;
    [SerializeField] SleepSceneFlow flow;
    [SerializeField] Headphones headphones;
    [SerializeField] CDPlayer cdPlayer;

    [Header("Trying to sleep, in order")]
    [SerializeField] AudioClip[] thoughts;
    [SerializeField] float[] pauses = { 3f, 4f, 3f, 2f };   // silence before each thought: they come faster

    [Header("If you wait")]
    [SerializeField] float waitBeforeHint = 15f;
    [SerializeField] AudioClip lookAtNotes;     // notebook glowing
    [SerializeField] AudioClip musicWillHelp;   // headphones not on yet
    [SerializeField] AudioClip tooQuiet;        // headphones on, no music (or the volume is all the way down)

    [Header("Volume knob")]
    [SerializeField] AudioClip tooLoud;
    [SerializeField] AudioClip perfect;

    bool thinking;
    float waited;
    float volume = 0.5f;

    public void StartThoughts()
    {
        StartCoroutine(Thoughts());
    }

    public void StopThoughts()
    {
        thinking = false;   // the thought that is playing finishes, no new ones start
    }

    IEnumerator Thoughts()
    {
        thinking = true;
        for (int i = 0; i < thoughts.Length; i++)
        {
            yield return new WaitForSeconds(pauses[i]);
            if (!thinking) yield break;
            Say(thoughts[i]);
            yield return new WaitForSeconds(thoughts[i].length);
        }
        thinking = false;
    }

    void Update()
    {
        // only hint when nothing is being said
        if (thinking || voice.isPlaying)
        {
            waited = 0f;
            return;
        }

        waited += Time.deltaTime;
        if (waited < waitBeforeHint) return;
        waited = 0f;

        if (flow.CurrentPhase == SleepSceneFlow.Phase.NotebookGlowing)
        {
            Say(lookAtNotes);
        }
        else if (flow.CurrentPhase == SleepSceneFlow.Phase.WaitingForMusic || flow.CurrentPhase == SleepSceneFlow.Phase.FallingAsleep)
        {
            if (!headphones.worn) Say(musicWillHelp);
            else if (!cdPlayer.IsPlaying()) Say(tooQuiet);
        }
    }

    // The volume knob's Value Changed calls this.
    public void VolumeChanged(float value)
    {
        volume = value;
    }

    // The volume knob's Select Exited (letting go of it) calls this.
    public void KnobLetGo()
    {
        if (!headphones.worn || !cdPlayer.IsPlaying()) return;
        if (volume > 0.85f) Say(tooLoud);
        else if (volume < 0.15f) Say(tooQuiet);
        else Say(perfect);
    }

    void Say(AudioClip clip)
    {
        voice.clip = clip;
        voice.Play();
    }
}
