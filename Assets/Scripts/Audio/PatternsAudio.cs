using System;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

/// <summary>The kinds of sound the player can turn up or down separately (Options > Audio, and the pause menu).</summary>
public enum AudioChannel { Music, Voice, Ambient, Effects }

/// <summary>
/// The player's volume settings: a master volume plus one per <see cref="AudioChannel"/>, saved between sessions.
/// They drive the mixer in Resources/PatternsMixer (groups Music, Voice, Ambient, Effects under Master).
/// Every AudioSource should play through one of those groups: set its Output in the Inspector, or add an
/// <see cref="AudioCategory"/> to it. Scripts can keep fading their sources' own volume; the mixer applies the
/// player's setting on top. The master volume also sets AudioListener.volume, so sources without a group still follow it.
/// </summary>
public static class PatternsAudio
{
    const string Prefix = "Patterns.Volume.";
    const string MixerResource = "PatternsMixer";
    public const float DefaultVolume = 1f;

    /// <summary>Fired when any volume changes.</summary>
    public static event Action Changed;

    static AudioMixer mixer;
    static bool loaded;

    /// <summary>The game's mixer (Resources/PatternsMixer).</summary>
    public static AudioMixer Mixer
    {
        get
        {
            if (!loaded)
            {
                loaded = true;
                mixer = Resources.Load<AudioMixer>(MixerResource);
                if (mixer == null) Debug.LogWarning("[PatternsAudio] Resources/" + MixerResource + " is missing; only the master volume works.");
            }
            return mixer;
        }
    }

    /// <summary>The mixer group for one kind of sound (null if the mixer is missing).</summary>
    public static AudioMixerGroup Group(AudioChannel channel)
    {
        var m = Mixer;
        if (m == null) return null;
        var groups = m.FindMatchingGroups("Master/" + channel);
        return groups.Length > 0 ? groups[0] : null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void ApplyOnStart()
    {
        ApplyAll();
        // Setting mixer values too early in a scene's life is sometimes ignored, so apply again on every scene load.
        SceneManager.sceneLoaded += (scene, mode) => ApplyAll();
    }

    /// <summary>Volume of everything, 0..1.</summary>
    public static float Master
    {
        get => PlayerPrefs.GetFloat(Prefix + "Master", DefaultVolume);
        set
        {
            PlayerPrefs.SetFloat(Prefix + "Master", Mathf.Clamp01(value));
            ApplyAll();
            Changed?.Invoke();
        }
    }

    /// <summary>Volume of one kind of sound, 0..1 (on top of the master volume).</summary>
    public static float Get(AudioChannel channel) => PlayerPrefs.GetFloat(Prefix + channel, DefaultVolume);

    public static void Set(AudioChannel channel, float value)
    {
        PlayerPrefs.SetFloat(Prefix + channel, Mathf.Clamp01(value));
        ApplyAll();
        Changed?.Invoke();
    }

    /// <summary>Writes the settings to disk (done when a menu closes; PlayerPrefs also saves on quit).</summary>
    public static void Save() => PlayerPrefs.Save();

    static void ApplyAll()
    {
        AudioListener.volume = Master;
        var m = Mixer;
        if (m == null) return;
        foreach (AudioChannel channel in Enum.GetValues(typeof(AudioChannel)))
            m.SetFloat(channel + "Volume", ToDecibels(Get(channel)));
    }

    // Slider value (0..1) to mixer decibels: 1 = 0 dB, 0.5 = -6 dB, 0 = silent.
    static float ToDecibels(float volume) => volume <= 0.0001f ? -80f : Mathf.Max(-80f, 20f * Mathf.Log10(volume));
}
