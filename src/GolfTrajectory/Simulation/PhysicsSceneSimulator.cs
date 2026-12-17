using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GolfTrajectory.Simulation;

internal readonly struct BallProfile
{
    public readonly float Radius;
    public readonly Vector3 Center;
    public readonly float Mass;
    public readonly float Drag;
    public readonly float AngularDrag;
    public readonly PhysicMaterial Material;
    public readonly int Layer;
    public readonly bool HasRigidbody;
    public readonly bool UseGravity;
    public readonly bool IsKinematic;
    public readonly RigidbodyConstraints Constraints;
    public readonly CollisionDetectionMode CollisionDetection;
    public readonly RigidbodyInterpolation Interpolation;
    public readonly float MaxAngularVelocity;
    public readonly float MaxDepenetrationVelocity;
    public readonly float SleepThreshold;
    public readonly Vector3 CenterOfMass;
    public readonly Vector3 InertiaTensor;
    public readonly Quaternion InertiaTensorRotation;
    public readonly bool DetectCollisions;
    public readonly float InitialDrag;
    public readonly float AngularDragSlow;
    public readonly float SandDrag;
    public readonly float GlueDrag;

    public BallProfile(
        float radius, Vector3 center, float mass, float drag, float angularDrag,
        PhysicMaterial material, int layer, bool hasRigidbody,
        bool useGravity, bool isKinematic, RigidbodyConstraints constraints,
        CollisionDetectionMode collisionDetection, RigidbodyInterpolation interpolation,
        float maxAngularVelocity, float maxDepenetrationVelocity, float sleepThreshold,
        Vector3 centerOfMass, Vector3 inertiaTensor, Quaternion inertiaTensorRotation,
        bool detectCollisions,
        float initialDrag, float angularDragSlow, float sandDrag, float glueDrag)
    {
        Radius = radius;
        Center = center;
        Mass = mass;
        Drag = drag;
        AngularDrag = angularDrag;
        Material = material;
        Layer = layer;
        HasRigidbody = hasRigidbody;
        UseGravity = useGravity;
        IsKinematic = isKinematic;
        Constraints = constraints;
        CollisionDetection = collisionDetection;
        Interpolation = interpolation;
        MaxAngularVelocity = maxAngularVelocity;
        MaxDepenetrationVelocity = maxDepenetrationVelocity;
        SleepThreshold = sleepThreshold;
        CenterOfMass = centerOfMass;
        InertiaTensor = inertiaTensor;
        InertiaTensorRotation = inertiaTensorRotation;
        DetectCollisions = detectCollisions;
        InitialDrag = initialDrag;
        AngularDragSlow = angularDragSlow;
        SandDrag = sandDrag;
        GlueDrag = glueDrag;
    }
}

internal readonly struct SimSample
{
    public readonly float Time;
    public readonly Vector3 Position;
    public readonly Vector3 Velocity;
    public readonly Vector3 AngularVelocity;

    public SimSample(float time, Vector3 position, Vector3 velocity, Vector3 angularVelocity)
    {
        Time = time;
        Position = position;
        Velocity = velocity;
        AngularVelocity = angularVelocity;
    }
}

internal readonly struct SimEvent
{
    public readonly float Time;
    public readonly Vector3 Position;
    public readonly Vector3 DeltaVelocity;

    public SimEvent(float time, Vector3 position, Vector3 deltaVelocity)
    {
        Time = time;
        Position = position;
        DeltaVelocity = deltaVelocity;
    }
}

internal readonly struct TrajectoryResult
{
    public readonly Vector3[] Points;
    public readonly Vector3 End;
    public readonly float Duration;
    public readonly bool Stopped;
    public readonly bool InHole;
    public readonly SimSample[] Trace;
    public readonly SimEvent[] Events;

    public TrajectoryResult(Vector3[] points, Vector3 end, float duration, bool stopped, bool inHole, SimSample[] trace, SimEvent[] events)
    {
        Points = points;
        End = end;
        Duration = duration;
        Stopped = stopped;
        InHole = inHole;
        Trace = trace;
        Events = events;
    }

    public static readonly TrajectoryResult Empty = new(Array.Empty<Vector3>(), Vector3.zero, 0f, false, false, Array.Empty<SimSample>(), Array.Empty<SimEvent>());
}

/// <summary>
/// A hole detector trigger from the real level. The game completes the hole when the
/// ball touches one of these, so the preview treats a touch as the ball going in.
/// </summary>
internal readonly struct HoleZone
{
    public readonly Vector3 Center;
    public readonly Quaternion InverseRotation;
    public readonly Vector3 HalfExtents;
    public readonly float Radius;
    public readonly bool IsSphere;

    private HoleZone(Vector3 center, Quaternion inverseRotation, Vector3 halfExtents, float radius, bool isSphere)
    {
        Center = center;
        InverseRotation = inverseRotation;
        HalfExtents = halfExtents;
        Radius = radius;
        IsSphere = isSphere;
    }

    public static HoleZone Box(Vector3 center, Quaternion rotation, Vector3 halfExtents)
    {
        return new HoleZone(center, Quaternion.Inverse(rotation), halfExtents, 0f, false);
    }

    public static HoleZone Sphere(Vector3 center, float radius)
    {
        return new HoleZone(center, Quaternion.identity, Vector3.zero, radius, true);
    }

    public bool Overlaps(Vector3 position, float ballRadius)
    {
        float px = position.x - Center.x;
        float py = position.y - Center.y;
        float pz = position.z - Center.z;

        if (IsSphere)
        {
            float r = Radius + ballRadius;
            return px * px + py * py + pz * pz <= r * r;
        }

        SimMath.Rotate(in InverseRotation, px, py, pz, out float lx, out float ly, out float lz);
        float dx = MathF.Abs(lx) - HalfExtents.x;
        if (dx < 0f) dx = 0f;
        float dy = MathF.Abs(ly) - HalfExtents.y;
        if (dy < 0f) dy = 0f;
        float dz = MathF.Abs(lz) - HalfExtents.z;
        if (dz < 0f) dz = 0f;
        return dx * dx + dy * dy + dz * dz <= ballRadius * ballRadius;
    }

}

/// <summary>Plain-float vector/quaternion math matching UnityEngine, without IL2CPP calls.</summary>
internal static class SimMath
{
    public static void Rotate(in Quaternion q, float vx, float vy, float vz, out float rx, out float ry, out float rz)
    {
        float x = q.x * 2f;
        float y = q.y * 2f;
        float z = q.z * 2f;
        float xx = q.x * x;
        float yy = q.y * y;
        float zz = q.z * z;
        float xy = q.x * y;
        float xz = q.x * z;
        float yz = q.y * z;
        float wx = q.w * x;
        float wy = q.w * y;
        float wz = q.w * z;

        rx = (1f - (yy + zz)) * vx + (xy - wz) * vy + (xz + wy) * vz;
        ry = (xy + wz) * vx + (1f - (xx + zz)) * vy + (yz - wx) * vz;
        rz = (xz - wy) * vx + (yz + wx) * vy + (1f - (xx + yy)) * vz;
    }

    public static Quaternion Mul(in Quaternion a, in Quaternion b)
    {
        Quaternion r = default;
        r.x = a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y;
        r.y = a.w * b.y + a.y * b.w + a.z * b.x - a.x * b.z;
        r.z = a.w * b.z + a.z * b.w + a.x * b.y - a.y * b.x;
        r.w = a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z;
        return r;
    }

    public static Quaternion Nlerp(in Quaternion a, in Quaternion b, float t)
    {
        float dot = a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w;
        float sign = dot < 0f ? -1f : 1f;
        float invT = 1f - t;
        float rx = a.x * invT + b.x * (t * sign);
        float ry = a.y * invT + b.y * (t * sign);
        float rz = a.z * invT + b.z * (t * sign);
        float rw = a.w * invT + b.w * (t * sign);
        float lenSq = rx * rx + ry * ry + rz * rz + rw * rw;
        if (lenSq > 0.0000001f)
        {
            float invLen = 1f / MathF.Sqrt(lenSq);
            rx *= invLen;
            ry *= invLen;
            rz *= invLen;
            rw *= invLen;
        }
        Quaternion r = default;
        r.x = rx;
        r.y = ry;
        r.z = rz;
        r.w = rw;
        return r;
    }
}

internal enum EffectKind
{
    Booster,
    InstantBooster,
    ConveyorBelt,
    LegacyConveyorBelt,
    GravityChangeZone,
    TargetVelocityVolume,
    GravityWell,
    SandBank,
    StickyGlue,
}

