using UnityEngine;

/// <summary>
/// Put this next to an AudioSource (or several) to say what kind of sound it is: music, voice lines or ambient noise.
/// The player's volume for that kind (Options > Audio in the main menu) is then applied on top of the volume set on
/// the source. The source's own volume is read once at start; if a script fades the source, fade
/// <see cref="BaseVolume"/> instead so the setting stays applied.
/// </summary>
public class AudioCategory : MonoBehaviour
{
    [SerializeField] AudioChannel channel = AudioChannel.Ambient;
    [Tooltip("Leave empty to use every AudioSource on this object.")]
    [SerializeField] AudioSource[] sources;

    float[] baseVolumes;
    float scale = 1f;

    public AudioChannel Channel => channel;

    /// <summary>The volume before the player's setting (0..1). Setting it changes all sources on this object.</summary>
    public float BaseVolume
    {
        get => scale;
        set { scale = Mathf.Clamp01(value); Apply(); }
    }

    void Awake()
    {
        if (sources == null || sources.Length == 0) sources = GetComponents<AudioSource>();
        baseVolumes = new float[sources.Length];
        for (int i = 0; i < sources.Length; i++) baseVolumes[i] = sources[i] != null ? sources[i].volume : 1f;
    }

    void OnEnable()
    {
        PatternsAudio.Changed += Apply;
        Apply();
    }

    void OnDisable() => PatternsAudio.Changed -= Apply;

    void Apply()
    {
        if (baseVolumes == null) return;
        float volume = PatternsAudio.Get(channel) * scale;
        for (int i = 0; i < sources.Length; i++)
            if (sources[i] != null) sources[i].volume = baseVolumes[i] * volume;
    }
}
