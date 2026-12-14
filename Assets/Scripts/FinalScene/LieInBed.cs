using System.Collections;
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

/// <summary>
/// Puts the player in bed: moves the XR Origin so the headset sits on this transform (the head on the pillow),
/// facing along its forward, however the player is really sitting, standing or lying.
/// Walking, teleporting, climbing, jumping and gravity are turned off so they stay in bed (turning still works).
/// The headset's recenter puts them back on the pillow.
/// </summary>
public class LieInBed : MonoBehaviour
{
    [Tooltip("Empty = the XR Origin in the scene.")]
    [SerializeField] XROrigin origin;
    [Tooltip("Turn off every way of moving except turning, so the player stays in bed.")]
    [SerializeField] bool keepInBed = true;
    [Tooltip("Seconds after the scene starts during which the head is held on the pillow while tracking settles.")]
    [SerializeField, Min(0f)] float settleSeconds = 1f;

    readonly List<XRInputSubsystem> subsystems = new List<XRInputSubsystem>();

    IEnumerator Start()
    {
        if (origin == null) origin = FindAnyObjectByType<XROrigin>();
        if (origin == null || origin.Camera == null)
        {
            Debug.LogWarning("[LieInBed] No XR Origin found.", this);
            yield break;
        }

        if (keepInBed) KeepInBed();

        SubsystemManager.GetSubsystems(subsystems);
        foreach (var s in subsystems) s.trackingOriginUpdated += OnRecentered;

        float end = Time.time + settleSeconds;
        do
        {
            Snap();
            yield return null;
        } while (Time.time < end);
    }

    void OnDestroy()
    {
        foreach (var s in subsystems)
            if (s != null) s.trackingOriginUpdated -= OnRecentered;
    }

    void OnRecentered(XRInputSubsystem _)
    {
        if (isActiveAndEnabled) StartCoroutine(SnapNextFrame());
    }

    IEnumerator SnapNextFrame()
    {
        yield return null;
        Snap();
    }

    /// <summary>Moves the rig so the headset is on this transform, looking along its forward.</summary>
    public void Snap()
    {
        var cam = origin.Camera.transform;
        Vector3 looking = Vector3.ProjectOnPlane(cam.forward, Vector3.up);
        Vector3 wanted = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        if (looking.sqrMagnitude > 1e-4f && wanted.sqrMagnitude > 1e-4f)
            origin.RotateAroundCameraUsingOriginUp(Vector3.SignedAngle(looking, wanted, Vector3.up));
        origin.MoveCameraToWorldLocation(transform.position);
    }

    void KeepInBed()
    {
        // Thumbstick forward would otherwise switch the hand to the teleport ray.
        foreach (var manager in origin.GetComponentsInChildren<ControllerInputActionManager>(true))
            manager.smoothMotionEnabled = true;

        foreach (var provider in origin.GetComponentsInChildren<LocomotionProvider>(true))
            if (!(provider is SnapTurnProvider) && !(provider is ContinuousTurnProvider))
                provider.enabled = false;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.7f, 0.3f);
        Gizmos.DrawWireSphere(transform.position, 0.12f);
        Gizmos.DrawLine(transform.position, transform.position + transform.forward * 0.4f);
    }
}