/// <summary>
/// A ball-sized overlap test against a trigger or solid collider shape.
/// </summary>
internal readonly struct ZoneShape
{
    private const byte TypeBox = 0;
    private const byte TypeSphere = 1;
    private const byte TypeCapsule = 2;

    private readonly Vector3 _center;
    private readonly Quaternion _inverseRotation;
    private readonly Vector3 _halfExtents;
    private readonly Vector3 _axis;
    private readonly float _radius;
    private readonly float _halfLength;
    private readonly byte _type;

    private ZoneShape(Vector3 center, Quaternion inverseRotation, Vector3 halfExtents, Vector3 axis, float radius, float halfLength, byte type)
    {
        _center = center;
        _inverseRotation = inverseRotation;
        _halfExtents = halfExtents;
        _axis = axis;
        _radius = radius;
        _halfLength = halfLength;
        _type = type;
    }

    public static ZoneShape Box(Vector3 center, Quaternion rotation, Vector3 halfExtents)
    {
        return new ZoneShape(center, Quaternion.Inverse(rotation), halfExtents, Vector3.zero, 0f, 0f, TypeBox);
    }

    public static ZoneShape Sphere(Vector3 center, float radius)
    {
        return new ZoneShape(center, Quaternion.identity, Vector3.zero, Vector3.zero, radius, 0f, TypeSphere);
    }

    public static ZoneShape Capsule(Vector3 center, Vector3 axis, float radius, float halfLength)
    {
        return new ZoneShape(center, Quaternion.identity, Vector3.zero, axis, radius, halfLength, TypeCapsule);
    }

    public bool Overlaps(Vector3 position, float ballRadius)
    {
        float px = position.x - _center.x;
        float py = position.y - _center.y;
        float pz = position.z - _center.z;

        if (_type == TypeSphere)
        {
            float r = _radius + ballRadius;
            return px * px + py * py + pz * pz <= r * r;
        }

        if (_type == TypeCapsule)
        {
            float along = px * _axis.x + py * _axis.y + pz * _axis.z;
            if (along < -_halfLength) along = -_halfLength;
            else if (along > _halfLength) along = _halfLength;
            float ox = px - _axis.x * along;
            float oy = py - _axis.y * along;
            float oz = pz - _axis.z * along;
            float r = _radius + ballRadius;
            return ox * ox + oy * oy + oz * oz <= r * r;
        }

        SimMath.Rotate(in _inverseRotation, px, py, pz, out float lx, out float ly, out float lz);
        float dx = MathF.Abs(lx) - _halfExtents.x;
        if (dx < 0f) dx = 0f;
        float dy = MathF.Abs(ly) - _halfExtents.y;
        if (dy < 0f) dy = 0f;
        float dz = MathF.Abs(lz) - _halfExtents.z;
        if (dz < 0f) dz = 0f;
        return dx * dx + dy * dy + dz * dz <= ballRadius * ballRadius;
    }
}

/// <summary>
/// A level component that changes the ball's velocity while the ball touches it.
/// </summary>
internal sealed class EffectZone
{
    public EffectKind Kind;
    public ZoneShape Shape;
    public Collider ExactCollider;
    public Vector3 Force;
    public Quaternion Rotation;
    public bool RotateForce;
    public bool Local;
    public bool Gradual;
    public float Divide;
    public Vector3 Direction;
    public Vector3 AngularDirection;
    public float Speed;
    public bool ModifyAngular;
    public bool Inside;
    public float WellOuterRadius;
    public float WellInnerRadius;
    public float WellMaxTimeToReachCore;
    public float WellOuterTime;
    public float[] WellCurve;
}

internal enum MotionKind
{
    StaticRotator,
    PingPongMotion,
    VariableSpeedRotation,
    BasicRotate,
    ObjectRotation,
    Animated,
}

/// <summary>
/// One moving or rotating level object. Copied colliders are parented under a kinematic
/// preview root, so the ball gets correct contact velocity from the moving surface.
/// </summary>
internal sealed class MotionObject
{
    public MotionKind Kind;
    public Transform SourceTransform;
    public GameObject Root;
    public Rigidbody Body;

    // Live components, used to sync phase before every simulation.
    public StaticRotator Rotator;
    public PingPongMotion PingPong;
    public Animator LiveAnimator;
    public Animation LiveAnimation;
    public AnimationClip LiveClip;

    // Pre-sampled animation clip pose table (MotionKind.Animated).
    public const int WrapClamp = 0;
    public const int WrapLoop = 1;
    public const int WrapPingPong = 2;
    public Vector3[] AnimPositions;
    public Quaternion[] AnimRotations;
    public float AnimLength;
    public float AnimSampleDt;
    public float AnimTime;
    public float AnimSpeed;
    public int AnimWrapMode;
    public bool AnimActive;
    public Vector3 EnvelopeCenter;
    public float EnvelopeRadius;

    public Vector3 AngularDegPerSec;
    public Vector3 BasicEulerPerStep;
    public Vector3 BaseSpeed;
    public Vector3 MaxSpeed;
    public Vector3 SlowDownInterval;

    public Vector3 RootPosition;
    public Quaternion RootRotation = Quaternion.identity;
    public Vector3 SimPosition;
    public Quaternion SimRotation = Quaternion.identity;

    // PingPongMotion state.
    public bool PpUseLocalSpace;
    public int PpAxis = -1;
    public Vector3 PpLocation;
    public float PpLocationAxis;
    public float PpStartAxis;
    public float PpTravelDist;
    public float PpTravelSpeed;
    public float PpRestTime;
    public float PpTimer;
    public bool PpUpDown;
    public bool PpHasParent;
    public Vector3 PpParentPosition;
    public Quaternion PpParentRotation = Quaternion.identity;
    public Vector3 PpParentScale = new(1f, 1f, 1f);

    // Fast path: farthest copied collider point from the mover root.
    public float ReachRadius;
    public bool BodyLive = true;
    public bool Captured;
    public Quaternion StepDelta = Quaternion.identity;
    public Quaternion BasicDelta = Quaternion.identity;

    // Snapshot taken once per prediction, shared by the reference and fast runs.
    private Vector3 _snapPosition;
    private Quaternion _snapRotation = Quaternion.identity;
    private Vector3 _snapPpLocation;
    private float _snapPpLocationAxis;
    private float _snapPpTimer;
    private bool _snapPpUpDown;
    private float _snapAnimTime;
    private float _snapAnimSpeed;
    private int _snapAnimWrapMode;
    private bool _snapAnimActive;

    /// <summary>Reads the live object once, without touching the preview physics body.</summary>
    public void CaptureFromSource()
    {
        Vector3 pos = SourceTransform.position;
        Quaternion rot = SourceTransform.rotation;

        if (Kind == MotionKind.PingPongMotion && IsAlive(PingPong))
        {
            var pp = PingPong;
            PpUseLocalSpace = pp.useLocalSpace;
            PpAxis = -1;
            if (pp.x) PpAxis = 0;
            if (pp.y) PpAxis = 1;
            if (pp.z) PpAxis = 2;
            PpLocation = pp.location;
            PpLocationAxis = pp.locationAxis;
            PpStartAxis = pp.startLocationAxis;
            PpTravelDist = pp.travelDist;
            PpTravelSpeed = pp.travelSpeed;
            PpRestTime = pp.restTime;
            PpTimer = pp.timer;
            PpUpDown = pp.upDown;
            PpHasParent = false;
            if (PpUseLocalSpace)
            {
                var parent = SourceTransform.parent;
                if (!ReferenceEquals(parent, null) && parent.Pointer != IntPtr.Zero)
                {
                    PpParentPosition = parent.position;
                    PpParentRotation = parent.rotation;
                    PpParentScale = parent.lossyScale;
                    PpHasParent = true;
                }
                else
                {
                    PpParentPosition = Vector3.zero;
                    PpParentRotation = Quaternion.identity;
                    PpParentScale = new Vector3(1f, 1f, 1f);
                }
            }
        }

        if (Kind == MotionKind.Animated)
        {
            CaptureAnimatedState(ref pos, ref rot);
        }

        SimPosition = pos;
        SimRotation = rot;
        _snapPosition = SimPosition;
        _snapRotation = SimRotation;
        _snapPpLocation = PpLocation;
        _snapPpLocationAxis = PpLocationAxis;
        _snapPpTimer = PpTimer;
        _snapPpUpDown = PpUpDown;
        _snapAnimTime = AnimTime;
        _snapAnimSpeed = AnimSpeed;
        _snapAnimWrapMode = AnimWrapMode;
        _snapAnimActive = AnimActive;
    }

    private void CaptureAnimatedState(ref Vector3 pos, ref Quaternion rot)
    {
        AnimActive = false;
        AnimSpeed = 0f;
        if (AnimPositions == null || AnimPositions.Length < 2 || AnimLength <= 0.001f)
            return;

        if (IsAlive(LiveAnimator) && LiveAnimator.enabled && LiveAnimator.isInitialized && LiveAnimator.layerCount > 0)
        {
            AnimationClip current = PhysicsSceneSimulator.ResolveAnimatorClip(LiveAnimator, out int wrap);
            if (!IsAlive(current) || !IsAlive(LiveClip) || current.Pointer != LiveClip.Pointer)
                return;

            AnimatorStateInfo state = LiveAnimator.GetCurrentAnimatorStateInfo(0);
            AnimWrapMode = wrap;
            AnimSpeed = LiveAnimator.speed * state.speed * state.speedMultiplier;
            AnimTime = WrapTime(state.normalizedTime * AnimLength, AnimLength, AnimWrapMode);
            AnimActive = MathF.Abs(AnimSpeed) > 0.0001f;
            SampleAnimatedPose(AnimTime, out pos, out rot);
            return;
        }

        if (IsAlive(LiveAnimation) && LiveAnimation.enabled && LiveAnimation.isPlaying && IsAlive(LiveClip))
        {
            AnimationState state = LiveAnimation[LiveClip.name];
            if (!IsAlive(state) || !state.enabled)
                return;

            AnimWrapMode = PhysicsSceneSimulator.MapWrapMode(
                state.wrapMode == WrapMode.Default ? LiveClip.wrapMode : state.wrapMode);
            AnimSpeed = state.speed;
            AnimTime = WrapTime(state.time, AnimLength, AnimWrapMode);
            AnimActive = MathF.Abs(AnimSpeed) > 0.0001f;
            SampleAnimatedPose(AnimTime, out pos, out rot);
        }
    }

