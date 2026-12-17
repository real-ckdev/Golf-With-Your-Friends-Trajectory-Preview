using System;
using System.Collections.Generic;
using UnityEngine;

namespace GolfTrajectory.Simulation;

/// <summary>
/// A portal or teleporter trigger from the real level. Entering it moves the ball
/// to the linked exit and either zeroes or rotates its velocity to match the exit.
/// </summary>
internal sealed class PortalZone
{
    public ZoneShape Shape;
    public Vector3 Destination;
    public Quaternion DeltaRotation;
    public bool ResetVelocity;
    public bool RotateVelocity;
    public bool Inside;
}

internal sealed partial class PhysicsSceneSimulator
{
    private const int MaxTeleportsPerShot = 16;

    private readonly List<PortalZone> _portalZones = new(8);
    private readonly HashSet<IntPtr> _portalColliders = new();
    private readonly Dictionary<int, Transform> _teleporterExitsById = new();
    private int _portalCount;

    private void ClearPortals()
    {
        _portalZones.Clear();
        _portalColliders.Clear();
        _teleporterExitsById.Clear();
        _portalCount = 0;
    }

    private void IndexTeleporterExits()
    {
        try
        {
            var exits = UnityEngine.Object.FindObjectsOfType<TeleporterExit>();
            if (exits == null)
                return;

            for (int i = 0; i < exits.Length; i++)
            {
                var exit = exits[i];
                if (!Alive(exit))
                    continue;

                try
                {
                    if (!exit.gameObject.activeInHierarchy)
                        continue;

                    int id = exit.GetID();
                    if (!_teleporterExitsById.ContainsKey(id))
                        _teleporterExitsById[id] = exit.transform;
                }
                catch { }
            }
        }
        catch { }
    }

    private void TryAddPortalZone(Collider source, Transform colliderTransform)
    {
        if (!source.isTrigger)
            return;

        try
        {
            Transform owner = colliderTransform;
            for (int depth = 0; depth <= 2 && Alive(owner); depth++)
            {
                var go = owner.gameObject;

                var teleporter = go.GetComponent<Teleporter>();
                if (Alive(teleporter))
                {
                    AddTeleporterZone(teleporter, owner, source, colliderTransform);
                    return;
                }

                var tpPlayer = go.GetComponent<TeleportPlayer>();
                if (Alive(tpPlayer))
                {
                    AddTeleportPlayerZone(tpPlayer, source, colliderTransform);
                    return;
                }

                owner = owner.parent;
            }
        }
        catch
        {
            // A broken teleporter component must not stop the preview build.
        }
    }

    private void AddTeleporterZone(Teleporter teleporter, Transform owner, Collider source, Transform colliderTransform)
    {
        if (!teleporter.enabled || !_portalColliders.Add(source.Pointer))
            return;

        Transform dest = ResolveTeleporterDestination(teleporter);
        if (!Alive(dest))
            return;

        if (!TryMakePortalShape(source, colliderTransform, out var shape))
            return;

        Quaternion entryRot = owner.rotation;
        Quaternion exitRot = dest.rotation;
        Quaternion deltaRot = exitRot * Quaternion.Inverse(entryRot);
        float dot = MathF.Abs(
            entryRot.x * exitRot.x +
            entryRot.y * exitRot.y +
            entryRot.z * exitRot.z +
            entryRot.w * exitRot.w);

        _portalZones.Add(new PortalZone
        {
            Shape = shape,
            Destination = dest.position,
            DeltaRotation = deltaRot,
            ResetVelocity = teleporter.m_ResetVelocityUponTeleportation,
            RotateVelocity = dot < 0.9999f,
        });
        _portalCount++;
    }

    private void AddTeleportPlayerZone(TeleportPlayer tp, Collider source, Transform colliderTransform)
    {
        if (!tp.enabled || !_portalColliders.Add(source.Pointer))
            return;

        if (!TryMakePortalShape(source, colliderTransform, out var shape))
            return;

        _portalZones.Add(new PortalZone
        {
            Shape = shape,
            Destination = tp.endPoint,
            DeltaRotation = Quaternion.identity,
            ResetVelocity = tp.cullVelocity,
            RotateVelocity = false,
        });
        _portalCount++;
    }

