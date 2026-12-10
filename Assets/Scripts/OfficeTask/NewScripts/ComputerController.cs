using UnityEngine;
using UnityEngine.UI;

// Steps: On button - finish the desk puzzle rounds - click Send with the mouse.
public class ComputerController : MonoBehaviour
{
    [Header("Progress")]
    public SnapPuzzleManager puzzle;   // needs roundsForMouse rounds done before sending
    public GlowEffect doorGlow;        // glows after the email is sent

    [Header("Feedback objects")]
    public GameObject screen;
    public GameObject sentPopup;

    [Header("Optional - On button light")]
    public Renderer onLight;
    public Material lightOffMaterial;
    public Material lightOnMaterial;

    [Header("Optional - Send button colour")]
    public Graphic sendButtonImage;
    public Color lockedColor = Color.grey;
    public Color unlockedColor = Color.white;

    [Header("Sounds")]
    public AudioSource audioSource;
    public AudioClip clickSound;
    public AudioClip errorSound;       // optional
    public AudioClip sentSound;
    public AudioClip FinishSound;

    public float delay;

    bool poweredOn;
    bool sent;

    // read only from outside
    public bool PoweredOn => poweredOn;

    // true when the desk is organized enough
    bool CanSend => puzzle.RoundsCompleted >= puzzle.roundsForMouse;

    void Start()
    {
        SetLight(false);
        screen.SetActive(false);
        sentPopup.SetActive(false);
    }

    void Update()
    {
        // Send button shows if it is available
        if (sendButtonImage != null)
            sendButtonImage.color = CanSend ? unlockedColor : lockedColor;
    }

    // Step 1 - On button event
    public void OnPowerPressed()
    {
        if (poweredOn) return;

        poweredOn = true;
        SetLight(true);
        screen.SetActive(true);
        Play(clickSound);
    }

    // Wrong action - player pokes the screen instead of using the mouse
    public void OnScreenTouched()
    {
        Play(errorSound);
    }

    // Called by MouseCursor when the Send button is clicked
    public void SendEmail()
    {
        if (!poweredOn || sent) return;

        // wrong action: desk not organized enough yet
        if (!CanSend)
        {
            Play(errorSound);
            return;
        }

        sent = true;
        sentPopup.SetActive(true);
        Play(clickSound);
        Play(sentSound);
        if (doorGlow != null) doorGlow.StartGlow();
        
        
    }

    // Light on/off = swap the material
    void SetLight(bool on)
    {
        if (onLight != null)
            onLight.sharedMaterial = on ? lightOnMaterial : lightOffMaterial;
    }

    void Play(AudioClip clip)
    {
        if (clip != null) audioSource.PlayOneShot(clip);
    }
}