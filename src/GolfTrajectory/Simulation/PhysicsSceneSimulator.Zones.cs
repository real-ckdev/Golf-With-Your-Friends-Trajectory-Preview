using System;
using UnityEngine;

namespace GolfTrajectory.Simulation;

internal sealed partial class PhysicsSceneSimulator
{
    private int _gravityZoneCount;
    private int _targetVelCount;
    private int _gravityWellCount;
    private int _sandCount;
    private int _glueCount;

    private void ClearExtraZones()
    {
        _gravityZoneCount = 0;
        _targetVelCount = 0;
        _gravityWellCount = 0;
        _sandCount = 0;
        _glueCount = 0;
    }

    private bool TryAddExtraEffectZone(GameObject go, Transform owner, Collider source, Transform colliderTransform)
    {
        if (source.isTrigger && owner.Pointer == colliderTransform.Pointer)
        {
            if (source.CompareTag("SandBank"))
            {
                AddDragZone(EffectKind.SandBank, source, colliderTransform);
                return true;
            }

            if (source.CompareTag("StickyGlue"))
            {
                AddDragZone(EffectKind.StickyGlue, source, colliderTransform);
                return true;
            }
        }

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

    private void AddDragZone(EffectKind kind, Collider source, Transform colliderTransform)
    {
        if (!_effectComponents.Add(source.Pointer))
            return;
        if (!TryMakePortalShape(source, colliderTransform, out var shape, out var exactCollider))
            return;

        _effectZones.Add(new EffectZone
        {
            Kind = kind,
            Shape = shape,
            ExactCollider = exactCollider,
        });
        if (kind == EffectKind.SandBank)
            _sandCount++;
        else
            _glueCount++;
    }

    private void AddGravityChangeZone(GravityChangeZone gz, Transform owner, Collider source, Transform colliderTransform)
    {
        if (!source.isTrigger || !gz.enabled)
            return;
        if (!_effectComponents.Add(source.Pointer))
            return;
        if (!TryMakePortalShape(source, colliderTransform, out var shape, out var exactCollider))
            return;

        Vector3 baseGravity = Physics.gravity;
        if (baseGravity.sqrMagnitude < 0.01f)
            baseGravity = new Vector3(0f, -9.81f, 0f);

        Vector3 baseG = gz.m_UseCustomGravity ? gz.m_CustomGravity : baseGravity;
        Vector3 dir = gz.m_ArtificialGravityDirection;
        if (gz.m_DirectionIsLocal)
        {
            dir = owner.TransformVector(dir);
            if (gz.m_normaliseLocalDirection)
            {
                float dirMag = dir.magnitude;
                dir = dirMag > 0.00001f ? dir * (1f / dirMag) : Vector3.zero;
            }
        }

        Vector3 artificial = dir * (baseG.magnitude * gz.m_ArtificialGravityScale);
        float defaultScale;
        if (gz.m_UseCustomGravity)
        {
            // ApplyArtificialGravity adds -m_CustomGravity * (1 - m_DefaultGravityScale)
            // in addition to Unity's Physics.gravity.
            defaultScale = 1f;
            artificial += -gz.m_CustomGravity * (1f - gz.m_DefaultGravityScale);
        }
        else
        {
            defaultScale = gz.m_DefaultGravityScale;
        }

        _effectZones.Add(new EffectZone
        {
            Kind = EffectKind.GravityChangeZone,
            Shape = shape,
            ExactCollider = exactCollider,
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
        if (!TryMakePortalShape(source, colliderTransform, out var shape, out var exactCollider))
            return;

        Vector3 targetVel = tv.m_TargetVelocity;
        Vector3 dir;
        float speed = tv.m_Speed;
        if (targetVel.sqrMagnitude > 0.0001f)
        {
            float len = targetVel.magnitude;
            dir = targetVel * (1f / len);
            if (speed <= 0.0001f)
                speed = len;
        }
        else
        {
            dir = tv.m_UseObjectsRotation ? owner.rotation * tv.m_Direction : tv.m_Direction;
            float len = dir.magnitude;
            if (len > 0.00001f)
                dir = dir * (1f / len);
            targetVel = dir * speed;
        }

        _effectZones.Add(new EffectZone
        {
            Kind = EffectKind.TargetVelocityVolume,
            Shape = shape,
            ExactCollider = exactCollider,
            Force = targetVel,
            Direction = dir,
            Speed = speed,
        });
        _targetVelCount++;
    }

    private static Vector3 ApplyTargetVelocityVolume(EffectZone zone, Vector3 velocity, float step)
    {
        float dirX = zone.Direction.x;
        float dirY = zone.Direction.y;
        float dirZ = zone.Direction.z;
        float speed = zone.Speed;

        float speedSq = velocity.x * velocity.x + velocity.y * velocity.y + velocity.z * velocity.z;
        float projScalar = velocity.x * dirX + velocity.y * dirY + velocity.z * dirZ;
        float alignDot = speedSq > 0.01f ? projScalar / MathF.Sqrt(speedSq) : 0f;

        float projX = dirX * projScalar;
        float projY = dirY * projScalar;
        float projZ = dirZ * projScalar;

        float ax = 0f, ay = 0f, az = 0f;
        if (alignDot < 1f)
        {
            float backScale = alignDot < 0f ? -alignDot : 0f;
            float corrX = (velocity.x - projX) + projX * backScale;
            float corrY = (velocity.y - projY) + projY * backScale;
            float corrZ = (velocity.z - projZ) + projZ * backScale;
            ax -= corrX * speed;
            ay -= corrY * speed;
            az -= corrZ * speed;
        }

        float projSq = projX * projX + projY * projY + projZ * projZ;
        if (projSq < speed * speed)
        {
            ax += zone.Force.x;
            ay += zone.Force.y;
            az += zone.Force.z;
        }

        velocity.x += ax * step;
        velocity.y += ay * step;
        velocity.z += az * step;
        return velocity;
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
            for (int i = 0; i < tableSize; i++)
            {
                float t = (float)i / (tableSize - 1);
                float sample = curve.Evaluate(t);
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
            WellMaxTimeToReachCore = well.m_maxTimeToReachCore,
            WellCurve = curveTable,
        });
        _gravityWellCount++;
    }

    private static float EvaluateWellCurve(float[] table, float t)
    {
        if (t < 0f) t = 0f;
        else if (t > 1f) t = 1f;

        if (table == null || table.Length < 2)
            return 1f - t;

        float f = t * (table.Length - 1);
        int idx = (int)f;
        if (idx >= table.Length - 1)
            return table[table.Length - 1];

        float frac = f - idx;
        return table[idx] + (table[idx + 1] - table[idx]) * frac;
    }

    private static bool ApplyGravityWell(EffectZone zone, Vector3 position, ref Vector3 velocity, float step, float invMass, out bool captured)
    {
        captured = false;
        float dx = zone.Direction.x - position.x;
        float dy = zone.Direction.y - position.y;
        float dz = zone.Direction.z - position.z;
        float distSq = dx * dx + dy * dy + dz * dz;

        float outerR = zone.WellOuterRadius;
        if (distSq > outerR * outerR)
        {
            zone.WellOuterTime = 0f;
            return false;
        }

        float innerR = zone.WellInnerRadius;
        if ((innerR > 0f && distSq <= innerR * innerR) || distSq <= 0.000001f)
        {
            captured = true;
            return true;
        }

        float dist = MathF.Sqrt(distSq);
        float invDist = 1f / dist;
        float dirX = dx * invDist;
        float dirY = dy * invDist;
        float dirZ = dz * invDist;

        // 1) Radial pull: dir * (gravityWellStreangth.Evaluate(dist / outerRadius) * pullForce)
        float pullStrength = EvaluateWellCurve(zone.WellCurve, dist / outerR);
        float pullK = zone.Speed * pullStrength * step * invMass;

        // 2) Tangential damping: -ProjectOnPlane(vel, dir) * gravityWellStreangth.Evaluate(1 - outerCoreTime / maxTimeToReachCore)
        zone.WellOuterTime += step;
        float maxTime = zone.WellMaxTimeToReachCore;
        float timeT = maxTime > 0.0001f ? zone.WellOuterTime / maxTime : 1f;
        if (timeT > 1f) timeT = 1f;
        float dampStrength = EvaluateWellCurve(zone.WellCurve, 1f - timeT);
        float dampK = dampStrength * step * invMass;

        float dot = velocity.x * dirX + velocity.y * dirY + velocity.z * dirZ;
        float tanX = velocity.x - dot * dirX;
        float tanY = velocity.y - dot * dirY;
        float tanZ = velocity.z - dot * dirZ;

        velocity.x += dirX * pullK - tanX * dampK;
        velocity.y += dirY * pullK - tanY * dampK;
        velocity.z += dirZ * pullK - tanZ * dampK;

        if (zone.WellOuterTime > 8f)
            captured = true;

        return true;
    }
}
