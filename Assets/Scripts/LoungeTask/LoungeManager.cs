using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// The eating area, step by step: the coworker invites you, you sit on the glowing chair, you talk,
// the room turns to jelly, you pick up the glowing fork (it falls out of your hand), you read the notebook,
// then you breathe.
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
    public AudioClip thoughtsAFork;    // thoughts after the fork (play right after thoughtsBFork, fork or not)
    public AudioClip coworkerBye;

    [Header("Chair/Seating")]
    public XRBaseInteractable chair;
    public GlowEffect chairGlow;
    public SeatAligner seatAligner;
    public ScreenFader screenFader;

    [Header("Fork")]
    public XRBaseInteractable fork;
    public GlowEffect forkGlow;
    public float forkDelaySecs = 5f;   // seconds into the thoughts before the fork glows (if you haven't picked it up yet)
    public Transform heldFork;         // the fork that sits in your hand once you've picked it up
    public AudioClip forkClink;
    public float forkClinkDelay = 0.1f;
    public float forkDropAfterSecs = 0f;   // seconds into the next thoughts before the fork falls out of your hand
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
        yield return screenFader.FadeIn();

        // Small talk, then the coworker gets quieter while your thoughts start.
        yield return PlayClip(coworkerVoice, coworkerLine1);
        yield return PlayClip(internalVoice, playerReply);
        StartCoroutine(CoworkerLastLines());
        yield return new WaitForSeconds(lowerAfterSeconds);
        StartCoroutine(Fade.Volume(coworkerVoice, loweredVolume, lowerFadeSeconds));
        internalVoice.clip = thoughtsBFork;
        internalVoice.Play();
        // The room slowly turns to jelly while your thoughts start.
        StartCoroutine(Fade.Weight(jelly, 1f, jellyRampSeconds));

        // The fork runs on the side: the thoughts never wait for it, so the scene can't get stuck if grabbing fails.
        thoughtsAStartTime = -1f;
        Coroutine forkPart = StartCoroutine(ForkPart());

        // More thoughts right after the first ones, whether you picked up the fork or not.
        yield return new WaitWhile(() => GameHold.StillPlaying(internalVoice));
        thoughtsAStartTime = Time.time;
        yield return PlayClip(internalVoice, thoughtsAFork);

        // Never picked up the fork: stop waiting for it.
        if (!forkPickedUp)
        {
            StopCoroutine(forkPart);
            forkGlow.StopGlow();
        }

        // The notebook glows; pick it up and read it until you close it.
        notebook.enabled = true;
        notebookGlow.StartGlow();
        yield return new WaitUntil(() => notebook.isSelected);
        notebookGlow.StopGlow();
        notebookUI.OpenNotebook();
        yield return new WaitUntil(() => !notebookCanvas.activeSelf);
        notebook.gameObject.SetActive(false);

        // Breathing exercise, then the coworker says bye and you can walk again.
        yield return breathing.Run();
        coworkerVoice.volume = coworkerNormalVolume;
        yield return PlayClip(coworkerVoice, coworkerBye);
        SetBodyMovement(true);
    }

    IEnumerator CoworkerLastLines()
    {
        yield return PlayClip(coworkerVoice, coworkerLine2);
        yield return PlayClip(coworkerVoice, coworkerLine3);
    }

    float thoughtsAStartTime = -1f;   // when the "after the fork" thoughts started (-1 = not yet)
    bool forkPickedUp;

    // The fork glows until you pick it up (you can also pick it up before it glows). Once picked up it sits in
    // your hand, and falls out a little into the second thoughts (or a moment after grabbing, if that was later).
    IEnumerator ForkPart()
    {
        yield return new WaitForSeconds(forkDelaySecs);
        if (!fork.isSelected)
        {
            forkGlow.StartGlow();
            yield return new WaitUntil(() => fork.isSelected);
            forkGlow.StopGlow();
        }
        forkPickedUp = true;
        yield return new WaitForSeconds(0.3f);
        if (!fork.isSelected) yield break;   // let go again straight away: it just stays on the table

        PutForkInHand();
        float heldSince = Time.time;
        yield return new WaitUntil(() => thoughtsAStartTime >= 0f
                                         && Time.time >= thoughtsAStartTime + forkDropAfterSecs
                                         && Time.time >= heldSince + 1f);
        StartCoroutine(DropFork());
    }

    // Swaps the grabbed fork for the one that stays in your hand.
    void PutForkInHand()
    {
        Transform hand = fork.firstInteractorSelecting.transform;
        heldFork.SetPositionAndRotation(fork.transform.position, fork.transform.rotation);
        heldFork.SetParent(hand, true);
        heldFork.gameObject.SetActive(true);
        fork.gameObject.SetActive(false);
    }

    // The fork falls out of your hand onto the table, with a clink.
    IEnumerator DropFork()
    {
        fork.enabled = false;
        fork.transform.SetPositionAndRotation(heldFork.position, heldFork.rotation);
        heldFork.gameObject.SetActive(false);
        fork.gameObject.SetActive(true);

        Rigidbody body = fork.GetComponent<Rigidbody>();
        body.isKinematic = false;
        body.useGravity = true;
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;

        yield return new WaitForSeconds(forkClinkDelay);
        if (forkClink != null) AudioSource.PlayClipAtPoint(forkClink, fork.transform.position);

        // You can pick it up again once it has landed.
        yield return new WaitForSeconds(Mathf.Max(0f, 1.5f - forkClinkDelay));
        fork.enabled = true;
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
