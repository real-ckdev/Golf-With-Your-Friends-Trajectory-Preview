using System;
using UnityEngine;

namespace GolfTrajectory.Simulation;

internal sealed partial class PhysicsSceneSimulator
{
    private int _gravityZoneCount;
    private int _targetVelCount;
    private int _gravityWellCount;

    private void ClearExtraZones()
    {
        _gravityZoneCount = 0;
        _targetVelCount = 0;
        _gravityWellCount = 0;
    }

    private bool TryAddExtraEffectZone(GameObject go, Transform owner, Collider source, Transform colliderTransform)
    {
        var grav = go.GetComponent<GravityChangeZone>();
        if (Alive(grav))
        {
            AddGravityChangeZone(grav, owner, source, colliderTransform);
            return true;
        }

        var targetVel = go.GetComponent<TargetVelocityVolume>();
        if (Alive(targetVel))
        {
            AddTargetVelocityVolume(targetVel, owner, source, colliderTransform);
            return true;
        }

        var well = go.GetComponent<GravityWell>();
        if (Alive(well))
        {
            AddGravityWellZone(well, owner, source, colliderTransform);
            return true;
        }

        return false;
    }

    private void AddGravityChangeZone(GravityChangeZone gz, Transform owner, Collider source, Transform colliderTransform)
    {
        if (!source.isTrigger || !gz.enabled)
            return;
        if (!_effectComponents.Add(source.Pointer))
            return;
        if (!TryMakePortalShape(source, colliderTransform, out var shape))
            return;

        Vector3 baseGravity = Physics.gravity;
        if (baseGravity.sqrMagnitude < 0.01f)
            baseGravity = new Vector3(0f, -9.81f, 0f);

        Vector3 artificial;
        float defaultScale;
        if (gz.m_UseCustomGravity)
        {
            defaultScale = 0f;
            artificial = gz.m_CustomGravity;
        }
        else
        {
            Vector3 dir = gz.m_DirectionIsLocal
                ? owner.rotation * gz.m_ArtificialGravityDirection
                : gz.m_ArtificialGravityDirection;

            float dirMag = dir.magnitude;
            if (gz.m_normaliseLocalDirection && dirMag > 0.00001f)
            {
                dir = dir * (1f / dirMag);
                dirMag = 1f;
            }

            float baseMag = dirMag > 2f ? 1f : baseGravity.magnitude;
            defaultScale = gz.m_DefaultGravityScale;
            artificial = dir * (gz.m_ArtificialGravityScale * baseMag);
        }

        _effectZones.Add(new EffectZone
        {
            Kind = EffectKind.GravityChangeZone,
            Shape = shape,
            Force = artificial,
            Speed = defaultScale,
        });
        _gravityZoneCount++;
    }

    private void AddTargetVelocityVolume(TargetVelocityVolume tv, Transform owner, Collider source, Transform colliderTransform)
    {
        if (!source.isTrigger || !tv.enabled)
            return;
        if (!_effectComponents.Add(source.Pointer))
            return;
        if (!TryMakePortalShape(source, colliderTransform, out var shape))
            return;

        Vector3 targetVel = tv.m_TargetVelocity;
        if (targetVel.sqrMagnitude < 0.0001f)
        {
            Vector3 dir = tv.m_UseObjectsRotation ? owner.rotation * tv.m_Direction : tv.m_Direction;
            float len = dir.magnitude;
            if (len > 0.00001f)
                dir = dir * (1f / len);
            targetVel = dir * tv.m_Speed;
        }

        _effectZones.Add(new EffectZone
        {
            Kind = EffectKind.TargetVelocityVolume,
            Shape = shape,
            Force = targetVel,
        });
        _targetVelCount++;
    }

