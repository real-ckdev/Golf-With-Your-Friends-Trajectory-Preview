using UnityEngine;

namespace GolfTrajectory.Game;

internal static class AimInput
{
    /// <summary>Shoot is hold-to-charge: mouse 0 on keyboard, button 0 on a controller.</summary>
    public static bool IsShootHeld()
    {
        if (Input.GetMouseButton(0) || Input.GetKey(KeyCode.JoystickButton0))
            return true;

        var extra = TrajectoryConfig.HoldKeyCode;
        return extra != KeyCode.None && Input.GetKey(extra);
    }

    /// <summary>The game aims by orbiting the camera, so the shot is the camera's flat forward.</summary>
    public static Vector3 FlatForward()
    {
        var camera = Camera.main;
        if (ReferenceEquals(camera, null) || camera.Pointer == System.IntPtr.Zero)
            return Vector3.forward;

        Vector3 forward = camera.transform.forward;
        forward.y = 0f;

        return forward.sqrMagnitude < 0.0001f ? Vector3.forward : forward.normalized;
    }
}
