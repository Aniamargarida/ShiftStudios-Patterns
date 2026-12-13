using System;
using UnityEngine;

/// <summary>The kinds of sound the player can turn up or down separately in the menu's Audio page.</summary>
public enum AudioChannel { Music, Voice, Ambient }

/// <summary>
/// The player's volume settings (Audio page of the main menu): a master volume for everything, plus one per
/// <see cref="AudioChannel"/>. Saved between sessions. The master volume is applied right away to every scene; the
/// channel volumes are applied by <see cref="AudioCategory"/> components on the audio sources.
/// </summary>
public static class PatternsAudio
{
    const string Prefix = "Patterns.Volume.";
    public const float DefaultVolume = 1f;

    /// <summary>Fired when any volume changes.</summary>
    public static event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void ApplyOnStart() => AudioListener.volume = Master;

    /// <summary>Volume of everything, 0..1.</summary>
    public static float Master
    {
        get => PlayerPrefs.GetFloat(Prefix + "Master", DefaultVolume);
        set
        {
            PlayerPrefs.SetFloat(Prefix + "Master", Mathf.Clamp01(value));
            AudioListener.volume = Master;
            Changed?.Invoke();
        }
    }

    /// <summary>Volume of one kind of sound, 0..1 (on top of the master volume).</summary>
    public static float Get(AudioChannel channel) => PlayerPrefs.GetFloat(Prefix + channel, DefaultVolume);

    public static void Set(AudioChannel channel, float value)
    {
        PlayerPrefs.SetFloat(Prefix + channel, Mathf.Clamp01(value));
        Changed?.Invoke();
    }

    /// <summary>Writes the settings to disk (done when the menu closes; PlayerPrefs also saves on quit).</summary>
    public static void Save() => PlayerPrefs.Save();
}
