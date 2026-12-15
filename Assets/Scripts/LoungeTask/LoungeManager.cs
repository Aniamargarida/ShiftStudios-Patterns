using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// The eating area, step by step: the coworker invites you, you sit on the glowing chair, you talk,
// you pick up the glowing fork (the room turns to jelly), you read the notebook, then you breathe.
public class LoungeManager : MonoBehaviour
{
    [Header("Movement")]
    public Behaviour[] bodyMovement;   // walking, teleporting... (never the head)

    [Header("Voices")]
    public AudioSource internalVoice;
    public AudioSource coworkerVoice;
    public AudioClip coworkerInvite;
    public AudioClip coworkerLine1;
    public AudioClip playerReply;
    public AudioClip coworkerLine2;
    public AudioClip coworkerLine3;
    public AudioClip thoughtsBFork;    // thoughts before the fork
    public AudioClip thoughtsAFork;    // thoughts after picking up the fork
    public AudioClip coworkerBye;

    [Header("Chair/Seating")]
    public XRBaseInteractable chair;
    public GlowEffect chairGlow;
    public SeatAligner seatAligner;
    public ScreenFader screenFader;

    [Header("Fork")]
    public XRBaseInteractable fork;
    public GlowEffect forkGlow;
    public float forkDelaySecs = 5f;   // seconds into the thoughts before the fork glows
    bool forkPickedUp;                 // you can pick it up as soon as you sit, before it glows

    [Header("Notebook")]
    public XRBaseInteractable notebook;
    public GlowEffect notebookGlow;
    public NotebookInteraction notebookUI;
    public GameObject notebookCanvas;

    [Header("Jelly")]
    public Volume jelly;
    public float jellyRampSeconds = 6f;

    [Header("Coworker volume")]
    public float lowerAfterSeconds = 5f;
    [SerializeField, Range(0f, 1f)] private float loweredVolume = 0.25f;
    public float lowerFadeSeconds = 2f;

    [SerializeField] private BreathingExercise breathing;

    IEnumerator Start()
    {
        float coworkerNormalVolume = coworkerVoice.volume;
        fork.enabled = false;
        fork.selectEntered.AddListener(ForkPickedUp);
        notebook.enabled = false;
        jelly.weight = 0f;
        SetBodyMovement(false);

        // The coworker invites you, then you can walk to the glowing chair.
        yield return PlayClip(internalVoice, coworkerInvite);
        SetBodyMovement(true);
        chairGlow.StartGlow();
        yield return new WaitUntil(() => chair.isSelected);
        chairGlow.StopGlow();
        SetBodyMovement(false);

        // Sit down behind a quick fade to black.
        yield return screenFader.FadeOut();
        seatAligner.AlignToSeat();
        fork.enabled = true;   // from now on you can pick up the fork
        yield return screenFader.FadeIn();

        // Small talk, then the coworker gets quieter while your thoughts start.
        yield return PlayClip(coworkerVoice, coworkerLine1);
        yield return PlayClip(internalVoice, playerReply);
        StartCoroutine(CoworkerLastLines());
        yield return new WaitForSeconds(lowerAfterSeconds);
        StartCoroutine(LowerCoworker());
        internalVoice.clip = thoughtsBFork;
        internalVoice.Play();

        // The fork glows until you pick it up (unless you already did).
        yield return new WaitForSeconds(forkDelaySecs);
        if (!forkPickedUp)
        {
            forkGlow.StartGlow();
            yield return new WaitUntil(() => forkPickedUp);
            forkGlow.StopGlow();
        }

        // More thoughts while the room turns to jelly.
        yield return new WaitWhile(() => PauseMenu.StillPlaying(internalVoice));
        StartCoroutine(TurnOnJelly());
        yield return PlayClip(internalVoice, thoughtsAFork);

        // The notebook glows; pick it up and read it until you close it.
        notebook.enabled = true;
        notebookGlow.StartGlow();
        yield return new WaitUntil(() => notebook.isSelected);
        notebookGlow.StopGlow();
        notebookUI.OpenNotebook();
        yield return new WaitUntil(() => !notebookCanvas.activeSelf);
        notebook.gameObject.SetActive(false);

        // Breathing exercise, the coworker says bye, and you can walk again.
        breathing.Begin();
        coworkerVoice.volume = coworkerNormalVolume;
        yield return PlayClip(coworkerVoice, coworkerBye);
        SetBodyMovement(true);
    }

    void ForkPickedUp(SelectEnterEventArgs args)
    {
        forkPickedUp = true;
    }

    IEnumerator CoworkerLastLines()
    {
        yield return PlayClip(coworkerVoice, coworkerLine2);
        yield return PlayClip(coworkerVoice, coworkerLine3);
    }

    IEnumerator LowerCoworker()
    {
        float startVolume = coworkerVoice.volume;
        for (float t = 0f; t < lowerFadeSeconds; t += Time.deltaTime)
        {
            coworkerVoice.volume = Mathf.Lerp(startVolume, loweredVolume, t / lowerFadeSeconds);
            yield return null;
        }
        coworkerVoice.volume = loweredVolume;
    }

    IEnumerator TurnOnJelly()
    {
        for (float t = 0f; t < jellyRampSeconds; t += Time.deltaTime)
        {
            jelly.weight = t / jellyRampSeconds;
            yield return null;
        }
        jelly.weight = 1f;
    }

    IEnumerator PlayClip(AudioSource source, AudioClip clip)
    {
        source.clip = clip;
        source.Play();
        yield return new WaitForSeconds(clip.length);
    }

    void SetBodyMovement(bool on)
    {
        foreach (Behaviour b in bodyMovement)
        {
            b.enabled = on;
        }
    }
}
