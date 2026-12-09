using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Put this on an object with a collider (trigger is fine).
/// When the player's head looks at it, it plays several audios and fades in a post-processing volume.
/// </summary>
[RequireComponent(typeof(Collider))]
public class GazeTrigger : MonoBehaviour
{
    [System.Serializable]
    public class AudioEntry
    {
        public AudioSource source;
        [Tooltip("Seconds to wait after the gaze starts before this audio plays.")]
        public float delay;
    }

    [Header("Gaze")]
    [SerializeField] float maxDistance = 30f;
    [SerializeField] bool triggerOnlyOnce = false;

    [Header("Audio")]
    [SerializeField] AudioEntry[] audios;
    [SerializeField] bool stopAudioWhenLookingAway = false;
    public float audioFadeOutTime = 5f;

    [Header("Post processing")]
    [Tooltip("A Volume (Global) whose Weight goes from 0 to 1 while looking.")]
    [SerializeField] Volume postProcessVolume;
    [SerializeField] float fadeInTime = 1f;
    [SerializeField] float fadeOutTime = 1f;

    Collider zone;
    Coroutine fadeRoutine;
    readonly List<Coroutine> audioRoutines = new();
    bool hasTriggered;
    bool isLooking;
    bool released;   // true after the notebook is touched or the puzzle is done

    // Lets the effect and audio start fading out
    public void FadeAway()
    {
        released = true;
    }

    void Awake()
    {
        zone = GetComponent<Collider>();
        if (postProcessVolume != null) postProcessVolume.weight = 0f;
    }

    void Update()
    {
        Camera head = Camera.main;
        if (head == null) return;

        // Is the centre of the view pointing at this collider?
        Ray ray = new Ray(head.transform.position, head.transform.forward);
        bool looking = zone.Raycast(ray, out _, maxDistance);

        if (looking == isLooking) return;
        isLooking = looking;

        if (looking) OnLookStarted();
        else OnLookEnded();
    }

    void OnLookStarted()
    {
        if (triggerOnlyOnce && hasTriggered) return;
        hasTriggered = true;
        Debug.Log("Looking at " + name);

        // Audio
        foreach (var entry in audios)
        {
            if (entry.source == null) continue;
            audioRoutines.Add(StartCoroutine(PlayAfterDelay(entry)));
        }

        // Post processing
        if (postProcessVolume != null)
        {
            if (fadeRoutine != null) StopCoroutine(fadeRoutine);
            fadeRoutine = StartCoroutine(FadeInHoldOut());
        }
    }

    void OnLookEnded()
    {
        if (!stopAudioWhenLookingAway) return;

        foreach (var r in audioRoutines) if (r != null) StopCoroutine(r);
        audioRoutines.Clear();
        foreach (var entry in audios)
            if (entry.source != null) entry.source.Stop();
    }

    IEnumerator PlayAfterDelay(AudioEntry entry)
    {
        if (entry.delay > 0f) yield return new WaitForSeconds(entry.delay);

        entry.source.volume = 1f;
        entry.source.Play();

        yield return new WaitUntil(() => released);
        yield return FadeAudio(entry.source, 0f, audioFadeOutTime);
    }

    IEnumerator FadeAudio(AudioSource source, float target, float duration)
    {
        float start = source.volume;
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            source.volume = Mathf.Lerp(start, target, t / duration);
            yield return null;
        }
        source.volume = target;
    }

    IEnumerator FadeInHoldOut()
    {
        yield return FadeVolume(1f, fadeInTime);
        yield return new WaitUntil(() => released);
        yield return FadeVolume(0f, fadeOutTime);
    }

    IEnumerator FadeVolume(float target, float duration)
    {
        float start = postProcessVolume.weight;
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            postProcessVolume.weight = Mathf.Lerp(start, target, t / duration);
            yield return null;
        }
        postProcessVolume.weight = target;
    }
}