using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// The CD player (from VR_Development_3-interactions, M3): power, lid, CD tray, the five buttons and the songs.
// The music plays in the headphones, so you only hear it while they're on your head.
// The player doesn't remember songs: each CD remembers its own song and time (see CD).
public class CDPlayer : MonoBehaviour
{
    [Header("Parts")]
    [SerializeField] Transform lid;
    [SerializeField] XRSocketInteractor discSlot;
    [SerializeField] Renderer powerLight;
    [SerializeField] Headphones headphones;
    [SerializeField] AudioSource music;
    [SerializeField] AudioSource lidSound;
    [SerializeField] AudioClip lidOpenSound;
    [SerializeField] AudioClip lidCloseSound;

    [Header("Tuning")]
    [SerializeField] float lidOpenAngle = 90f;
    [SerializeField] float lidDuration = 0.7f;
    [SerializeField] Color powerOnColor = Color.green;
    [SerializeField] float spinSpeed = 540f;
    [SerializeField] float spinAcceleration = 900f;
    [SerializeField] float volume = 0.5f;

    CD cd;
    bool powered, playing;
    bool playWhenClosed;
    bool songStarted;
    float lidAmount;
    float lidTarget;
    float spin;
    Color offColor;

    void Start()
    {
        offColor = powerLight.material.color;
        discSlot.selectEntered.AddListener(CDIn);
        discSlot.selectExited.AddListener(CDOut);
        ShowLid();
    }

    public void SetVolume(float value)
    {
        volume = value;
    }

    public float Volume()
    {
        return volume;
    }

    public void PressPower()
    {
        powered = !powered;
        if (powered)
        {
            powerLight.material.color = powerOnColor;
            if (cd == null) OpenLid();
        }
        else
        {
            powerLight.material.color = offColor;
            Stop();
        }
    }

    public void PressPlayPause()
    {
        if (!powered || cd == null) return;

        if (playing) Stop();
        else if (LidClosed()) Play();
        else
        {
            playWhenClosed = true;
            CloseLid();
        }
    }

    public void PressEject()
    {
        if (!powered) return;

        if (lidTarget == 1f) CloseLid();
        else
        {
            Stop();
            OpenLid();
        }
    }

    public void PressFastForward()
    {
        if (!powered || cd == null || !cd.HasSongs()) return;
        cd.NextSong();
        if (playing) PlaySong();
    }

    public void PressRewind()
    {
        if (!powered || cd == null || !cd.HasSongs()) return;
        cd.PreviousSong();
        if (playing) PlaySong();
    }

    public bool IsPlaying()
    {
        return playing;
    }

    void CDIn(SelectEnterEventArgs args)
    {
        cd = args.interactableObject.transform.GetComponent<CD>();
        CloseLid();
    }

    void CDOut(SelectExitEventArgs args)
    {
        Stop();
        cd = null;
    }

    void Play()
    {
        if (!powered || cd == null || !cd.HasSongs() || !LidClosed()) return;
        playing = true;
        PlaySong();
    }

    void PlaySong()
    {
        music.clip = cd.CurrentSong();
        music.Play();
        music.time = cd.time;
        songStarted = false;
    }

    void Stop()
    {
        playing = false;
        playWhenClosed = false;
        music.Stop();
    }

    void Update()
    {
        music.volume = headphones.worn ? volume : 0f;

        MoveLid();
        SpinCD();
        CheckSong();

        bool lidOpen = lidAmount >= 1f;
        discSlot.socketActive = cd != null || (powered && lidOpen);
        if (cd != null) cd.SetTakeable(lidOpen);
    }

    void OpenLid()
    {
        if (lidTarget == 1f) return;
        lidTarget = 1f;
        lidSound.clip = lidOpenSound;
        lidSound.Play();
    }

    void CloseLid()
    {
        if (lidTarget == 0f) return;
        lidTarget = 0f;
        lidSound.clip = lidCloseSound;
        lidSound.Play();
    }

    void MoveLid()
    {
        if (lidAmount == lidTarget) return;

        lidAmount = Mathf.MoveTowards(lidAmount, lidTarget, Time.deltaTime / lidDuration);
        ShowLid();
        if (LidClosed() && playWhenClosed)
        {
            playWhenClosed = false;
            Play();
        }
    }

    void ShowLid()
    {
        float t = Mathf.SmoothStep(0f, 1f, lidAmount);
        lid.localRotation = Quaternion.Euler(0f, lidOpenAngle * t, 0f);
    }

    bool LidClosed()
    {
        return lidAmount == 0f && lidTarget == 0f;
    }

    void SpinCD()
    {
        float wantedSpin = playing ? spinSpeed : 0f;
        spin = Mathf.MoveTowards(spin, wantedSpin, spinAcceleration * Time.deltaTime);
        discSlot.attachTransform.Rotate(Vector3.up, spin * Time.deltaTime, Space.World);
    }

    // While a song plays, the CD remembers how far along it is. When the song ends, the next one starts
    // (after the last song it stops). Songs take a moment to start, so it waits until the song has really started.
    void CheckSong()
    {
        if (!playing) return;
        if (PauseMenu.paused) return;   // while paused Unity says the song isn't playing, but it isn't over

        if (music.isPlaying)
        {
            songStarted = true;
            cd.time = music.time;
            return;
        }
        if (!songStarted) return;

        bool wasLast = cd.OnLastSong();
        cd.NextSong();
        if (wasLast) Stop();
        else PlaySong();
    }
}
