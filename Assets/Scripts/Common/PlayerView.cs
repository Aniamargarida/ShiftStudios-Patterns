using UnityEngine;

// Helpers for placing things in front of the player, shared by all scenes.
public static class PlayerView
{
    // The way the eyes look, but level with the floor (length 1).
    // Looking straight up or down, it uses the top of the head instead.
    public static Vector3 LevelForward(Transform eyes)
    {
        Vector3 forward = Vector3.ProjectOnPlane(eyes.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f) forward = Vector3.ProjectOnPlane(eyes.up, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
        return forward.normalized;
    }
}
