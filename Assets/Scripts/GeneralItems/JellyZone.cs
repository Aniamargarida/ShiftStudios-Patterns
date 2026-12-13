using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;

/// <summary>
/// An area of "jelly": walking into it makes you heavy and slow, the view turns reddish, rings of red zigzag spikes
/// close in around your view (more of them the longer you stay in; they thump with a heartbeat) and dark red particles
/// drift around your head.
/// It all fades in and out smoothly.
///  - Needs a Collider (any shape, trigger or not) for the area.
///  - The spiky vignette is a <see cref="SpikeVignette"/> on the camera; the reddish colour grading comes from the
///    Volume on the "Jelly Volume" child (its own Vignette is switched off, and by default its colour fringes and
///    grain too, so the spikes stay one flat colour).
///  - "Head Particles" follow your view while you're inside; "Zone Particles" float in the area all the time.
/// The player is found by position (head and body inside the area), so no tags or rigidbodies are needed.
/// </summary>
[RequireComponent(typeof(Collider))]
public class JellyZone : MonoBehaviour
{
    [Header("Slowing down")]
    [Tooltip("The move provider to slow down. Empty = the first one in the scene.")]
    [SerializeField] ContinuousMoveProvider moveProvider;
    [Tooltip("Walking speed inside the jelly, as a fraction of the normal speed.")]
    [SerializeField, Range(0.01f, 1f)] float speedMultiplier = 0.15f;

    [Header("Fading")]
    [Tooltip("Seconds for the effect to build up after you walk in.")]
    [SerializeField, Min(0.01f)] float fadeInTime = 1.2f;
    [Tooltip("Seconds for it to wear off after you walk out.")]
    [SerializeField, Min(0.01f)] float fadeOutTime = 0.8f;

    [Header("Spiky vignette (annoyance)")]
    [Tooltip("Material with the ShiftStudio/SpikeVignette shader.")]
    [SerializeField] Material spikeVignetteMaterial;
    [Tooltip("Seconds inside the jelly for the annoyance to go from nothing to full (tiny spikes to a big, closed-in vignette).")]
    [SerializeField, Min(0.1f)] float annoyanceBuildUpTime = 6f;
    [Tooltip("Seconds for the annoyance to drain away after walking out.")]
    [SerializeField, Min(0.1f)] float annoyanceDrainTime = 2f;
    [Tooltip("Annoyance the moment you step in, so a few small spikes show straight away.")]
    [SerializeField, Range(0f, 1f)] float startingAnnoyance = 0.1f;

    [Header("Colour grading and heartbeat")]
    [Tooltip("Global volume (on the Jelly Volume child) whose weight follows the effect.")]
    [SerializeField] Volume jellyVolume;
    [Tooltip("How strongly each heartbeat shows (spikes jump, colours fringe).")]
    [SerializeField, Range(0f, 0.5f)] float heartbeatStrength = 0.15f;
    [SerializeField, Range(30f, 160f)] float heartbeatBpm = 72f;
    [Tooltip("Keep the volume's colour fringes (chromatic aberration) and film grain. Off keeps the spikes one flat colour.")]
    [SerializeField] bool keepFringesAndGrain = false;
    [Tooltip("Turns on post-processing on the camera (the XR rig ships with it off, which hides the vignette).")]
    [SerializeField] bool enableCameraPostProcessing = true;

    [Header("Particles")]
    [Tooltip("Particles that drift around your head while you're inside. Moved onto the camera at start.")]
    [SerializeField] ParticleSystem headParticles;
    [Tooltip("Head particles per second at full effect.")]
    [SerializeField, Min(0f)] float headParticleRate = 30f;
    [Tooltip("Goo particles floating in the area all the time. Stretched to fill the Box Collider at start.")]
    [SerializeField] ParticleSystem zoneParticles;
    [Tooltip("Zone particles per second for each cubic metre of jelly.")]
    [SerializeField, Min(0f)] float zoneParticlesPerCubicMetre = 4f;

    [Header("Events")]
    public UnityEvent onPlayerEntered = new UnityEvent();
    public UnityEvent onPlayerExited = new UnityEvent();

    /// <summary>True while the player's head or body is in the jelly.</summary>
    public bool IsPlayerInside { get; private set; }
    /// <summary>0 to 1: how strong the effect is right now (fades in and out).</summary>
    public float Strength { get; private set; }
    /// <summary>0 to 1: how annoyed the player is; grows while inside, drains outside. Drives the spiky vignette.</summary>
    public float Annoyance { get; private set; }

    SpikeVignette spikeVignette;

    Collider area;
    Camera head;
    Transform rig;
    float baseSpeed = -1f;
    Vignette vignette;
    ChromaticAberration chromatic;
    float chromaticBase;

    void Awake()
    {
        area = GetComponent<Collider>();
        if (jellyVolume != null)
        {
            jellyVolume.weight = 0f;
            var profile = jellyVolume.profile;   // runtime copy, so the asset isn't changed while playing
            // The spiky vignette replaces the volume's own (round) vignette.
            if (profile.TryGet(out vignette)) vignette.active = false;
            profile.TryGet(out chromatic);
            if (chromatic != null) chromaticBase = chromatic.intensity.value;
            if (!keepFringesAndGrain)
            {
                if (chromatic != null) chromatic.active = false;
                if (profile.TryGet(out FilmGrain grain)) grain.active = false;
                chromatic = null;
            }
        }
        FitZoneParticles();
    }