    private void AddGravityWellZone(GravityWell well, Transform owner, Collider source, Transform colliderTransform)
    {
        if (!source.isTrigger || !well.enabled)
            return;

        // GravityWell has both an outer pull collider and an inner capture collider;
        // register the well once using its outer sphere.
        if (Alive(well.m_innerCollider) && source.Pointer == well.m_innerCollider.Pointer)
            return;
        if (!_effectComponents.Add(well.Pointer))
            return;

        Vector3 center = well.m_pos;
        if (center.sqrMagnitude < 0.0001f)
            center = Alive(well.m_transform) ? well.m_transform.position : owner.position;

        float outerRadius = well.m_outerRadius;
        if (outerRadius <= 0.001f)
        {
            var outer = Alive(well.m_outerCollider) ? well.m_outerCollider : source.TryCast<SphereCollider>();
            if (Alive(outer))
            {
                Vector3 s = outer.transform.lossyScale;
                float maxS = Mathf.Max(Mathf.Abs(s.x), Mathf.Max(Mathf.Abs(s.y), Mathf.Abs(s.z)));
                outerRadius = Mathf.Abs(outer.radius) * maxS;
            }
        }

        if (outerRadius <= 0.001f)
            return;

        float innerRadius = well.m_innerRadius;
        if (innerRadius <= 0.001f && Alive(well.m_innerCollider))
        {
            Vector3 s = well.m_innerCollider.transform.lossyScale;
            float maxS = Mathf.Max(Mathf.Abs(s.x), Mathf.Max(Mathf.Abs(s.y), Mathf.Abs(s.z)));
            innerRadius = Mathf.Abs(well.m_innerCollider.radius) * maxS;
        }

        const int tableSize = 65;
        var curveTable = new float[tableSize];
        AnimationCurve curve = well.gravityWellStreangth;
        if (Alive(curve) && curve.length > 0)
        {
            float c0 = curve.Evaluate(0f);
            float c1 = curve.Evaluate(1f);
            bool invert = c1 > c0;
            for (int i = 0; i < tableSize; i++)
            {
                float t = (float)i / (tableSize - 1);
                float sample = curve.Evaluate(invert ? 1f - t : t);
                curveTable[i] = float.IsNaN(sample) || float.IsInfinity(sample) ? 1f - t : MathF.Max(0f, sample);
            }
        }
        else
        {
            for (int i = 0; i < tableSize; i++)
                curveTable[i] = 1f - (float)i / (tableSize - 1);
        }

        _effectZones.Add(new EffectZone
        {
            Kind = EffectKind.GravityWell,
            Shape = ZoneShape.Sphere(center, outerRadius),
            Direction = center,
            Speed = well.pullForce,
            WellOuterRadius = outerRadius,
            WellInnerRadius = MathF.Max(0f, innerRadius),
            WellCurve = curveTable,
        });
        _gravityWellCount++;
    }

    private static Vector3 ApplyGravityWell(EffectZone zone, Vector3 position, Vector3 velocity, float step, float invMass, out bool captured)
    {
        captured = false;
        float dx = zone.Direction.x - position.x;
        float dy = zone.Direction.y - position.y;
        float dz = zone.Direction.z - position.z;
        float distSq = dx * dx + dy * dy + dz * dz;

        float innerR = zone.WellInnerRadius;
        if (innerR > 0f && distSq <= innerR * innerR)
        {
            captured = true;
            return velocity;
        }

        if (distSq <= 0.000001f)
            return velocity;

        float dist = MathF.Sqrt(distSq);
        float t = dist / zone.WellOuterRadius;
        if (t < 0f) t = 0f;
        else if (t > 1f) t = 1f;

        float[] table = zone.WellCurve;
        float strength;
        if (table != null && table.Length >= 2)
        {
            float f = t * (table.Length - 1);
            int idx = (int)f;
            if (idx >= table.Length - 1)
            {
                strength = table[table.Length - 1];
            }
            else
            {
                float frac = f - idx;
                strength = table[idx] + (table[idx + 1] - table[idx]) * frac;
            }
        }
        else
        {
            strength = 1f - t;
        }

        float k = (zone.Speed * strength * step * invMass) / dist;
        velocity.x += dx * k;
        velocity.y += dy * k;
        velocity.z += dz * k;
        return velocity;
    }
}