    /// <summary>Puts the simulated state and physics body back at the captured pose.</summary>
    public void RestoreSnapshot()
    {
        SimPosition = _snapPosition;
        SimRotation = _snapRotation;
        if (Kind == MotionKind.PingPongMotion)
        {
            PpLocation = _snapPpLocation;
            PpLocationAxis = _snapPpLocationAxis;
            PpTimer = _snapPpTimer;
            PpUpDown = _snapPpUpDown;
        }
        else if (Kind == MotionKind.Animated)
        {
            AnimTime = _snapAnimTime;
            AnimSpeed = _snapAnimSpeed;
            AnimWrapMode = _snapAnimWrapMode;
            AnimActive = _snapAnimActive;
        }

        if (IsAlive(Body))
        {
            Body.position = SimPosition;
            Body.rotation = SimRotation;
        }

        BodyLive = true;
    }

    /// <summary>Builds the fixed per-step rotation with Unity once, before the loop.</summary>
    public void PrepareStep(float step)
    {
        switch (Kind)
        {
            case MotionKind.StaticRotator:
            case MotionKind.ObjectRotation:
                StepDelta = Quaternion.Euler(
                    AngularDegPerSec.x * step,
                    AngularDegPerSec.y * step,
                    AngularDegPerSec.z * step);
                break;

            case MotionKind.BasicRotate:
                StepDelta = BasicDelta;
                break;
        }
    }

    /// <summary>The original per-step update. Used as the reference for verification.</summary>
    public void StepLegacy(float step)
    {
        switch (Kind)
        {
            case MotionKind.StaticRotator:
            case MotionKind.ObjectRotation:
                SimRotation = SimRotation * Quaternion.Euler(
                    AngularDegPerSec.x * step,
                    AngularDegPerSec.y * step,
                    AngularDegPerSec.z * step);
                MoveRotate();
                break;

            case MotionKind.BasicRotate:
                SimRotation = SimRotation * Quaternion.Euler(
                    BasicEulerPerStep.x,
                    BasicEulerPerStep.y,
                    BasicEulerPerStep.z);
                MoveRotate();
                break;

            case MotionKind.VariableSpeedRotation:
                StepVariableSpeed(step);
                MoveRotate();
                break;

            case MotionKind.PingPongMotion:
                StepPingPongLegacy();
                break;

            case MotionKind.Animated:
                StepAnimatedLegacy(step);
                break;
        }
    }

    /// <summary>
    /// Fast per-step update. The rotation uses the same Unity calls as the reference,
    /// but the physics body is only written while the ball is inside the mover's reach;
    /// far movers cannot touch the ball, so their physics pose does not matter.
    /// Returns true when the body moved.
    /// </summary>
    public bool StepFast(float step, Vector3 ballPosition, float ballRadius, float ballMargin)
    {
        switch (Kind)
        {
            case MotionKind.StaticRotator:
            case MotionKind.ObjectRotation:
            case MotionKind.BasicRotate:
                SimRotation = SimMath.Mul(in SimRotation, in StepDelta);
                return WriteRotation(ballPosition, ballRadius, ballMargin);

            case MotionKind.VariableSpeedRotation:
                StepVariableSpeed(step);
                return WriteRotation(ballPosition, ballRadius, ballMargin);

            case MotionKind.PingPongMotion:
                // A translating body left at an old pose is still a solid obstacle,
                // so these always follow the original per-step update.
                StepPingPongLegacy();
                return IsAlive(Body);

            case MotionKind.Animated:
                return StepAnimatedFast(step, ballPosition, ballRadius, ballMargin);
        }

        return false;
    }

    private void StepAnimatedLegacy(float step)
    {
        if (!AnimActive || !IsAlive(Body))
            return;

        AnimTime = WrapTime(AnimTime + step * AnimSpeed, AnimLength, AnimWrapMode);
        SampleAnimatedPose(AnimTime, out SimPosition, out SimRotation);
        Body.MovePosition(SimPosition);
        Body.MoveRotation(SimRotation);
    }

    private bool StepAnimatedFast(float step, Vector3 ballPosition, float ballRadius, float ballMargin)
    {
        if (!AnimActive || !IsAlive(Body))
            return false;

        AnimTime = WrapTime(AnimTime + step * AnimSpeed, AnimLength, AnimWrapMode);

        float dx = ballPosition.x - EnvelopeCenter.x;
        float dy = ballPosition.y - EnvelopeCenter.y;
        float dz = ballPosition.z - EnvelopeCenter.z;
        float reach = EnvelopeRadius + ballRadius + ballMargin;
        if (dx * dx + dy * dy + dz * dz > reach * reach)
        {
            BodyLive = false;
            return false;
        }

        SampleAnimatedPose(AnimTime, out SimPosition, out SimRotation);
        if (BodyLive)
        {
            Body.MovePosition(SimPosition);
            Body.MoveRotation(SimRotation);
            return true;
        }

        Body.position = SimPosition;
        Body.rotation = SimRotation;
        BodyLive = true;
        return true;
    }

    private static float WrapTime(float t, float length, int wrapMode)
    {
        if (length <= 0.0001f)
            return 0f;

        if (wrapMode == WrapLoop)
        {
            float m = t % length;
            return m < 0f ? m + length : m;
        }

        if (wrapMode == WrapPingPong)
        {
            float period = length * 2f;
            float m = t % period;
            if (m < 0f) m += period;
            return m > length ? period - m : m;
        }

        if (t < 0f) return 0f;
        return t > length ? length : t;
    }

    private void SampleAnimatedPose(float t, out Vector3 position, out Quaternion rotation)
    {
        int last = AnimPositions.Length - 1;
        float f = t / AnimSampleDt;
        int idx = (int)f;
        if (idx <= 0)
        {
            if (f <= 0f)
            {
                position = AnimPositions[0];
                rotation = AnimRotations[0];
                return;
            }
            idx = 0;
        }
        if (idx >= last)
        {
            position = AnimPositions[last];
            rotation = AnimRotations[last];
            return;
        }

        float frac = f - idx;
        Vector3 p0 = AnimPositions[idx];
        Vector3 p1 = AnimPositions[idx + 1];
        position = new Vector3(
            p0.x + (p1.x - p0.x) * frac,
            p0.y + (p1.y - p0.y) * frac,
            p0.z + (p1.z - p0.z) * frac);
        rotation = SimMath.Nlerp(in AnimRotations[idx], in AnimRotations[idx + 1], frac);
    }

    private bool NearBall(Vector3 ballPosition, float ballRadius, float ballMargin)
    {
        float dx = ballPosition.x - SimPosition.x;
        float dy = ballPosition.y - SimPosition.y;
        float dz = ballPosition.z - SimPosition.z;
        float reach = ReachRadius + ballRadius + ballMargin;
        return dx * dx + dy * dy + dz * dz <= reach * reach;
    }

    private bool WriteRotation(Vector3 ballPosition, float ballRadius, float ballMargin)
    {
        if (!IsAlive(Body))
            return false;

        if (!NearBall(ballPosition, ballRadius, ballMargin))
        {
            BodyLive = false;
            return false;
        }

        if (BodyLive)
        {
            Body.MoveRotation(SimRotation);
            return true;
        }

        // Coming back into reach: set the pose directly so no sweep crosses the level.
        Body.rotation = SimRotation;
        BodyLive = true;
        return true;
    }

    private void MoveRotate()
    {
        if (IsAlive(Body))
            Body.MoveRotation(SimRotation);
    }

    private void StepVariableSpeed(float step)
    {
        Vector3 euler = SimRotation.eulerAngles;
        float fx = TriangleFactor(euler.x, SlowDownInterval.x);
        float fy = TriangleFactor(euler.y, SlowDownInterval.y);
        float fz = TriangleFactor(euler.z, SlowDownInterval.z);
        Vector3 speed = new(
            BaseSpeed.x + (MaxSpeed.x - BaseSpeed.x) * fx,
            BaseSpeed.y + (MaxSpeed.y - BaseSpeed.y) * fy,
            BaseSpeed.z + (MaxSpeed.z - BaseSpeed.z) * fz);
        SimRotation = SimRotation * Quaternion.Euler(
            speed.x * step,
            speed.y * step,
            speed.z * step);
    }

    private static float TriangleFactor(float angle, float interval)
    {
        if (interval <= 0.0001f)
            return 0f;
        float rem = angle - (int)(angle / interval) * interval;
        if (rem < 0f)
            rem += interval;
        float ratio = rem / interval;
        float f = 2f * ratio - 1f;
        if (f > 0f)
            f = -f;
        return f + 1f;
    }

    private void StepPingPongLegacy()
    {
        if (PpAxis < 0 || !IsAlive(Body))
            return;

        // The game writes transform.position from its location vector at the start
        // of FixedUpdateLoop, before it advances locationAxis.
        ApplyPingPongPose();

        if (PpAxis == 0)
            PpLocation.x = PpLocationAxis;
        else if (PpAxis == 1)
            PpLocation.y = PpLocationAxis;
        else
            PpLocation.z = PpLocationAxis;

        if (PpStartAxis >= PpLocationAxis)
        {
            PpUpDown = true;
            if (!(PpTimer > 0f))
                PpTimer = PpRestTime;
        }

        if (PpLocationAxis >= PpStartAxis + PpTravelDist)
        {
            PpUpDown = false;
            if (!(PpTimer > 0f))
                PpTimer = PpRestTime;
        }

        PpTimer -= 1f;

        if (PpUpDown)
        {
            if (!(PpTimer > 0f))
                PpLocationAxis += PpTravelSpeed;
        }
        else
        {
            if (!(PpTimer > 0f))
                PpLocationAxis -= PpTravelSpeed;
        }
    }

