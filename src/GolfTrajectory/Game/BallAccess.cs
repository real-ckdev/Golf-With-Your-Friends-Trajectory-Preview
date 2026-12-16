using System;
using UnityEngine;

namespace GolfTrajectory.Game;

/// <summary>Finds and keeps the local player's BallMovement. Searches at most once per second.</summary>
internal static class BallAccess
{
    private static BallMovement _ball;
    private static float _nextSearch;

    public static bool TryGet(out BallMovement ball)
    {
        ball = _ball;

        if (Time.unscaledTime < _nextSearch)
            return IsAlive(ball);

        _nextSearch = Time.unscaledTime + 1f;

        var balls = UnityEngine.Object.FindObjectsOfType<BallMovement>();
        if (balls == null)
            return IsAlive(ball);

        // A destroyed IL2CPP object can keep a non-zero pointer. Keep the cached
        // ball only while it is still in the live scene list.
        if (IsAlive(_ball))
        {
            for (int i = 0; i < balls.Length; i++)
            {
                if (IsAlive(balls[i]) && balls[i].Pointer == _ball.Pointer)
                {
                    ball = _ball;
                    return true;
                }
            }
        }

        _ball = null;

        for (int i = 0; i < balls.Length; i++)
        {
            var candidate = balls[i];
            if (!IsAlive(candidate))
                continue;

            try
            {
                var view = candidate.photonView;
                if (view != null && view.isMine)
                {
                    _ball = candidate;
                    ball = candidate;
                    Plugin.Log.LogInfo("Trajectory: locked onto the local ball.");
                    return true;
                }
            }
            catch
            {
                // A ball can be destroyed between the find and the read.
            }
        }

        return false;
    }

    private static bool IsAlive(BallMovement ball)
    {
        return !ReferenceEquals(ball, null) && ball.Pointer != IntPtr.Zero;
    }
}
