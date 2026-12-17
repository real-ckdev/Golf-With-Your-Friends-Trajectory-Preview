using System;
using GolfTrajectory.Simulation;
using UnityEngine;

namespace GolfTrajectory.Game;

/// <summary>Copies the real ball's physics setup so the preview ball behaves the same.</summary>
internal static class BallProfileReader
{
    public static BallProfile Read(BallMovement ball)
    {
        float radius = TrajectoryConfig.FallbackRadius.Value;
        Vector3 center = Vector3.zero;
        PhysicMaterial material = null;
        int layer = 0;

        try
        {
            var sphere = ball.GetComponent<SphereCollider>();
            if (!ReferenceEquals(sphere, null) && sphere.Pointer != IntPtr.Zero)
            {
                float scale = MaxScale(ball.transform.lossyScale);
                radius = sphere.radius * scale;
                center = sphere.center;
                material = sphere.sharedMaterial;
                layer = sphere.gameObject.layer;
            }
            else
            {
                var collider = ball.GetComponent<Collider>();
                if (!ReferenceEquals(collider, null) && collider.Pointer != IntPtr.Zero)
                {
                    Vector3 extents = collider.bounds.extents;
                    radius = Mathf.Max(extents.x, Mathf.Max(extents.y, extents.z));
                }
            }
        }
        catch
        {
            // Keep the configured fallback.
        }

        float mass = TrajectoryConfig.FallbackMass.Value;
        float drag = TrajectoryConfig.FallbackDrag.Value;
        float angularDrag = TrajectoryConfig.FallbackAngularDrag.Value;
        bool hasRigidbody = false;
        bool useGravity = true;
        bool isKinematic = false;
        RigidbodyConstraints constraints = RigidbodyConstraints.None;
        CollisionDetectionMode collisionDetection = CollisionDetectionMode.ContinuousDynamic;
        RigidbodyInterpolation interpolation = RigidbodyInterpolation.None;
        float maxAngularVelocity = 7f;
        float maxDepenetrationVelocity = 10f;
        float sleepThreshold = 0.005f;
        Vector3 centerOfMass = Vector3.zero;
        Vector3 inertiaTensor = Vector3.zero;
        Quaternion inertiaTensorRotation = Quaternion.identity;
        bool detectCollisions = true;

        try
        {
            var body = ball.GetComponent<Rigidbody>();
            if (!ReferenceEquals(body, null) && body.Pointer != IntPtr.Zero)
            {
                mass = body.mass;
                drag = body.drag;
                angularDrag = body.angularDrag;
                hasRigidbody = true;
                useGravity = body.useGravity;
                isKinematic = body.isKinematic;
                constraints = body.constraints;
                collisionDetection = body.collisionDetectionMode;
                interpolation = body.interpolation;
                maxAngularVelocity = body.maxAngularVelocity;
                maxDepenetrationVelocity = body.maxDepenetrationVelocity;
                sleepThreshold = body.sleepThreshold;
                centerOfMass = body.centerOfMass;
                inertiaTensor = body.inertiaTensor;
                inertiaTensorRotation = body.inertiaTensorRotation;
                detectCollisions = body.detectCollisions;
            }
        }
        catch
        {
            // Keep the configured fallbacks.
        }

        float initialDrag = drag;
        float angularDragSlow = angularDrag;
        float sandDrag = 8f;
        float glueDrag = 8f;

        try
        {
            initialDrag = ball.initialDrag;
            angularDragSlow = ball.anglularDragToSlow;
            sandDrag = ball.m_sandDrag;
            glueDrag = ball.m_glueDrag;
        }
        catch
        {
            // Keep the Rigidbody's current values.
        }

        return new BallProfile(
            radius, center, mass, drag, angularDrag, material, layer, hasRigidbody,
            useGravity, isKinematic, constraints, collisionDetection, interpolation,
            maxAngularVelocity, maxDepenetrationVelocity, sleepThreshold,
            centerOfMass, inertiaTensor, inertiaTensorRotation, detectCollisions,
            initialDrag, angularDragSlow, sandDrag, glueDrag);
    }

    private static float MaxScale(Vector3 scale)
    {
        return Mathf.Max(Mathf.Abs(scale.x), Mathf.Max(Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
    }
}