    private void ApplyPingPongPose()
    {
        Vector3 worldPos;
        if (PpUseLocalSpace && PpHasParent)
        {
            Vector3 local = PpLocation;
            Vector3 scaled = new(
                local.x * PpParentScale.x,
                local.y * PpParentScale.y,
                local.z * PpParentScale.z);
            worldPos = PpParentPosition + PpParentRotation * scaled;
        }
        else
        {
            worldPos = PpLocation;
        }

        if ((worldPos - SimPosition).sqrMagnitude > 0.0000001f)
        {
            SimPosition = worldPos;
            if (IsAlive(Body))
                Body.MovePosition(worldPos);
        }
    }

    private static bool IsAlive(Il2CppObjectBase obj)
    {
        return !ReferenceEquals(obj, null) && obj.Pointer != IntPtr.Zero;
    }
}

/// <summary>
/// Runs the preview in its own local physics scene. The game keeps simulating the real
/// scene normally; only this scene is stepped by hand, and only for this scene's objects.
/// </summary>
internal sealed partial class PhysicsSceneSimulator : IDisposable
{
    private const string SceneName = "GolfTrajectoryPreview";

    private const int TraceEverySteps = 20;
    private const int EventCooldownSteps = 4;

    private readonly List<Vector3> _points = new(512);
    private readonly List<SimSample> _trace = new(64);
    private readonly List<SimEvent> _events = new(16);
    private readonly List<HoleZone> _holeZones = new(4);
    private readonly List<EffectZone> _effectZones = new(16);
    private readonly HashSet<IntPtr> _effectComponents = new();
    private readonly List<MotionObject> _motionObjects = new(16);
    private readonly Dictionary<IntPtr, MotionObject> _motionByComponent = new();
    private readonly List<Collider> _solidCopies = new(64);
    private readonly List<Collider> _meshCopies = new(64);
    private readonly List<Collider> _terrainCopies = new(4);

    private Scene _scene;
    private PhysicsScene _physics;
    private GameObject _colliderRoot;
    private GameObject _ballObject;
    private Rigidbody _ballBody;
    private SphereCollider _ballCollider;
    private PhysicMaterial _fallbackMaterial;
    private int _colliderCount;

    private readonly List<Transform> _ballTransforms = new();
    private int _foundCount;
    private int _triggerCount;
    private int _inactiveCount;
    private int _culledCount;
    private int _ballCount;
    private int _unsupportedCount;
    private int _boxCount;
    private int _sphereCount;
    private int _capsuleCount;
    private int _meshCount;
    private int _convexMeshCount;
    private int _terrainCount;
    private int _rigidCount;
    private int _holeCount;
    private int _boosterCount;
    private int _instantCount;
    private int _conveyorCount;
    private int _motionStaticCount;
    private int _motionPingPongCount;
    private int _motionVarSpeedCount;
    private int _motionBasicCount;
    private int _motionObjectCount;
    private float _initialDrag;
    private float _angularDragSlow;
    private float _sandDrag = 8f;
    private float _glueDrag = 8f;
    private float _ballRadius = 0.07f;
    private float _ballMass = 1f;

    public int ColliderCount => _colliderCount;
    public int MotionCount => _motionObjects.Count;
    public int HoleCount => _holeCount;
    public int EffectCount => _effectZones.Count;

    private struct ColliderCandidate
    {
        public Collider Collider;
        public float DistanceSq;
    }

    private readonly List<ColliderCandidate> _candidates = new(512);

    public void Rebuild(Scene gameScene, BallProfile profile, string key, Vector3 anchor)
    {
        CancelPrediction();

        if (!_scene.IsValid())
            CreateScene();

        if (!gameScene.IsValid())
            return;

        ClearColliders();
        _colliderCount = 0;
        _foundCount = 0;
        _triggerCount = 0;
        _inactiveCount = 0;
        _culledCount = 0;
        _ballCount = 0;
        _unsupportedCount = 0;
        _boxCount = 0;
        _sphereCount = 0;
        _capsuleCount = 0;
        _meshCount = 0;
        _convexMeshCount = 0;
        _terrainCount = 0;
        _rigidCount = 0;
        _holeCount = 0;
        _holeZones.Clear();
        ClearPortals();
        _effectZones.Clear();
        _effectComponents.Clear();
        _boosterCount = 0;
        _instantCount = 0;
        _conveyorCount = 0;
        ClearExtraZones();
        _motionObjects.Clear();
        _motionByComponent.Clear();
        _pendingAnimated.Clear();
        _solidCopies.Clear();
        _meshCopies.Clear();
        _terrainCopies.Clear();
        _motionStaticCount = 0;
        _motionPingPongCount = 0;
        _motionVarSpeedCount = 0;
        _motionBasicCount = 0;
        _motionObjectCount = 0;
        _motionAnimatedCount = 0;

        _ballTransforms.Clear();
        var balls = UnityEngine.Object.FindObjectsOfType<BallMovement>();
        if (balls != null)
        {
            for (int i = 0; i < balls.Length; i++)
            {
                var ball = balls[i];
                if (ReferenceEquals(ball, null) || ball.Pointer == IntPtr.Zero)
                    continue;

                try { _ballTransforms.Add(ball.transform); } catch { }
            }
        }

        IndexTeleporterExits();

        // Collect active colliders from all loaded scenes, filter by world AABB distance
        // to the ball so distant holes don't bloat PhysX broadphase, and sort closest first
        // so MaxColliders never drops nearby hole geometry.
        int limit = Mathf.Max(0, TrajectoryConfig.MaxColliders.Value);
        float radius = TrajectoryConfig.ColliderRadius.Value;
        float maxDistSq = radius > 0f ? radius * radius : 0f;
        var colliders = UnityEngine.Object.FindObjectsOfType<Collider>();

        _candidates.Clear();
        if (colliders != null)
        {
            for (int i = 0; i < colliders.Length; i++)
            {
                var collider = colliders[i];
                if (ReferenceEquals(collider, null) || collider.Pointer == IntPtr.Zero)
                    continue;

                if (collider.gameObject.scene.handle == _scene.handle)
                    continue;

                _foundCount++;

                if (!collider.enabled || !collider.gameObject.activeInHierarchy)
                {
                    _inactiveCount++;
                    continue;
                }

                float distSq = 0f;
                try
                {
                    Bounds b = collider.bounds;
                    Vector3 c = b.center;
                    Vector3 e = b.extents;
                    float dx = MathF.Abs(anchor.x - c.x) - e.x;
                    if (dx < 0f) dx = 0f;
                    float dy = MathF.Abs(anchor.y - c.y) - e.y;
                    if (dy < 0f) dy = 0f;
                    float dz = MathF.Abs(anchor.z - c.z) - e.z;
                    if (dz < 0f) dz = 0f;
                    distSq = dx * dx + dy * dy + dz * dz;
                }
                catch { }

                if (maxDistSq > 0f && distSq > maxDistSq)
                {
                    _culledCount++;
                    continue;
                }

                _candidates.Add(new ColliderCandidate { Collider = collider, DistanceSq = distSq });
            }

            _candidates.Sort((a, b) => a.DistanceSq.CompareTo(b.DistanceSq));

            for (int i = 0; i < _candidates.Count && _colliderCount < limit; i++)
            {
                if (TryCopyCollider(_candidates[i].Collider))
                    _colliderCount++;
            }
            _candidates.Clear();
        }

        BakeAnimatedMotions();
        UpdateProfile(profile);

        string matInfo = "none";
        var ballMaterial = profile.Material;
        if (!ReferenceEquals(ballMaterial, null) && ballMaterial.Pointer != IntPtr.Zero)
            matInfo = $"b={ballMaterial.bounciness:F2} f={ballMaterial.dynamicFriction:F2} bc={ballMaterial.bounceCombine}";

        Plugin.Log.LogInfo(
            $"Trajectory: scene '{gameScene.name}' found={_foundCount} copied={_colliderCount} " +
            $"triggers={_triggerCount} inactive={_inactiveCount} culled={_culledCount} balls={_ballCount} unsupported={_unsupportedCount} " +
            $"boxes={_boxCount} spheres={_sphereCount} capsules={_capsuleCount} meshes={_meshCount} convexMeshes={_convexMeshCount} terrains={_terrainCount} rigid={_rigidCount} " +
            $"holes={_holeCount} portals={_portalCount} effects={_effectZones.Count} boosters={_boosterCount} instant={_instantCount} conveyors={_conveyorCount} gravityZones={_gravityZoneCount} targetVel={_targetVelCount} wells={_gravityWellCount} sand={_sandCount} glue={_glueCount} " +
            $"motion={_motionObjects.Count} rotators={_motionStaticCount} pingpong={_motionPingPongCount} varSpeed={_motionVarSpeedCount} basic={_motionBasicCount} objectRot={_motionObjectCount} animated={_motionAnimatedCount} " +
            $"gravity={Physics.gravity} radius={profile.Radius:F3} layer={profile.Layer} " +
            $"rb={profile.HasRigidbody} drag={profile.Drag:F3} angularDrag={profile.AngularDrag:F3} " +
            $"constraints={profile.Constraints} maxAngular={profile.MaxAngularVelocity:F1} " +
            $"com={profile.CenterOfMass} inertia={profile.InertiaTensor} sleep={profile.SleepThreshold:F4} " +
            $"depen={profile.MaxDepenetrationVelocity:F1} cdm={profile.CollisionDetection} " +
            $"kinematic={profile.IsKinematic} useGravity={profile.UseGravity} dt={Time.fixedDeltaTime:F4} " +
            $"mat={matInfo} initDrag={profile.InitialDrag:F2} slowAngDrag={profile.AngularDragSlow:F2} for '{key}'.");
    }

