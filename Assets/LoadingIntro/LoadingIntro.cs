using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;

// The second part of the loading screen. When the next scene has finished loading (the first part, LoadScreen),
// you stand on a dark blue floor in drifting colour blobs and hear a few sounds of the place you're going to.
// Then the scene switches on and fades in through the blobs.
// LoadScreen makes it from the prefab Resources/PatternsLoadingIntro and waits for PlaySounds before it switches.
public class LoadingIntro : MonoBehaviour
{
    [SerializeField] Renderer blobs;
    [SerializeField] Renderer floor;
    [SerializeField] AudioSource ambience;   // loops (Ambient volume)
    [SerializeField] AudioSource effects;    // one-off sounds (Effects volume)
    [SerializeField] float fadeSeconds = 2.5f;

    [Header("Bedroom")]
    [SerializeField] AudioClip birds;
    [SerializeField] AudioClip alarmClock;        // only the last 6 seconds of the alarm

    [Header("Office and eating area")]
    [SerializeField] AudioClip chatter;
    [SerializeField] AudioClip officeDoor;
    [SerializeField] float chatterBeforeDoor = 2f;
    [SerializeField] float chatterBehindDoor = 0.3f;   // volume once the door is shut

    [Header("Bathroom")]
    [SerializeField] AudioClip flush;
    [SerializeField] AudioClip stallDoor;
    [SerializeField] float flushBeforeDoor = 6f;

    [Header("Night")]
    [SerializeField] AudioClip rain;
    [SerializeField] float rainSeconds = 4f;

    float alpha;
    XROrigin rig;   // the player in the scene that's showing now (found again after a scene change)

    public static LoadingIntro Make()
    {
        LoadingIntro intro = Instantiate(Resources.Load<LoadingIntro>("PatternsLoadingIntro"));
        DontDestroyOnLoad(intro.gameObject);   // stays while the new scene fades in, then removes itself
        return intro;
    }

    void Awake()
    {
        ambience.outputAudioMixerGroup = PatternsAudio.Group(AudioChannel.Ambient);
        effects.outputAudioMixerGroup = PatternsAudio.Group(AudioChannel.Effects);
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    // The sounds for the scene that's coming. When this is done, LoadScreen switches the scene on.
    public IEnumerator PlaySounds(string nextScene)
    {
        HideLoadingScene();
        yield return Fade(0f, 1f, 1f);

        if (nextScene == "BedroomScene1")
        {
            Loop(birds, 1f);
            yield return PlayAndWait(alarmClock);
        }
        else if (nextScene == "OfficeScene" || nextScene == "EatingArea")
        {
            Loop(chatter, 1f);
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

    // The new scene is there: fade the blobs and the sounds away, then remove this.
    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == LoadScreen.LoadingSceneName) return;
        blobs.material.renderQueue = 4000;   // now on top of everything, so the new scene shows up through it
        floor.material.renderQueue = 4001;
        StartCoroutine(FadeAwayAndRemove());
    }

    IEnumerator FadeAwayAndRemove()
    {
        float startVolume = ambience.volume;
        for (float t = 0f; t < fadeSeconds; t += FrameTime())
        {
            alpha = 1f - t / fadeSeconds;
            ambience.volume = startVolume * alpha;
            effects.volume = alpha;
            yield return null;
        }
        Destroy(gameObject);
    }

    IEnumerator Fade(float from, float to, float seconds)
    {
        for (float t = 0f; t < seconds; t += FrameTime())
        {
            alpha = Mathf.Lerp(from, to, t / seconds);
            yield return null;
        }
        alpha = to;
    }

    void Update()
    {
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

    // The first part's visuals (everything in the loading scene except the player) go away; the blobs take over.
    void HideLoadingScene()
    {
        rig = FindAnyObjectByType<XROrigin>();
        foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (r.transform.IsChildOf(transform)) continue;
            if (rig != null && r.transform.IsChildOf(rig.transform)) continue;
            r.enabled = false;
        }
        foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            if (rig == null || !c.transform.IsChildOf(rig.transform)) c.enabled = false;
    }

    // The time since the last frame, but never more than 1/20 s: the first frame of a new scene can take a whole
    // second, and the fade would skip that part.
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