    private Transform ResolveTeleporterDestination(Teleporter teleporter)
    {
        Transform exitMatch = null;
        int portalId = teleporter.m_portalID;

        try
        {
            var exits = teleporter.m_teleporterExits;
            if (!ReferenceEquals(exits, null) && exits.Pointer != IntPtr.Zero)
            {
                int count = exits.Count;
                for (int i = 0; i < count; i++)
                {
                    var exit = exits[i];
                    if (Alive(exit) && exit.GetID() == portalId)
                    {
                        exitMatch = exit.transform;
                        break;
                    }
                }
            }
        }
        catch { }

        if (!Alive(exitMatch) && _teleporterExitsById.TryGetValue(portalId, out var indexed) && Alive(indexed))
            exitMatch = indexed;

        Transform direct = teleporter.m_Destination;
        if (teleporter.m_isPortal)
            return Alive(exitMatch) ? exitMatch : direct;

        return Alive(direct) ? direct : exitMatch;
    }

    private bool TryMakePortalShape(Collider source, Transform transform, out ZoneShape shape)
    {
        return TryMakePortalShape(source, transform, out shape, out _);
    }

    private bool TryMakePortalShape(Collider source, Transform transform, out ZoneShape shape, out Collider exactCollider)
    {
        exactCollider = null;
        if (TryMakeZoneShape(source, transform, out shape))
        {
            try
            {
                var mc = source.TryCast<MeshCollider>();
                if (Alive(mc) && mc.convex)
                    exactCollider = source;
            }
            catch { }
            return true;
        }

        try
        {
            Bounds b = source.bounds;
            if (b.extents.sqrMagnitude > 0.00001f)
            {
                shape = ZoneShape.Box(b.center, Quaternion.identity, b.extents);
                var mc = source.TryCast<MeshCollider>();
                if (Alive(mc) && mc.convex)
                    exactCollider = source;
                return true;
            }
        }
        catch { }

        shape = default;
        return false;
    }

    private void ResetPortalZones()
    {
        for (int p = 0; p < _portalZones.Count; p++)
            _portalZones[p].Inside = false;
    }

    private bool TryApplyPortalZones(ref Vector3 position, ref Vector3 currentVelocity, ref Vector3 lastPoint, ref int teleports)
    {
        int count = _portalZones.Count;
        if (count == 0)
            return false;

        for (int p = 0; p < count; p++)
        {
            var zone = _portalZones[p];
            bool overlaps = zone.Shape.Overlaps(position, _ballRadius);
            if (overlaps && !zone.Inside && teleports < MaxTeleportsPerShot)
            {
                float edx = position.x - lastPoint.x;
                float edy = position.y - lastPoint.y;
                float edz = position.z - lastPoint.z;
                if (edx * edx + edy * edy + edz * edz >= 0.0001f)
                    _points.Add(position);

                position = zone.Destination;
                _ballBody.position = position;
                _ballObject.transform.position = position;

                if (zone.ResetVelocity)
                {
                    currentVelocity = Vector3.zero;
                    _ballBody.velocity = Vector3.zero;
                    _ballBody.angularVelocity = Vector3.zero;
                }
                else if (zone.RotateVelocity)
                {
                    SimMath.Rotate(
                        in zone.DeltaRotation,
                        currentVelocity.x, currentVelocity.y, currentVelocity.z,
                        out float vx, out float vy, out float vz);
                    currentVelocity = new Vector3(vx, vy, vz);
                    _ballBody.velocity = currentVelocity;

                    Vector3 angVel = _ballBody.angularVelocity;
                    SimMath.Rotate(
                        in zone.DeltaRotation,
                        angVel.x, angVel.y, angVel.z,
                        out float ax, out float ay, out float az);
                    _ballBody.angularVelocity = new Vector3(ax, ay, az);
                }

                _points.Add(position);
                lastPoint = position;
                teleports++;

                // Mark any portal overlapping the exit as already inside so a two-way
                // portal pair does not bounce the ball straight back on the next step.
                for (int q = 0; q < count; q++)
                    _portalZones[q].Inside = q == p || _portalZones[q].Shape.Overlaps(position, _ballRadius);

                return true;
            }

            zone.Inside = overlaps;
        }

        return false;
    }
}