    public void UpdateProfile(BallProfile profile)
    {
        if (!_scene.IsValid() || ReferenceEquals(_ballBody, null) || _ballBody.Pointer == IntPtr.Zero)
            return;

        _ballObject.layer = profile.Layer;
        _ballRadius = Mathf.Max(0.02f, profile.Radius);
        _ballMass = Mathf.Max(0.01f, profile.Mass);
        _ballCollider.radius = _ballRadius;
        _ballCollider.center = profile.Center;
        _ballBody.mass = Mathf.Max(0.01f, profile.Mass);
        _ballBody.drag = Mathf.Max(0f, profile.Drag);
        _ballBody.angularDrag = Mathf.Max(0f, profile.AngularDrag);
        _initialDrag = Mathf.Max(0f, profile.InitialDrag);
        _angularDragSlow = Mathf.Max(0f, profile.AngularDragSlow);
        _sandDrag = Mathf.Max(0f, profile.SandDrag);
        _glueDrag = Mathf.Max(0f, profile.GlueDrag);
        _ballBody.useGravity = profile.UseGravity;
        _ballBody.isKinematic = profile.IsKinematic;
        _ballBody.constraints = profile.Constraints;
        _ballBody.collisionDetectionMode = profile.CollisionDetection;
        _ballBody.interpolation = profile.Interpolation;
        _ballBody.maxAngularVelocity = Mathf.Max(0f, profile.MaxAngularVelocity);
        _ballBody.maxDepenetrationVelocity = Mathf.Max(0f, profile.MaxDepenetrationVelocity);
        // The game keeps its ball awake while it moves. The preview ball has a high
        // real sleepThreshold (~2 m/s equivalent), so it would fall asleep and
        // freeze before the real ball stops. Let it stay awake; the loop stops it.
        _ballBody.sleepThreshold = 0f;
        _ballBody.centerOfMass = profile.CenterOfMass;
        _ballBody.detectCollisions = profile.DetectCollisions;

        if (profile.InertiaTensor.sqrMagnitude > 0f)
        {
            _ballBody.inertiaTensor = profile.InertiaTensor;
            _ballBody.inertiaTensorRotation = profile.InertiaTensorRotation;
        }

        var material = profile.Material;
        if (ReferenceEquals(material, null) || material.Pointer == IntPtr.Zero)
            material = FallbackMaterial();

        _ballCollider.sharedMaterial = material;
    }

    /// <summary>
    /// Reference path: the original simulation, unchanged. Simulate in the fast file
    /// runs this against the fast path when verification is on.
    /// </summary>
    private TrajectoryResult SimulateLegacy(Vector3 origin, Vector3 velocity, float step, float maxSeconds)
    {
        if (!_scene.IsValid() || ReferenceEquals(_ballBody, null) || _ballBody.Pointer == IntPtr.Zero)
            return TrajectoryResult.Empty;

        step = Mathf.Clamp(step, 0.002f, 0.05f);
        int maxSteps = Mathf.Clamp(
            Mathf.CeilToInt(maxSeconds / step),
            1,
            Mathf.Max(1, TrajectoryConfig.MaxSteps.Value));
        int maxPoints = Mathf.Max(2, TrajectoryConfig.MaxPoints.Value);

        _points.Clear();
        _points.Add(origin);
        _trace.Clear();
        _events.Clear();

        _ballBody.velocity = Vector3.zero;
        _ballBody.angularVelocity = Vector3.zero;
        _ballBody.position = origin;
        _ballBody.rotation = Quaternion.identity;
        _ballBody.WakeUp();
        _ballBody.velocity = velocity;

        for (int z = 0; z < _effectZones.Count; z++)
        {
            _effectZones[z].Inside = false;
            _effectZones[z].WellOuterTime = 0f;
        }
        ResetPortalZones();
        int teleports = 0;

        int stillFrames = 0;
        int lastEventStep = -EventCooldownSteps;
        float simulated = 0f;
        bool stopped = false;
        bool inHole = false;

        // Some scenes run with global gravity at zero. Keep the preview physical.
        Vector3 gravity = Physics.gravity;
        bool manualGravity = gravity.sqrMagnitude < 0.01f;
        if (manualGravity)
            gravity = new Vector3(0f, -9.81f, 0f);

        // Each IL2CPP Rigidbody call costs real time in this loop: keep the
        // velocity in a local and only write drag values when they change.
        Vector3 currentVelocity = velocity;
        Vector3 currentPosition = origin;
        float currentAngDrag = float.NaN;
        float baseDrag = Mathf.Max(0f, _initialDrag);
        float currentDrag = baseDrag;
        _ballBody.drag = baseDrag;

        for (int i = 0; i < maxSteps; i++)
        {
            bool velocityChanged = false;
            if (manualGravity)
            {
                currentVelocity += gravity * step;
                velocityChanged = true;
            }

            // Continuous effects (boosters, conveyors, gravity zones, target velocity volumes, black holes, sand/glue)
            // affect the ball every physics step while it overlaps their collider.
            bool capturedByWell = false;
            bool inSand = false;
            bool inGlue = false;
            if (_effectZones.Count > 0)
            {
                int gravZoneHits = 0;
                float gravDefScaleSum = 0f;
                float gravArtX = 0f, gravArtY = 0f, gravArtZ = 0f;
                for (int z = 0; z < _effectZones.Count; z++)
                {
                    var zone = _effectZones[z];
                    if (zone.Kind == EffectKind.InstantBooster)
                        continue;

                    if (zone.Kind == EffectKind.GravityWell)
                    {
                        if (ApplyGravityWell(zone, currentPosition, ref currentVelocity, step, 1f / _ballMass, out bool wellCaptured))
                        {
                            if (wellCaptured)
                                capturedByWell = true;
                            velocityChanged = true;
                        }
                        continue;
                    }

                    if (!OverlapsZone(zone, currentPosition, _ballRadius))
                        continue;

                    if (zone.Kind == EffectKind.SandBank)
                    {
                        inSand = true;
                        continue;
                    }

                    if (zone.Kind == EffectKind.StickyGlue)
                    {
                        inGlue = true;
                        continue;
                    }

                    if (zone.Kind == EffectKind.GravityChangeZone)
                    {
                        gravZoneHits++;
                        gravDefScaleSum += zone.Speed;
                        gravArtX += zone.Force.x;
                        gravArtY += zone.Force.y;
                        gravArtZ += zone.Force.z;
                        continue;
                    }

                    currentVelocity = ApplyContinuousEffect(zone, currentPosition, currentVelocity, step, out bool unusedCaptured);
                    if (unusedCaptured)
                        capturedByWell = true;
                    velocityChanged = true;
                }

                if (gravZoneHits > 0)
                {
                    float cancel = gravDefScaleSum / gravZoneHits - 1f;
                    currentVelocity.x += (gravity.x * cancel + gravArtX) * step;
                    currentVelocity.y += (gravity.y * cancel + gravArtY) * step;
                    currentVelocity.z += (gravity.z * cancel + gravArtZ) * step;
                    velocityChanged = true;
                }
            }

            if (capturedByWell)
                break;

            if (velocityChanged)
                _ballBody.velocity = currentVelocity;

            float targetDrag = baseDrag + (inSand ? _sandDrag : 0f) + (inGlue ? _glueDrag : 0f);
            if (targetDrag != currentDrag)
            {
                _ballBody.drag = targetDrag;
                currentDrag = targetDrag;
            }

            // Measured from real shots: linear drag stays at initialDrag. Angular
            // drag is 1.0 above 1 m/s, then rises as the ball slows:
            // angularDrag = anglularDragToSlow * (1 - clamp(speed, 0.1, 1))^2.
            float speedNow = currentVelocity.magnitude;
            float angDrag;
            if (speedNow >= 1f)
            {
                angDrag = 1f;
            }
            else
            {
                float s = Mathf.Clamp(speedNow, 0.1f, 1f);
                float x = 1f - s;
                angDrag = _angularDragSlow * x * x;
            }

            if (angDrag != currentAngDrag)
            {
                _ballBody.angularDrag = angDrag;
                currentAngDrag = angDrag;
            }

            for (int m = 0; m < _motionObjects.Count; m++)
            {
                var motion = _motionObjects[m];
                if (!Alive(motion.SourceTransform))
                    continue;
                try { motion.StepLegacy(step); } catch { }
            }

            Vector3 velocityBefore = currentVelocity;
            _physics.Simulate(step);
            simulated += step;

            Vector3 position = _ballBody.position;
            currentPosition = position;
            Vector3 velocityAfter = _ballBody.velocity;
            currentVelocity = velocityAfter;

            // Instant boosters fire once when the ball enters their trigger.
            if (_effectZones.Count > 0)
            {
                bool instantChanged = false;
                for (int z = 0; z < _effectZones.Count; z++)
                {
                    var zone = _effectZones[z];
                    if (zone.Kind != EffectKind.InstantBooster)
                        continue;

                    bool overlaps = zone.Shape.Overlaps(position, _ballRadius);
                    if (overlaps && !zone.Inside)
                    {
                        float currentSpeed = currentVelocity.magnitude;
                        float newSpeed = Mathf.Max(zone.Speed, currentSpeed);
                        currentVelocity = zone.Direction * newSpeed;
                        _ballBody.velocity = currentVelocity;

                        if (zone.ModifyAngular)
                        {
                            float angularSpeed = Mathf.Max(_ballBody.angularVelocity.magnitude, newSpeed);
                            _ballBody.angularVelocity = zone.AngularDirection * angularSpeed;
                        }

                        instantChanged = true;
                    }

                    zone.Inside = overlaps;
                }

                if (instantChanged)
                    velocityAfter = currentVelocity;
            }

            if (_portalZones.Count > 0)
            {
                Vector3 lastRecorded = _points[_points.Count - 1];
                if (TryApplyPortalZones(ref position, ref currentVelocity, ref lastRecorded, ref teleports))
                {
                    currentPosition = position;
                    velocityAfter = currentVelocity;
                }
            }

            float speed = velocityAfter.magnitude;

            // Diagnostic trace: sampled state plus notable velocity changes (impacts).
            if (i % TraceEverySteps == 0)
                _trace.Add(new SimSample(simulated, position, velocityAfter, _ballBody.angularVelocity));

            if (i - lastEventStep >= EventCooldownSteps && (velocityAfter - velocityBefore).sqrMagnitude > 9f)
            {
                _events.Add(new SimEvent(simulated, position, velocityAfter - velocityBefore));
                lastEventStep = i;
            }

            if ((position - _points[_points.Count - 1]).sqrMagnitude >= 0.0025f)
                _points.Add(position);

            // The game captures the ball and completes the hole on the first touch of
            // a hole detector trigger. Stop the preview there.
            if (_holeZones.Count > 0)
            {
                for (int z = 0; z < _holeZones.Count; z++)
                {
                    if (_holeZones[z].Overlaps(position, _ballRadius))
                    {
                        inHole = true;
                        break;
                    }
                }

                if (inHole)
                    break;
            }

            if (position.y < origin.y - 80f)
                break;

            // Ignore the first steps: a fresh body can read as still before gravity acts.
            if (i > 6 && speed < 0.08f)
            {
                if (++stillFrames >= 10)
                {
                    stopped = true;
                    break;
                }
            }
            else
            {
                stillFrames = 0;
            }

            if (_points.Count >= maxPoints)
                break;
        }

        Vector3 end = _points[_points.Count - 1];
        return new TrajectoryResult(_points.ToArray(), end, simulated, stopped, inHole, _trace.ToArray(), _events.ToArray());
    }