    // Rigs can carry a switched-off move provider next to the one in use, so prefer the one that's running.
    static ContinuousMoveProvider FindActiveMoveProvider()
    {
        foreach (var provider in FindObjectsByType<ContinuousMoveProvider>(FindObjectsSortMode.None))
            if (provider.isActiveAndEnabled) return provider;
        return null;
    }

    // Makes the zone particles fill the box, however big it's made in the scene.
    void FitZoneParticles()
    {
        if (zoneParticles == null || !(area is BoxCollider box)) return;
        zoneParticles.transform.localPosition = Vector3.zero;
        zoneParticles.transform.localRotation = Quaternion.identity;
        var shape = zoneParticles.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.position = box.center;
        shape.scale = box.size;
        Vector3 worldSize = Vector3.Scale(box.size, transform.lossyScale);
        float cubicMetres = Mathf.Abs(worldSize.x * worldSize.y * worldSize.z);
        SetRate(zoneParticles, Mathf.Clamp(cubicMetres * zoneParticlesPerCubicMetre, 2f, 200f));
    }

    void Start()
    {
        head = Camera.main;
        if (head == null)
        {
            Debug.LogWarning("[JellyZone] No Main Camera found.", this);
            enabled = false;
            return;
        }
        var origin = head.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>();
        rig = origin != null ? origin.transform : null;

        if (enableCameraPostProcessing)
        {
            var data = head.GetUniversalAdditionalCameraData();
            if (data != null) data.renderPostProcessing = true;
        }

        if (moveProvider == null || !moveProvider.isActiveAndEnabled) moveProvider = FindActiveMoveProvider() ?? moveProvider;
        if (spikeVignetteMaterial != null) spikeVignette = SpikeVignette.For(head, spikeVignetteMaterial);

        if (headParticles != null)
        {
            headParticles.transform.SetParent(head.transform, false);
            headParticles.transform.localPosition = Vector3.zero;
            headParticles.transform.localRotation = Quaternion.identity;
            SetRate(headParticles, 0f);
            headParticles.Play();
        }
    }

    void Update()
    {
        bool inside = PlayerIsInside();
        if (inside != IsPlayerInside)
        {
            IsPlayerInside = inside;
            if (inside) onPlayerEntered.Invoke();
            else onPlayerExited.Invoke();
        }

        float target = inside ? 1f : 0f;
        float speed = 1f / (inside ? fadeInTime : fadeOutTime);
        Strength = Mathf.MoveTowards(Strength, target, Time.deltaTime * speed);
        float eased = Strength * Strength * (3f - 2f * Strength);

        // Annoyance: a little straight away, then it keeps growing the longer you stay in.
        if (inside) Annoyance = Mathf.Min(1f, Mathf.Max(Annoyance, startingAnnoyance) + Time.deltaTime / annoyanceBuildUpTime);
        else Annoyance = Mathf.Max(0f, Annoyance - Time.deltaTime / annoyanceDrainTime);

        ApplySlowdown(eased);
        ApplyLook(eased);
    }

    void OnDisable()
    {
        Strength = 0f;
        ApplySlowdown(0f);
        ApplyLook(0f);
    }

    void OnDestroy()
    {
        if (headParticles != null) Destroy(headParticles.gameObject);   // it was moved onto the camera
    }

    bool PlayerIsInside()
    {
        if (head == null) return false;
        Vector3 eyes = head.transform.position;
        Vector3 floor = rig != null ? new Vector3(eyes.x, rig.position.y, eyes.z) : eyes - Vector3.up * 1.6f;
        // Head, chest and feet: the jelly counts if any of them is in it.
        return Contains(eyes) || Contains(Vector3.Lerp(floor, eyes, 0.5f)) || Contains(floor + Vector3.up * 0.1f);
    }

    bool Contains(Vector3 point) => (area.ClosestPoint(point) - point).sqrMagnitude < 1e-6f;

    void ApplySlowdown(float amount)
    {
        if (moveProvider == null) return;
        if (amount > 0f)
        {
            if (baseSpeed < 0f) baseSpeed = moveProvider.moveSpeed;
            moveProvider.moveSpeed = Mathf.Lerp(baseSpeed, baseSpeed * speedMultiplier, amount);
        }
        else if (baseSpeed >= 0f)
        {
            moveProvider.moveSpeed = baseSpeed;
            baseSpeed = -1f;
        }
    }

    void ApplyLook(float amount)
    {
        float beat = Heartbeat(Time.time * heartbeatBpm / 60f);
        if (spikeVignette != null && Annoyance > 0f) spikeVignette.Request(Annoyance, beat * heartbeatStrength / 0.15f);
        if (jellyVolume != null)
        {
            jellyVolume.weight = amount;
            if (amount > 0f && chromatic != null)
                chromatic.intensity.value = Mathf.Clamp01(chromaticBase + 0.4f * heartbeatStrength * beat);
        }
        if (headParticles != null) SetRate(headParticles, headParticleRate * amount);
    }

    // Two quick thumps per beat ("lub-dub"), 0 to 1.
    static float Heartbeat(float beats)
    {
        float t = beats - Mathf.Floor(beats);
        float lub = Mathf.Exp(-Mathf.Pow((t - 0.05f) / 0.05f, 2f));
        float dub = 0.6f * Mathf.Exp(-Mathf.Pow((t - 0.28f) / 0.06f, 2f));
        return Mathf.Clamp01(lub + dub);
    }

    static void SetRate(ParticleSystem system, float rate)
    {
        var emission = system.emission;
        emission.rateOverTime = rate;
    }
}
