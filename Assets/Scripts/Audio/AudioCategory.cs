using UnityEngine;

/// <summary>
/// Says what kind of sound an AudioSource plays (music, voice lines, ambient sounds or sound effects), so the player's
/// volume for it (Options > Audio, pause menu) applies. At start it routes the AudioSources on this object to that
/// group of the PatternsMixer. Setting a source's Output to the mixer group in the Inspector does the same thing;
/// this component is handy for sources made by scripts or in prefabs.
/// Scripts may keep changing the sources' volume (fades etc.): the player's setting is applied on top by the mixer.
/// </summary>
public class AudioCategory : MonoBehaviour
{
    [SerializeField] AudioChannel channel = AudioChannel.Effects;
    [Tooltip("Leave empty to use every AudioSource on this object.")]
    [SerializeField] AudioSource[] sources;

    public AudioChannel Channel => channel;

    void Awake()
    {
        if (sources == null || sources.Length == 0) sources = GetComponents<AudioSource>();
        var group = PatternsAudio.Group(channel);
        if (group == null) return;
        foreach (var source in sources)
            if (source != null) source.outputAudioMixerGroup = group;
    }
}
