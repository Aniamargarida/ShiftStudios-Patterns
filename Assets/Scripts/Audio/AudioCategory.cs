using UnityEngine;

// Says what kind of sound the AudioSources on this object play, so the player's volume for it works
// (see PatternsAudio). It sends them through that group of the mixer. Setting a source's Output in the
// Inspector does the same; this is handy for sources in prefabs or made by scripts.
public class AudioCategory : MonoBehaviour
{
    [SerializeField] AudioChannel channel = AudioChannel.Effects;
    [SerializeField] AudioSource[] sources;   // empty = every AudioSource on this object

    void Awake()
    {
        if (sources.Length == 0) sources = GetComponents<AudioSource>();
        foreach (AudioSource source in sources) source.outputAudioMixerGroup = PatternsAudio.Group(channel);
    }
}