    public void Dispose()
    {
        CancelPrediction();

        if (!ReferenceEquals(_fallbackMaterial, null) && _fallbackMaterial.Pointer != IntPtr.Zero)
            UnityEngine.Object.DestroyImmediate(_fallbackMaterial);

        if (_scene.IsValid() && _scene.isLoaded)
            SceneManager.UnloadSceneAsync(_scene);

        _scene = default;
        _ballBody = null;
        _ballCollider = null;
        _ballObject = null;
        _colliderRoot = null;
    }

    private void CreateScene()
    {
        var previous = SceneManager.GetActiveScene();
        var parameters = new CreateSceneParameters { localPhysicsMode = LocalPhysicsMode.Physics3D };
        _scene = SceneManager.CreateScene(SceneName, parameters);

        // Never steal the active scene: the game reads it for hole logic.
        if (previous.IsValid())
            SceneManager.SetActiveScene(previous);

        _physics = PhysicsSceneExtensions.GetPhysicsScene(_scene);

        _colliderRoot = NewObjectInScene("Colliders");
        _ballObject = NewObjectInScene("Ball");

        _ballBody = _ballObject.AddComponent<Rigidbody>();
        _ballBody.useGravity = true;
        _ballBody.interpolation = RigidbodyInterpolation.None;
        _ballBody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        _ballCollider = _ballObject.AddComponent<SphereCollider>();
    }

    private GameObject NewObjectInScene(string name)
    {
        var go = new GameObject(name);
        go.hideFlags = HideFlags.HideAndDontSave;
        SceneManager.MoveGameObjectToScene(go, _scene);
        return go;
    }

    private void ClearColliders()
    {
        var children = new List<GameObject>();
        var rootTransform = _colliderRoot.transform;

        for (int i = 0; i < rootTransform.childCount; i++)
            children.Add(rootTransform.GetChild(i).gameObject);

        foreach (var child in children)
            UnityEngine.Object.DestroyImmediate(child);
    }

    private bool TryCopyCollider(Collider source)
    {
        try
        {
            if (ReferenceEquals(source, null) || source.Pointer == IntPtr.Zero)
                return false;

            var transform = source.transform;

            TryAddEffectZone(source, transform);
            TryAddPortalZone(source, transform);

            // BallMovement completes the hole when it enters any trigger or touches any
            // solid collider whose GameObject has the "Hole" tag.
            bool isHole = HasHoleTag(source);

            if (source.isTrigger)
            {
                _triggerCount++;
                if (isHole && TryAddHoleZone(source, transform))
                    _holeCount++;
                return false;
            }

            // Balls are not level geometry; the preview ball must not hit them.
            if (IsBallCollider(transform))
            {
                _ballCount++;
                return false;
            }
            var go = NewObjectInScene("c");
            go.transform.SetParent(_colliderRoot.transform, true);
            go.transform.SetPositionAndRotation(transform.position, transform.rotation);
            go.transform.localScale = transform.lossyScale;
            go.layer = source.gameObject.layer;

            Collider copy = null;

            // IL2CPP hands back a base Collider proxy, so a type switch never matches.
            // TryCast asks the native object for its real type.
            var box = source.TryCast<BoxCollider>();
            if (Alive(box))
            {
                var c = go.AddComponent<BoxCollider>();
                c.center = box.center;
                c.size = box.size;
                copy = c;
                _boxCount++;
            }
            else
            {
                var sphere = source.TryCast<SphereCollider>();
                if (Alive(sphere))
                {
                    var c = go.AddComponent<SphereCollider>();
                    c.center = sphere.center;
                    c.radius = sphere.radius;
                    copy = c;
                    _sphereCount++;
                }
                else
                {
                    var capsule = source.TryCast<CapsuleCollider>();
                    if (Alive(capsule))
                    {
                        var c = go.AddComponent<CapsuleCollider>();
                        c.center = capsule.center;
                        c.radius = capsule.radius;
                        c.height = capsule.height;
                        c.direction = capsule.direction;
                        copy = c;
                        _capsuleCount++;
                    }
                    else
                    {
                        var mesh = source.TryCast<MeshCollider>();
                        if (Alive(mesh) && Alive(mesh.sharedMesh))
                        {
                            var c = go.AddComponent<MeshCollider>();
                            c.sharedMesh = mesh.sharedMesh;
                            // Keep the real collider type. A convex MeshCollider is a solid
                            // hull; a non-convex copy is a thin open shell, and the ball
                            // bounces differently on ramps and other hulls.
                            c.convex = mesh.convex;
                            copy = c;
                            _meshCount++;
                            if (mesh.convex)
                                _convexMeshCount++;
                        }
                        else
                        {
                            var terrainCollider = source.TryCast<TerrainCollider>();
                            if (Alive(terrainCollider) && Alive(terrainCollider.terrainData))
                            {
                                var terrainGo = Terrain.CreateTerrainGameObject(terrainCollider.terrainData);
                                terrainGo.transform.SetParent(_colliderRoot.transform, true);
                                terrainGo.transform.SetPositionAndRotation(transform.position, transform.rotation);
                                terrainGo.transform.localScale = transform.lossyScale;
                                terrainGo.layer = source.gameObject.layer;

                                var terrain = terrainGo.GetComponent<Terrain>();
                                if (Alive(terrain))
                                    terrain.enabled = false;

                                var c = terrainGo.GetComponent<TerrainCollider>();
                                if (Alive(c))
                                {
                                    copy = c;
                                    _terrainCount++;
                                }
                            }
                        }
                    }
                }
            }

            if (copy == null)
            {
                _unsupportedCount++;
                UnityEngine.Object.DestroyImmediate(go);
                return false;
            }

            copy.sharedMaterial = source.sharedMaterial;

            if (Alive(copy.TryCast<MeshCollider>()))
                _meshCopies.Add(copy);
            else if (Alive(copy.TryCast<TerrainCollider>()))
                _terrainCopies.Add(copy);
            else
                _solidCopies.Add(copy);

            if (isHole && TryAddHoleZone(source, transform))
                _holeCount++;

            if (copy.gameObject.Pointer == go.Pointer)
            {
                var motion = FindOrCreateMotion(transform);
                if (motion != null)
                {
                    try
                    {
                        Quaternion inverse = Quaternion.Inverse(motion.RootRotation);
                        Vector3 localPos = inverse * (transform.position - motion.RootPosition);
                        Quaternion localRot = inverse * transform.rotation;
                        go.transform.SetParent(motion.Root.transform, false);
                        go.transform.localPosition = localPos;
                        go.transform.localRotation = localRot;
                        go.transform.localScale = transform.lossyScale;

                        // Bounding sphere around the mover root, used to skip body
                        // writes while the ball is too far away to touch this mover.
                        Bounds bounds = source.bounds;
                        Vector3 offset = bounds.center - motion.RootPosition;
                        float reach = offset.magnitude + bounds.extents.magnitude;
                        if (reach > motion.ReachRadius)
                            motion.ReachRadius = reach;
                    }
                    catch
                    {
                        // A missing moving root must not drop the collider copy.
                    }
                }
                else
                {
                    RegisterAnimatedCandidate(transform, source, go);
                }
            }

            try
            {
                var attached = source.attachedRigidbody;
                if (!ReferenceEquals(attached, null) && attached.Pointer != IntPtr.Zero)
                    _rigidCount++;
            }
            catch
            {
                // Diagnostic only.
            }

            return true;
        }
        catch
        {
            _unsupportedCount++;
            return false;
        }
    }

    private static bool Alive(Il2CppObjectBase obj)
    {
        return !ReferenceEquals(obj, null) && obj.Pointer != IntPtr.Zero;
    }

