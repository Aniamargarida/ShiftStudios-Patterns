using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

// Smooth changes over time, shared by all scenes. Use them inside a coroutine:
//     yield return Fade.Volume(voice, 0f, 2f);
//     StartCoroutine(Fade.Weight(postProcessing, 1f, 6f));
public static class Fade
{
    // Changes a sound's volume to target over seconds.
    public static IEnumerator Volume(AudioSource sound, float target, float seconds)
    {
        float start = sound.volume;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            sound.volume = Mathf.Lerp(start, target, t / seconds);
            yield return null;
        }
        sound.volume = target;
    }

    // Changes how strong a post-processing volume is (0 = off, 1 = full) over seconds.
    public static IEnumerator Weight(Volume volume, float target, float seconds)
    {
        float start = volume.weight;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            volume.weight = Mathf.Lerp(start, target, t / seconds);
            yield return null;
        }
        volume.weight = target;
    }
}
