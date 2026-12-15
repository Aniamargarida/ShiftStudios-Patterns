using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;

// The loading screen's blob room: grainy colour blobs drifting around you and a dark blue floor under your feet.
// Switching scenes makes the game freeze for a moment, so the blobs are always in front of you when that happens:
//  1. LoadScreen.Load calls Cover: the blobs fade in over the old scene, and only then the loading scene opens.
//  2. In the loading scene the loading bar and the tips show inside the blob room while the next scene loads.
//     The next scene switches on while the bar is still up.
//  3. The blobs cover the new scene (held still: time and sound stopped) while you hear a few sounds of the place
//     (PlaySounds). Then they wait until it runs smoothly, and fade away.
// The looping sound (birds, chatter) keeps playing quietly in the new scene, until the next loading screen.
public class LoadingIntro : MonoBehaviour
{
    [SerializeField] Renderer blobs;
    [SerializeField] Renderer floor;
    [SerializeField] AudioSource ambience;   // loops (Ambient volume)
    [SerializeField] AudioSource effects;    // one-off sounds (Effects volume)
    [SerializeField] float coverSeconds = 0.8f;   // fading in over the old scene
    [SerializeField] float fadeSeconds = 2.5f;    // fading away in the new scene

    [Header("Bedroom")]
    [SerializeField] AudioClip birds;
    [SerializeField] AudioClip alarmClock;        // only the last 6 seconds of the alarm
    [SerializeField] float birdsInBackground = 0.35f;

    [Header("Office and eating area")]
    [SerializeField] AudioClip chatter;
    [SerializeField] AudioClip officeDoor;
    [SerializeField] float chatterBeforeDoor = 2f;
    [SerializeField] float chatterBehindDoor = 0.3f;   // volume once the door is shut, and in the background after

    [Header("Bathroom")]
    [SerializeField] AudioClip flush;
    [SerializeField] AudioClip stallDoor;
    [SerializeField] float flushBeforeDoor = 6f;

    [Header("Night")]
    [SerializeField] AudioClip rain;              // the final scene has its own rain, so this one fades away
    [SerializeField] float rainSeconds = 4f;

    static LoadingIntro current;   // the blob room that's showing now (or playing in the background)

    float alpha;
    float backgroundVolume;   // the volume the loop keeps playing at in the new scene (0 = stop)
    XROrigin rig;             // the player in the scene that's showing now (found again after a scene change)
    string soundsFor;         // the scene whose sounds play once it has switched on (null = none)

    // Fades the blobs in over the old scene, then opens sceneToOpen (normally the loading scene).
    public static void Cover(string sceneToOpen)
    {
        LoadingIntro old = current;
        current = Instantiate(Resources.Load<LoadingIntro>("PatternsLoadingIntro"));
        DontDestroyOnLoad(current.gameObject);   // it stays through all the scene changes
        current.StartCoroutine(current.CoverAndOpen(old, sceneToOpen));
    }

    // For the end credits: only the blobs fade in over the closed eyes (no floor, no sounds, no scene change).
    public static void ShowBlobsOnly(float seconds)
    {
        LoadingIntro room = Instantiate(Resources.Load<LoadingIntro>("PatternsLoadingIntro"));
        room.floor.enabled = false;
        room.DrawOnTop(true);
        room.StartCoroutine(room.FadeIn(seconds));
    }

    IEnumerator FadeIn(float seconds)
    {
        for (float t = 0f; t < seconds; t += FrameTime())
        {
            alpha = t / seconds;
            yield return null;
        }
        alpha = 1f;
    }

    // The blob room that's showing now (LoadScreen asks it to play the sounds).
    public static LoadingIntro Current()
    {
        return current;
    }

    void Awake()
    {
        ambience.outputAudioMixerGroup = PatternsAudio.Group(AudioChannel.Ambient);
        effects.outputAudioMixerGroup = PatternsAudio.Group(AudioChannel.Effects);
        ambience.ignoreListenerPause = true;   // keeps playing while the new scene is held still
        effects.ignoreListenerPause = true;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (soundsFor != null) HoldScene(false);   // never leave the game stopped
        if (current == this) current = null;
    }

    IEnumerator CoverAndOpen(LoadingIntro old, string sceneToOpen)
    {
        DrawOnTop(true);
        float oldVolume = old != null ? old.ambience.volume : 0f;
        for (float t = 0f; t < coverSeconds; t += FrameTime())
        {
            alpha = t / coverSeconds;
            if (old != null) old.ambience.volume = oldVolume * (1f - alpha);   // the last scene's background sound goes
            yield return null;
        }
        alpha = 1f;
        if (old != null) Destroy(old.gameObject);

        yield return null;   // one more frame, so the headset really shows the blobs before the game freezes
        SceneManager.LoadScene(sceneToOpen);
    }

    // LoadScreen calls this just before the next scene switches on.
    public void PlaySoundsAfterSwitch(string nextScene)
    {
        soundsFor = nextScene;
    }