    private MotionObject CreateMotionBase(MotionKind kind, IntPtr componentPtr, Transform owner)
    {
        Vector3 pos = owner.position;
        Quaternion rot = owner.rotation;

        var node = NewObjectInScene("m");
        node.transform.SetParent(_colliderRoot.transform, false);
        node.transform.localScale = new Vector3(1f, 1f, 1f);
        node.transform.SetPositionAndRotation(pos, rot);
        node.layer = owner.gameObject.layer;

        var body = node.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        body.interpolation = RigidbodyInterpolation.None;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        body.mass = 1f;
        body.position = pos;
        body.rotation = rot;

        var motion = new MotionObject
        {
            Kind = kind,
            SourceTransform = owner,
            Root = node,
            Body = body,
            RootPosition = pos,
            RootRotation = rot,
            SimPosition = pos,
            SimRotation = rot,
        };
        _motionObjects.Add(motion);
        _motionByComponent[componentPtr] = motion;
        return motion;
    }

    private MotionObject CreateStaticRotatorMotion(StaticRotator rotator, Transform owner)
    {
        var motion = CreateMotionBase(MotionKind.StaticRotator, rotator.Pointer, owner);
        motion.Rotator = rotator;

        Vector3 raw = new(rotator.rotSpeedX, rotator.rotSpeedY, rotator.rotSpeedZ);
        bool hasRigidbody = false;
        try
        {
            var rb = owner.gameObject.GetComponent<Rigidbody>();
            hasRigidbody = Alive(rb);
        }
        catch
        {
            // Treat as transform mode when the Rigidbody lookup fails.
        }

        if (hasRigidbody)
        {
            // StaticRotator.Awake: Rigidbody mode normalizes rotSpeed and uses
            // maxVel (or 1) as radians per second.
            float length = raw.magnitude;
            Vector3 direction = length > 0.00001f ? raw * (1f / length) : Vector3.zero;
            float speed = rotator.maxVel == 0f ? 1f : rotator.maxVel;
            motion.AngularDegPerSec = direction * (speed * 57.29578f);
        }
        else
        {
            motion.AngularDegPerSec = raw;
        }

        _motionStaticCount++;
        return motion;
    }

    private MotionObject CreatePingPongMotion(PingPongMotion pingPong, Transform owner)
    {
        var motion = CreateMotionBase(MotionKind.PingPongMotion, pingPong.Pointer, owner);
        motion.PingPong = pingPong;
        _motionPingPongCount++;
        return motion;
    }

    private MotionObject CreateVariableSpeedMotion(VariableSpeedRotation rotator, Transform owner)
    {
        var motion = CreateMotionBase(MotionKind.VariableSpeedRotation, rotator.Pointer, owner);
        motion.BaseSpeed = new Vector3(rotator.baseRotSpeedX, rotator.baseRotSpeedY, rotator.baseRotSpeedZ);
        motion.MaxSpeed = new Vector3(rotator.maxRotSpeedX, rotator.maxRotSpeedY, rotator.maxRotSpeedZ);
        motion.SlowDownInterval = new Vector3(rotator.slowDownIntervalAngleX, rotator.slowDownIntervalAngleY, rotator.slowDownIntervalAngleZ);
        _motionVarSpeedCount++;
        return motion;
    }

    private MotionObject CreateBasicRotateMotion(BasicRotate rotator, Transform owner)
    {
        var motion = CreateMotionBase(MotionKind.BasicRotate, rotator.Pointer, owner);
        motion.BasicEulerPerStep = new Vector3(rotator.xRotate, rotator.yRotate, rotator.zRotate);
        motion.BasicDelta = Quaternion.Euler(rotator.xRotate, rotator.yRotate, rotator.zRotate);
        _motionBasicCount++;
        return motion;
    }

    private MotionObject CreateObjectRotationMotion(ObjectRotation rotator, Transform owner)
    {
        var motion = CreateMotionBase(MotionKind.ObjectRotation, rotator.Pointer, owner);
        motion.AngularDegPerSec = rotator.rotationAxis * rotator.rotationSpeed;
        _motionObjectCount++;
        return motion;
    }

    private MotionObject FindOrCreateMotion(Transform colliderTransform)
    {
        try
        {
            Transform owner = colliderTransform;
            for (int depth = 0; depth < 8 && !ReferenceEquals(owner, null) && owner.Pointer != IntPtr.Zero; depth++)
            {
                var go = owner.gameObject;

                var rotator = go.GetComponent<StaticRotator>();
                if (Alive(rotator) && rotator.enabled)
                    return GetOrCreateMotion(rotator.Pointer, owner,
                        () => CreateStaticRotatorMotion(rotator, owner));

                var pingPong = go.GetComponent<PingPongMotion>();
                if (Alive(pingPong) && pingPong.enabled)
                    return GetOrCreateMotion(pingPong.Pointer, owner,
                        () => CreatePingPongMotion(pingPong, owner));

                var variable = go.GetComponent<VariableSpeedRotation>();
                if (Alive(variable) && variable.enabled)
                    return GetOrCreateMotion(variable.Pointer, owner,
                        () => CreateVariableSpeedMotion(variable, owner));

                var basic = go.GetComponent<BasicRotate>();
                if (Alive(basic) && basic.enabled)
                    return GetOrCreateMotion(basic.Pointer, owner,
                        () => CreateBasicRotateMotion(basic, owner));

                var objectRot = go.GetComponent<ObjectRotation>();
                if (Alive(objectRot) && objectRot.enabled)
                    return GetOrCreateMotion(objectRot.Pointer, owner,
                        () => CreateObjectRotationMotion(objectRot, owner));

                owner = owner.parent;
            }
        }
        catch
        {
            // A broken motion component must not stop the collider copy.
        }

        return null;
    }

    private MotionObject GetOrCreateMotion(IntPtr pointer, Transform owner, Func<MotionObject> create)
    {
        if (_motionByComponent.TryGetValue(pointer, out var existing))
            return existing;
        return create();
    }

    private static bool OverlapsZone(EffectZone zone, Vector3 position, float ballRadius)
    {
        if (!zone.Shape.Overlaps(position, ballRadius))
            return false;

        if (!ReferenceEquals(zone.ExactCollider, null) && zone.ExactCollider.Pointer != IntPtr.Zero)
        {
            Vector3 closest = zone.ExactCollider.ClosestPoint(position);
            float dx = closest.x - position.x;
            float dy = closest.y - position.y;
            float dz = closest.z - position.z;
            return dx * dx + dy * dy + dz * dz <= ballRadius * ballRadius;
        }

        return true;
    }

    private Vector3 ApplyContinuousEffect(EffectZone zone, Vector3 position, Vector3 velocity, float step, out bool capturedByWell)
    {
        capturedByWell = false;
        float invMass = 1f / _ballMass;
        if (zone.Kind == EffectKind.Booster)
        {
            float k = step * invMass;
            velocity.x += zone.Force.x * k;
            velocity.y += zone.Force.y * k;
            velocity.z += zone.Force.z * k;
            return velocity;
        }

        if (zone.Kind == EffectKind.GravityChangeZone)
        {
            velocity.x += zone.Force.x * step;
            velocity.y += zone.Force.y * step;
            velocity.z += zone.Force.z * step;
            return velocity;
        }

        if (zone.Kind == EffectKind.TargetVelocityVolume)
            return ApplyTargetVelocityVolume(zone, velocity, step);

        if (zone.Kind == EffectKind.GravityWell)
        {
            ApplyGravityWell(zone, position, ref velocity, step, invMass, out capturedByWell);
            return velocity;
        }

        float fx, fy, fz;
        if (zone.RotateForce)
        {
            SimMath.Rotate(in zone.Rotation, zone.Force.x, zone.Force.y, zone.Force.z, out fx, out fy, out fz);
        }
        else
        {
            fx = zone.Force.x;
            fy = zone.Force.y;
            fz = zone.Force.z;
        }

        if (zone.Gradual)
        {
            fx *= step;
            fy *= step;
            fz *= step;
        }
        else if (MathF.Abs(zone.Divide) > 0.0001f)
        {
            float invDiv = 1f / zone.Divide;
            fx += velocity.x * invDiv;
            fy += velocity.y * invDiv;
            fz += velocity.z * invDiv;
        }

        if (zone.Local)
        {
            Quaternion rot = _ballBody.rotation;
            SimMath.Rotate(in rot, fx, fy, fz, out fx, out fy, out fz);
        }

        velocity.x += fx * invMass;
        velocity.y += fy * invMass;
        velocity.z += fz * invMass;
        return velocity;
    }

    private void TryAddEffectZone(Collider source, Transform colliderTransform)
    {
        try
        {
            Transform owner = colliderTransform;
            for (int depth = 0; depth <= 2 && !ReferenceEquals(owner, null) && owner.Pointer != IntPtr.Zero; depth++)
            {
                var go = owner.gameObject;

                var booster = go.GetComponent<Booster>();
                if (Alive(booster))
                {
                    AddBoosterZone(booster, owner, source, colliderTransform);
                    return;
                }

                var instant = go.GetComponent<InstantBooster>();
                if (Alive(instant))
                {
                    AddInstantBoosterZone(instant, owner, source, colliderTransform);
                    return;
                }

                var conveyor = go.GetComponent<ConveyorBelt_LevelEditor>();
                if (Alive(conveyor))
                {
                    AddConveyorBeltLevelEditorZone(conveyor, owner, source, colliderTransform);
                    return;
                }

                var legacy = go.GetComponent<ConveyorBelt>();
                if (Alive(legacy))
                {
                    AddLegacyConveyorBeltZone(legacy, source, colliderTransform);
                    return;
                }

                if (TryAddExtraEffectZone(go, owner, source, colliderTransform))
                    return;

                owner = owner.parent;
            }
        }
        catch
        {
            // A broken or unloaded component must not break the preview build.
        }
    }

