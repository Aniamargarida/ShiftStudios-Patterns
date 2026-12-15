using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

// The kinds of sound the player can turn up or down separately (the Audio page in the main and pause menu).
public enum AudioChannel { Music, Voice, Ambient, Effects }

// The player's volume settings: a master volume and one for each AudioChannel, saved between sessions.
// They turn the groups of the mixer in Resources/PatternsMixer up and down (Music, Voice, Ambient and Effects,
// under Master). So every AudioSource should play through one of those groups: set its Output in the Inspector,
// or put an AudioCategory on it. The master volume also sets the AudioListener volume, so sources without a group follow it too.
public static class PatternsAudio
{
    static AudioMixer mixer;

    // Runs by itself when the game starts.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Begin()
    {
        mixer = Resources.Load<AudioMixer>("PatternsMixer");
        Apply();
        SceneManager.sceneLoaded += (scene, mode) => Apply();   // the mixer sometimes ignores values set too early in a scene
    }

    public static AudioMixerGroup Group(AudioChannel channel)
    {
        if (mixer == null) mixer = Resources.Load<AudioMixer>("PatternsMixer");
        return mixer.FindMatchingGroups("Master/" + channel)[0];
    }

    // Volumes go from 0 to 1.
    public static float GetMaster()
    {
        return PlayerPrefs.GetFloat("Patterns.Volume.Master", 1f);
    }

    public static void SetMaster(float volume)
    {
        PlayerPrefs.SetFloat("Patterns.Volume.Master", Mathf.Clamp01(volume));
        Apply();
    }

    public static float Get(AudioChannel channel)
    {
        float start = channel == AudioChannel.Music ? 0.5f : 1f;   // the music starts at half, the rest at full
        return PlayerPrefs.GetFloat("Patterns.Volume." + channel, start);
    }

    public static void Set(AudioChannel channel, float volume)
    {
        PlayerPrefs.SetFloat("Patterns.Volume." + channel, Mathf.Clamp01(volume));
        Apply();
    }

    // Writes the settings to disk (when a menu closes; Unity also does it when the game quits).
    public static void Save()
    {
        PlayerPrefs.Save();
    }

    static void Apply()
    {
        AudioListener.volume = GetMaster();
        if (mixer == null) return;
        foreach (AudioChannel channel in System.Enum.GetValues(typeof(AudioChannel)))
            mixer.SetFloat(channel + "Volume", ToDecibels(Get(channel)));
    }

    // The mixer works in decibels: 1 = 0 dB, 0.5 = -6 dB, 0 = silent (-80 dB).
    static float ToDecibels(float volume)
    {
        if (volume <= 0.0001f) return -80f;
        return Mathf.Max(-80f, 20f * Mathf.Log10(volume));
    }
}
