using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;

/// <summary>
/// Makes the player start where the XR Origin is placed in the scene, looking the way it faces.
///
/// On a headset, the camera follows where the player physically stands in their real room. If they stand away from
/// the centre of their play area (and with a scaled-up rig every real metre counts several times), they could start
/// outside the walls. So once the headset is tracking, the rig is turned and moved so the player's head is right
/// above the spawn point, facing its direction, wherever they are standing in real life.
///
/// It also undoes something the XR Interaction Simulator does in the Editor: with XR Simulation enabled it moves the
/// rig's Camera Offset to world position (0, 0, 0), because it assumes the rig stands there.
/// Put it on the same object as the XR Origin.
/// </summary>
[RequireComponent(typeof(XROrigin))]
public class KeepXROriginInPlace : MonoBehaviour
{
    [Tooltip("How long to wait for the headset to start tracking before placing the player anyway.")]
    [SerializeField] float maxWaitForTracking = 3f;

    XROrigin origin;
    Vector3 spawnPosition;
    Vector3 spawnForward;

    void Awake()
    {
        origin = GetComponent<XROrigin>();
        spawnPosition = transform.position;
        spawnForward = transform.forward;
    }

    // Start runs after every object's Awake and OnEnable, so the simulator has already moved the offset by now.
    IEnumerator Start()
    {
        FixSimulatorOffset();

        // Wait until the headset reports a head position (the camera leaves the rig's centre), then place the player.
        var head = origin.Camera != null ? origin.Camera.transform : null;
        float waited = 0f;
        while (head != null && head.localPosition == Vector3.zero && waited < maxWaitForTracking)
        {
            waited += Time.deltaTime;
            yield return null;
        }
        yield return null;
        PlaceAtSpawn();
    }

    void FixSimulatorOffset()
    {
        if (origin.CameraFloorOffsetObject == null) return;
        var offset = origin.CameraFloorOffsetObject.transform;

        // The Camera Offset always sits in the middle of the rig; if it's off to the side, the simulator moved it.
        bool movedBySimulator = Mathf.Abs(offset.localPosition.x) > 0.001f || Mathf.Abs(offset.localPosition.z) > 0.001f;
        if (!movedBySimulator) return;

        // Height: 0 when tracking from the floor; the rig's Camera Y Offset otherwise
        // (the simulator sets that to 0 and adds the height to the simulated head instead).
        float y = origin.CurrentTrackingOriginMode == UnityEngine.XR.TrackingOriginModeFlags.Device ? origin.CameraYOffset : 0f;
        offset.localPosition = new Vector3(0f, y, 0f);
    }

    /// <summary>Turns and moves the rig so the player's head is above the spawn point, facing its direction.</summary>
    public void PlaceAtSpawn()
    {
        if (origin.Camera == null) return;

        // The body (Character Controller) would otherwise fight the move.
        var body = GetComponent<CharacterController>();
        bool bodyWasOn = body != null && body.enabled;
        if (body != null) body.enabled = false;

        // Turn around the head so it faces the spawn direction, then slide sideways so the head is above the spawn point.
        // (Done by hand: XROrigin.MoveCameraToWorldLocation gets the height wrong when the rig is scaled.)
        origin.MatchOriginUpCameraForward(Vector3.up, spawnForward);
        var head = origin.Camera.transform.position;
        transform.position += new Vector3(spawnPosition.x - head.x, 0f, spawnPosition.z - head.z);
        Physics.SyncTransforms();

        if (body != null) body.enabled = bodyWasOn;
    }
}