    private void AddBoosterZone(Booster booster, Transform owner, Collider source, Transform colliderTransform)
    {
        if (!source.isTrigger)
            return;
        if (!booster.enabled || !_effectComponents.Add(booster.Pointer))
            return;
        if (!TryMakeZoneShape(source, colliderTransform, out var shape))
            return;

        Vector3 force = booster.m_Force;
        bool global = (int)booster.m_DirectionType == 1;
        if (!global)
            force = owner.rotation * force;

        _effectZones.Add(new EffectZone
        {
            Kind = EffectKind.Booster,
            Shape = shape,
            Force = force,
        });
        _boosterCount++;
    }

    private void AddInstantBoosterZone(InstantBooster booster, Transform owner, Collider source, Transform colliderTransform)
    {
        if (!source.isTrigger)
            return;
        if (!booster.enabled || !_effectComponents.Add(booster.Pointer))
            return;
        if (!TryMakeZoneShape(source, colliderTransform, out var shape))
            return;

        Vector3 direction = booster.m_Direction;
        bool global = (int)booster.m_DirectionType == 1;
        if (!global)
            direction = owner.rotation * direction;

        float length = direction.magnitude;
        if (length > 0.00001f)
            direction = direction * (1f / length);
        else
            direction = Vector3.zero;

        Vector3 angular = ZoneCross(Vector3.up, direction);
        float angularLength = angular.magnitude;
        if (angularLength > 0.00001f)
            angular = angular * (1f / angularLength);
        else
            angular = Vector3.zero;

        _effectZones.Add(new EffectZone
        {
            Kind = EffectKind.InstantBooster,
            Shape = shape,
            Direction = direction,
            AngularDirection = angular,
            Speed = booster.m_Speed,
            ModifyAngular = booster.m_ModifyAngularVelocityDirection,
        });
        _instantCount++;
    }

    private void AddConveyorBeltLevelEditorZone(ConveyorBelt_LevelEditor conveyor, Transform owner, Collider source, Transform colliderTransform)
    {
        if (!conveyor.enabled || !_effectComponents.Add(conveyor.Pointer))
            return;
        if (!TryMakeZoneShape(source, colliderTransform, out var shape))
            return;

        bool rotate = conveyor.m_useObjectsRotation;
        Quaternion rotation = Quaternion.identity;
        if (rotate)
        {
            var parent = owner.parent;
            if (!ReferenceEquals(parent, null) && parent.Pointer != IntPtr.Zero)
                rotation = parent.localRotation;
        }

        _effectZones.Add(new EffectZone
        {
            Kind = EffectKind.ConveyorBelt,
            Shape = shape,
            Force = conveyor.m_force,
            Rotation = rotation,
            RotateForce = rotate,
            Local = conveyor.m_local,
            Gradual = conveyor.m_gradualForce,
            Divide = conveyor.m_divideCurVelocityBy,
        });
        _conveyorCount++;
    }

    private void AddLegacyConveyorBeltZone(ConveyorBelt conveyor, Collider source, Transform colliderTransform)
    {
        if (!conveyor.enabled || !_effectComponents.Add(conveyor.Pointer))
            return;
        if (!TryMakeZoneShape(source, colliderTransform, out var shape))
            return;

        _effectZones.Add(new EffectZone
        {
            Kind = EffectKind.LegacyConveyorBelt,
            Shape = shape,
            Force = conveyor.force,
            Local = conveyor.local,
            Gradual = conveyor.gradualForce,
            Divide = conveyor.divideCurVelocityBy,
        });
        _conveyorCount++;
    }

    private bool TryMakeZoneShape(Collider source, Transform transform, out ZoneShape shape)
    {
        shape = default;
        try
        {
            Vector3 scale = transform.lossyScale;
            Quaternion rotation = transform.rotation;
            Vector3 position = transform.position;

            var box = source.TryCast<BoxCollider>();
            if (Alive(box))
            {
                Vector3 center = box.center;
                Vector3 local = new Vector3(center.x * scale.x, center.y * scale.y, center.z * scale.z);
                Vector3 size = box.size;
                Vector3 half = new Vector3(
                    Mathf.Abs(size.x * scale.x),
                    Mathf.Abs(size.y * scale.y),
                    Mathf.Abs(size.z * scale.z)) * 0.5f;
                shape = ZoneShape.Box(position + rotation * local, rotation, half);
                return true;
            }

            var sphere = source.TryCast<SphereCollider>();
            if (Alive(sphere))
            {
                Vector3 center = sphere.center;
                Vector3 local = new Vector3(center.x * scale.x, center.y * scale.y, center.z * scale.z);
                float maxScale = Mathf.Max(Mathf.Abs(scale.x), Mathf.Max(Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
                shape = ZoneShape.Sphere(position + rotation * local, Mathf.Abs(sphere.radius) * maxScale);
                return true;
            }

            var capsule = source.TryCast<CapsuleCollider>();
            if (Alive(capsule))
            {
                Vector3 center = capsule.center;
                Vector3 local = new Vector3(center.x * scale.x, center.y * scale.y, center.z * scale.z);
                Vector3 localAxis = capsule.direction == 0 ? new Vector3(1f, 0f, 0f) :
                                    capsule.direction == 1 ? new Vector3(0f, 1f, 0f) :
                                    new Vector3(0f, 0f, 1f);
                float radiusScale;
                float heightScale;
                if (capsule.direction == 0)
                {
                    radiusScale = Mathf.Max(Mathf.Abs(scale.y), Mathf.Abs(scale.z));
                    heightScale = Mathf.Abs(scale.x);
                }
                else if (capsule.direction == 1)
                {
                    radiusScale = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
                    heightScale = Mathf.Abs(scale.y);
                }
                else
                {
                    radiusScale = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y));
                    heightScale = Mathf.Abs(scale.z);
                }

                float radius = Mathf.Abs(capsule.radius) * radiusScale;
                float height = Mathf.Max(Mathf.Abs(capsule.height) * heightScale, radius * 2f);
                Vector3 axis = (rotation * localAxis).normalized;
                shape = ZoneShape.Capsule(position + rotation * local, axis, radius, Mathf.Max(0f, height * 0.5f - radius));
                return true;
            }

            Bounds bounds = source.bounds;
            shape = ZoneShape.Box(bounds.center, Quaternion.identity, bounds.extents);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static Vector3 ZoneCross(Vector3 a, Vector3 b)
    {
        return new Vector3(
            a.y * b.z - a.z * b.y,
            a.z * b.x - a.x * b.z,
            a.x * b.y - a.y * b.x);
    }

    private static bool HasHoleTag(Collider source)
    {
        try
        {
            return source.CompareTag("Hole");
        }
        catch
        {
            return false;
        }
    }

    private bool TryAddHoleZone(Collider source, Transform transform)
    {
        try
        {
            Vector3 scale = transform.lossyScale;
            Quaternion rotation = transform.rotation;
            Vector3 position = transform.position;

            var box = source.TryCast<BoxCollider>();
            if (Alive(box))
            {
                Vector3 center = box.center;
                Vector3 local = new Vector3(center.x * scale.x, center.y * scale.y, center.z * scale.z);
                Vector3 size = box.size;
                Vector3 half = new Vector3(
                    Mathf.Abs(size.x * scale.x),
                    Mathf.Abs(size.y * scale.y),
                    Mathf.Abs(size.z * scale.z)) * 0.5f;
                _holeZones.Add(HoleZone.Box(position + rotation * local, rotation, half));
                return true;
            }

            var sphere = source.TryCast<SphereCollider>();
            if (Alive(sphere))
            {
                Vector3 center = sphere.center;
                Vector3 local = new Vector3(center.x * scale.x, center.y * scale.y, center.z * scale.z);
                float maxScale = Mathf.Max(Mathf.Abs(scale.x), Mathf.Max(Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
                _holeZones.Add(HoleZone.Sphere(position + rotation * local, Mathf.Abs(sphere.radius) * maxScale));
                return true;
            }

            // Mesh and capsule detectors: use the trigger's world bounds.
            Bounds bounds = source.bounds;
            _holeZones.Add(HoleZone.Box(bounds.center, Quaternion.identity, bounds.extents));
            return true;
        }
        catch
        {
            return false;
        }
    }

    private bool IsBallCollider(Transform transform)
    {
        while (!ReferenceEquals(transform, null) && transform.Pointer != IntPtr.Zero)
        {
            for (int i = 0; i < _ballTransforms.Count; i++)
            {
                if (_ballTransforms[i].Pointer == transform.Pointer)
                    return true;
            }

            transform = transform.parent;
        }

        return false;
    }

    private PhysicMaterial FallbackMaterial()
    {
        if (!ReferenceEquals(_fallbackMaterial, null) && _fallbackMaterial.Pointer != IntPtr.Zero)
            return _fallbackMaterial;

        _fallbackMaterial = new PhysicMaterial
        {
            bounciness = TrajectoryConfig.FallbackBounciness.Value,
            dynamicFriction = TrajectoryConfig.FallbackFriction.Value,
            staticFriction = TrajectoryConfig.FallbackFriction.Value,
            bounceCombine = PhysicMaterialCombine.Maximum,
            frictionCombine = PhysicMaterialCombine.Average,
        };

        return _fallbackMaterial;
    }
}
