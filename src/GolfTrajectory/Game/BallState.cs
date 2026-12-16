using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GolfTrajectory.Game;

internal readonly struct BallState
{
    public readonly Vector3 Position;
    public readonly Vector3 Velocity;
    public readonly float Power;
    public readonly int Hits;
    public readonly bool HoleDone;
    public readonly int Hole;
    public readonly Scene Scene;

    public BallState(Vector3 position, Vector3 velocity, float power, int hits, bool holeDone, int hole, Scene scene)
    {
        Position = position;
        Velocity = velocity;
        Power = power;
        Hits = hits;
        HoleDone = holeDone;
        Hole = hole;
        Scene = scene;
    }

    public float Speed => Velocity.magnitude;
}

/// <summary>Reads the local ball once per frame. Every IL2CPP call is guarded.</summary>
internal static class BallStateReader
{
    public static bool TryRead(BallMovement ball, out BallState state)
    {
        state = default;

        try
        {
            // Read transform first: it has a real alive check. Custom properties do not.
            var transform = ball.transform;
            if (ReferenceEquals(transform, null) || transform.Pointer == IntPtr.Zero)
                return false;

            Vector3 position = transform.position;

            var player = ball.Player;
            if (ReferenceEquals(player, null) || player.Pointer == IntPtr.Zero)
                return false;

            state = new BallState(
                position,
                ball.Velocity,
                player.HitForce,
                player.HitCounter,
                ball.SucessfullyCompletedHole,
                ball.m_CurrentHoleNumber.m_Value,
                ball.gameObject.scene);

            return true;
        }
        catch
        {
            return false;
        }
    }
}