    // The sounds for the scene that just switched on (behind the blobs).
    IEnumerator PlaySounds(string nextScene)
    {
        if (nextScene == "BedroomScene1")
        {
            Loop(birds, 1f);
            backgroundVolume = birdsInBackground;
            yield return PlayAndWait(alarmClock);
        }
        else if (nextScene == "OfficeScene" || nextScene == "EatingArea")
        {
            Loop(chatter, 1f);
            backgroundVolume = chatterBehindDoor;
            yield return new WaitForSecondsRealtime(chatterBeforeDoor);
            effects.PlayOneShot(officeDoor);
            yield return new WaitForSecondsRealtime(0.15f);   // the moment the door hits the frame
            ambience.volume = chatterBehindDoor;
            yield return new WaitForSecondsRealtime(officeDoor.length);
        }
        else if (nextScene == "BathroomScene")
        {
            effects.PlayOneShot(flush);
            yield return new WaitForSecondsRealtime(flushBeforeDoor);
            effects.PlayOneShot(stallDoor);
            yield return new WaitForSecondsRealtime(stallDoor.length);
        }
        else if (nextScene == "FinalScene")
        {
            Loop(rain, 1f);
            yield return new WaitForSecondsRealtime(rainSeconds);
        }
        else
        {
            yield return new WaitForSecondsRealtime(1f);   // no sounds for this scene
        }
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == LoadScreen.LoadingSceneName)
        {
            // The loading scene: the blob room replaces its room, and the loading bar shows inside it.
            DrawOnTop(false);
            HideLoadingRoom();
        }
        else
        {
            // The new scene: cover it while its sounds play, then until it runs smoothly, then fade away.
            DrawOnTop(true);
            StartCoroutine(RevealNewScene());
        }
    }

    IEnumerator RevealNewScene()
    {
        if (soundsFor != null)
        {
            HoldScene(true);   // nothing in the new scene starts before you can see it
            yield return PlaySounds(soundsFor);
            HoldScene(false);
            soundsFor = null;
        }
        yield return FadeAwayWhenSmooth();
    }

    // Stops (or restarts) time and all sounds except the blob room's own.
    void HoldScene(bool hold)
    {
        Time.timeScale = hold ? 0f : 1f;
        AudioListener.pause = hold;
    }

    IEnumerator FadeAwayWhenSmooth()
    {
        // The first frames of a new scene are slow, because everything in it is starting up.
        // Wait for 10 quick frames in a row (but never longer than 4 seconds).
        int quickFrames = 0;
        float waited = 0f;
        while (quickFrames < 10 && waited < 4f)
        {
            yield return null;
            waited += Time.unscaledDeltaTime;
            if (Time.unscaledDeltaTime < 1f / 30f) quickFrames++;
            else quickFrames = 0;
        }

        LoadScreen.Finished();   // doors and the pause menu work again
        float startVolume = ambience.volume;
        for (float t = 0f; t < fadeSeconds; t += FrameTime())
        {
            alpha = 1f - t / fadeSeconds;
            ambience.volume = Mathf.Lerp(backgroundVolume, startVolume, alpha);
            yield return null;
        }
        alpha = 0f;

        if (backgroundVolume <= 0f)
        {
            Destroy(gameObject);
            yield break;
        }
        // Only the sound stays, quietly, in the background of the new scene.
        ambience.volume = backgroundVolume;
        blobs.enabled = false;
        floor.enabled = false;
    }

    void Update()
    {
        if (!blobs.enabled) return;   // only playing the background sound now

        // Around the player's head, with the floor at the rig's feet.
        Camera eyes = Camera.main;
        if (rig == null) rig = FindAnyObjectByType<XROrigin>();
        if (eyes != null)
        {
            blobs.transform.position = eyes.transform.position;
            float feet = rig != null ? rig.transform.position.y : eyes.transform.position.y - 1.6f;
            floor.transform.position = new Vector3(eyes.transform.position.x, feet + 0.01f, eyes.transform.position.z);
        }

        blobs.material.SetFloat("_T", Time.unscaledTime);
        blobs.material.SetFloat("_Alpha", alpha);
        floor.material.SetFloat("_T", Time.unscaledTime);
        floor.material.SetFloat("_Alpha", alpha);
    }

    // On top of everything (covering a scene), or behind the transparent things (so the loading bar shows).
    // The sorting order counts before the render queue: the hands' pointing rays use 30005, so the blobs go higher.
    void DrawOnTop(bool onTop)
    {
        blobs.material.renderQueue = onTop ? 4000 : 2998;
        floor.material.renderQueue = onTop ? 4001 : 2999;
        blobs.sortingOrder = onTop ? 32000 : 0;
        floor.sortingOrder = onTop ? 32001 : 0;
    }

    // The loading scene's room (everything except the player and the loading bar) goes away.
    void HideLoadingRoom()
    {
        rig = FindAnyObjectByType<XROrigin>();
        foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (r.transform.IsChildOf(transform)) continue;
            if (rig != null && r.transform.IsChildOf(rig.transform)) continue;
            r.enabled = false;
        }
    }

    // The time since the last frame, but never more than 1/20 s, so a frozen frame doesn't skip part of a fade.
    float FrameTime()
    {
        return Mathf.Min(Time.unscaledDeltaTime, 0.05f);
    }

    void Loop(AudioClip clip, float volume)
    {
        ambience.clip = clip;
        ambience.volume = volume;
        ambience.loop = true;
        ambience.Play();
    }

    IEnumerator PlayAndWait(AudioClip clip)
    {
        effects.PlayOneShot(clip);
        yield return new WaitForSecondsRealtime(clip.length);
    }
}
