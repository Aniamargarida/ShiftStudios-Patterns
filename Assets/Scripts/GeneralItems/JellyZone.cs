using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;

/// <summary>
/// An area of "jelly": walking into it makes you heavy and slow, the edges of your view turn a pulsing dark red
/// (like a heartbeat) and dark red particles drift around your head. It all fades in and out smoothly.
///  - Needs a Collider (any shape, trigger or not) for the area.
///  - The red look comes from the Volume on the "Jelly Volume" child (edit its profile to change the colours).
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

    [Header("Red vignette")]
    [Tooltip("Global volume (on the Jelly Volume child) whose weight follows the effect.")]
    [SerializeField] Volume jellyVolume;
    [Tooltip("Vignette strength between heartbeats.")]
    [SerializeField, Range(0f, 1f)] float vignetteIntensity = 0.45f;
    [Tooltip("How much stronger the vignette gets on each heartbeat.")]
    [SerializeField, Range(0f, 0.5f)] float heartbeatStrength = 0.15f;
    [SerializeField, Range(30f, 160f)] float heartbeatBpm = 72f;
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
            profile.TryGet(out vignette);
            profile.TryGet(out chromatic);
            if (chromatic != null) chromaticBase = chromatic.intensity.value;
        }
        FitZoneParticles();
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

        if (moveProvider == null) moveProvider = FindAnyObjectByType<ContinuousMoveProvider>();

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
        if (jellyVolume != null)
        {
            jellyVolume.weight = amount;
            if (amount > 0f)
            {
                float beat = Heartbeat(Time.time * heartbeatBpm / 60f);
                if (vignette != null) vignette.intensity.value = Mathf.Clamp01(vignetteIntensity + heartbeatStrength * beat);
                if (chromatic != null) chromatic.intensity.value = Mathf.Clamp01(chromaticBase + 0.4f * heartbeatStrength * beat);
            }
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
