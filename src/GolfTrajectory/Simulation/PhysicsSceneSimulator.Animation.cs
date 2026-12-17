using System;
using System.Collections.Generic;
using UnityEngine;

namespace GolfTrajectory.Simulation;

internal sealed partial class PhysicsSceneSimulator
{
    private struct AnimatedTarget
    {
        public Transform SourceTransform;
        public GameObject CopyGo;
        public float ColliderRadius;
    }

    private sealed class AnimatedGroup
    {
        public Animator Animator;
        public Animation LegacyAnimation;
        public Transform AnimRoot;
        public readonly List<AnimatedTarget> Targets = new(4);
    }

    private readonly Dictionary<IntPtr, AnimatedGroup> _pendingAnimated = new();
    private int _motionAnimatedCount;

    private void RegisterAnimatedCandidate(Transform colliderTransform, Collider source, GameObject copyGo)
    {
        try
        {
            Transform owner = colliderTransform;
            while (Alive(owner))
            {
                var go = owner.gameObject;

                var animator = go.GetComponent<Animator>();
                if (Alive(animator) && animator.enabled && Alive(animator.runtimeAnimatorController))
                {
                    AddAnimatedTarget(animator.Pointer, animator, null, owner, colliderTransform, source, copyGo);
                    return;
                }

                var legacy = go.GetComponent<Animation>();
                if (Alive(legacy) && legacy.enabled)
                {
                    AddAnimatedTarget(legacy.Pointer, null, legacy, owner, colliderTransform, source, copyGo);
                    return;
                }

                owner = owner.parent;
            }
        }
        catch
        {
            // A broken animation component must not stop the collider copy.
        }
    }

    private void AddAnimatedTarget(
        IntPtr key,
        Animator animator,
        Animation legacy,
        Transform animRoot,
        Transform colliderTransform,
        Collider source,
        GameObject copyGo)
    {
        if (!_pendingAnimated.TryGetValue(key, out var group))
        {
            group = new AnimatedGroup
            {
                Animator = animator,
                LegacyAnimation = legacy,
                AnimRoot = animRoot,
            };
            _pendingAnimated[key] = group;
        }

        float radius = 0.5f;
        try { radius = source.bounds.extents.magnitude; } catch { }

        group.Targets.Add(new AnimatedTarget
        {
            SourceTransform = colliderTransform,
            CopyGo = copyGo,
            ColliderRadius = radius,
        });
    }

    /// <summary>
    /// Pre-samples active Animator / Animation clips once per hole into lightweight
    /// world-space pose tables so the simulation loop stays pure float math.
    /// </summary>
    private void BakeAnimatedMotions()
    {
        int groups = _pendingAnimated.Count;
        if (groups == 0)
            return;

        int targetsTotal = 0;
        int noClip = 0;
        int noMotion = 0;
        int errors = 0;
        string firstError = "";

        foreach (var group in _pendingAnimated.Values)
        {
            targetsTotal += group.Targets.Count;
            try
            {
                BakeAnimatedGroup(group, ref noClip, ref noMotion);
            }
            catch (Exception e)
            {
                errors++;
                if (firstError.Length == 0)
                    firstError = $"{e.GetType().Name}:{e.Message}";
            }
        }

        _pendingAnimated.Clear();
    }

    private void BakeAnimatedGroup(AnimatedGroup group, ref int noClip, ref int noMotion)
    {
        if (!Alive(group.AnimRoot) || group.Targets.Count == 0)
            return;

        AnimationClip clip = null;
        int wrapMode = MotionObject.WrapLoop;

        if (Alive(group.Animator))
        {
            clip = ResolveAnimatorClip(group.Animator, out wrapMode);
        }
        else if (Alive(group.LegacyAnimation))
        {
            clip = ResolveLegacyClip(group.LegacyAnimation, out wrapMode);
        }

        if (!Alive(clip) || clip.empty)
        {
            noClip++;
            return;
        }

        float length = clip.length;
        if (length <= 0.001f || float.IsNaN(length) || float.IsInfinity(length))
            return;

        // Build a minimal mirror hierarchy matching relative paths from AnimRoot down
        // to each tracked collider so AnimationClip.SampleAnimation binds identically.
        GameObject mirrorParent = NewObjectInScene("anim_parent");
        Transform animParent = group.AnimRoot.parent;
        if (Alive(animParent))
        {
            mirrorParent.transform.SetPositionAndRotation(animParent.position, animParent.rotation);
            mirrorParent.transform.localScale = animParent.lossyScale;
        }

        GameObject mirrorRoot = new GameObject(group.AnimRoot.name);
        mirrorRoot.transform.SetParent(mirrorParent.transform, false);
        mirrorRoot.transform.localPosition = group.AnimRoot.localPosition;
        mirrorRoot.transform.localRotation = group.AnimRoot.localRotation;
        mirrorRoot.transform.localScale = group.AnimRoot.localScale;

        var mirrorMap = new Dictionary<IntPtr, Transform>
        {
            [group.AnimRoot.Pointer] = mirrorRoot.transform,
        };

        var targetMirrors = new Transform[group.Targets.Count];
        for (int t = 0; t < group.Targets.Count; t++)
        {
            targetMirrors[t] = BuildMirrorChain(group.AnimRoot, group.Targets[t].SourceTransform, mirrorMap);
        }

        const float targetSampleDt = 0.02f; // 50 Hz table; Nlerp/Lerp fills in between
        int sampleCount = Mathf.Clamp(Mathf.CeilToInt(length / targetSampleDt) + 1, 2, 600);
        float sampleDt = length / (sampleCount - 1);

        int targetCount = group.Targets.Count;
        var posTables = new Vector3[targetCount][];
        var rotTables = new Quaternion[targetCount][];
        for (int t = 0; t < targetCount; t++)
        {
            if (targetMirrors[t] != null)
            {
                posTables[t] = new Vector3[sampleCount];
                rotTables[t] = new Quaternion[sampleCount];
            }
        }

        try
        {
            for (int s = 0; s < sampleCount; s++)
            {
                float sampleTime = s == sampleCount - 1 ? length : s * sampleDt;
                clip.SampleAnimation(mirrorRoot, sampleTime);

                for (int t = 0; t < targetCount; t++)
                {
                    Transform m = targetMirrors[t];
                    if (m == null)
                        continue;
                    posTables[t][s] = m.position;
                    rotTables[t][s] = m.rotation;
                }
            }

            // If SampleAnimation didn't move any target (e.g. Humanoid rig, Avatar curves,
            // or Animator-only binding), evaluate through a real mirror Animator.
            bool anyMoved = false;
            for (int t = 0; t < targetCount; t++)
            {
                if (posTables[t] != null && HasMotion(posTables[t], rotTables[t]))
                {
                    anyMoved = true;
                    break;
                }
            }

            if (!anyMoved && Alive(group.Animator) && group.Animator.isInitialized && group.Animator.layerCount > 0)
            {
                AnimatorStateInfo state = group.Animator.GetCurrentAnimatorStateInfo(0);
                var mirrorAnim = mirrorRoot.AddComponent<Animator>();
                mirrorAnim.runtimeAnimatorController = group.Animator.runtimeAnimatorController;
                mirrorAnim.avatar = group.Animator.avatar;
                mirrorAnim.applyRootMotion = group.Animator.applyRootMotion;
                mirrorAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                mirrorAnim.speed = 1f;

                int hash = state.fullPathHash;
                for (int s = 0; s < sampleCount; s++)
                {
                    float norm = sampleCount > 1 ? (float)s / (sampleCount - 1) : 0f;
                    mirrorAnim.Play(hash, 0, norm);
                    mirrorAnim.Update(0f);

                    for (int t = 0; t < targetCount; t++)
                    {
                        Transform m = targetMirrors[t];
                        if (m == null)
                            continue;
                        posTables[t][s] = m.position;
                        rotTables[t][s] = m.rotation;
                    }
                }
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(mirrorParent);
        }

        for (int t = 0; t < targetCount; t++)
        {
            if (posTables[t] == null)
                continue;

            Vector3[] positions = posTables[t];
            Quaternion[] rotations = rotTables[t];
            if (!HasMotion(positions, rotations))
            {
                noMotion++;
                continue;
            }

            AnimatedTarget target = group.Targets[t];
            if (!Alive(target.SourceTransform) || !Alive(target.CopyGo))
                continue;

            var motion = CreateMotionBase(MotionKind.Animated, target.SourceTransform.Pointer, target.SourceTransform);
            motion.LiveAnimator = group.Animator;
            motion.LiveAnimation = group.LegacyAnimation;
            motion.LiveClip = clip;
            motion.AnimPositions = positions;
            motion.AnimRotations = rotations;
            motion.AnimLength = length;
            motion.AnimSampleDt = sampleDt;
            motion.AnimWrapMode = wrapMode;

            // Compute a bounding sphere covering the entire animated sweep + collider extents.
            Vector3 min = positions[0];
            Vector3 max = positions[0];
            for (int s = 1; s < sampleCount; s++)
            {
                Vector3 p = positions[s];
                if (p.x < min.x) min.x = p.x;
                if (p.y < min.y) min.y = p.y;
                if (p.z < min.z) min.z = p.z;
                if (p.x > max.x) max.x = p.x;
                if (p.y > max.y) max.y = p.y;
                if (p.z > max.z) max.z = p.z;
            }

            Vector3 center = new(
                (min.x + max.x) * 0.5f,
                (min.y + max.y) * 0.5f,
                (min.z + max.z) * 0.5f);
            float maxDistSq = 0f;
            for (int s = 0; s < sampleCount; s++)
            {
                float dx = positions[s].x - center.x;
                float dy = positions[s].y - center.y;
                float dz = positions[s].z - center.z;
                float dSq = dx * dx + dy * dy + dz * dz;
                if (dSq > maxDistSq)
                    maxDistSq = dSq;
            }

            motion.EnvelopeCenter = center;
            motion.EnvelopeRadius = MathF.Sqrt(maxDistSq) + target.ColliderRadius;
            motion.ReachRadius = motion.EnvelopeRadius;

            // Reparent the copied collider under the kinematic body at local identity
            // so moving the body directly reproduces the sampled world pose.
            Transform copyTransform = target.CopyGo.transform;
            copyTransform.SetParent(motion.Root.transform, false);
            copyTransform.localPosition = Vector3.zero;
            copyTransform.localRotation = Quaternion.identity;
            copyTransform.localScale = target.SourceTransform.lossyScale;

            _motionAnimatedCount++;
        }
    }

    private static Transform BuildMirrorChain(Transform animRoot, Transform target, Dictionary<IntPtr, Transform> mirrorMap)
    {
        if (!Alive(target))
            return null;

        if (mirrorMap.TryGetValue(target.Pointer, out var existing))
            return existing;

        var chain = new List<Transform>(8);
        Transform cursor = target;
        while (Alive(cursor) && !mirrorMap.ContainsKey(cursor.Pointer))
        {
            chain.Add(cursor);
            if (cursor.Pointer == animRoot.Pointer)
                break;
            cursor = cursor.parent;
        }

        if (!Alive(cursor) || !mirrorMap.TryGetValue(cursor.Pointer, out var parentMirror))
            return null;

        for (int i = chain.Count - 1; i >= 0; i--)
        {
            Transform src = chain[i];
            var node = new GameObject(src.name);
            Transform t = node.transform;
            t.SetParent(parentMirror, false);
            t.localPosition = src.localPosition;
            t.localRotation = src.localRotation;
            t.localScale = src.localScale;
            mirrorMap[src.Pointer] = t;
            parentMirror = t;
        }

        return parentMirror;
    }

    private static bool HasMotion(Vector3[] positions, Quaternion[] rotations)
    {
        Vector3 p0 = positions[0];
        Quaternion q0 = rotations[0];
        for (int i = 1; i < positions.Length; i++)
        {
            float dx = positions[i].x - p0.x;
            float dy = positions[i].y - p0.y;
            float dz = positions[i].z - p0.z;
            if (dx * dx + dy * dy + dz * dz > 0.00000025f) // > 0.5 mm
                return true;

            float dot = MathF.Abs(
                rotations[i].x * q0.x +
                rotations[i].y * q0.y +
                rotations[i].z * q0.z +
                rotations[i].w * q0.w);
            if (1f - dot > 0.00001f)
                return true;
        }
        return false;
    }

    internal static AnimationClip ResolveAnimatorClip(Animator animator, out int wrapMode)
    {
        wrapMode = MotionObject.WrapLoop;
        if (!Alive(animator) || !animator.enabled || !animator.isInitialized || animator.layerCount <= 0)
            return null;

        try
        {
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            wrapMode = state.loop ? MotionObject.WrapLoop : MotionObject.WrapClamp;

            var clips = animator.GetCurrentAnimatorClipInfo(0);
            if (clips != null && clips.Length > 0)
            {
                AnimationClip best = null;
                float bestWeight = -1f;
                for (int i = 0; i < clips.Length; i++)
                {
                    var info = clips[i];
                    var c = info.clip;
                    if (Alive(c) && info.weight > bestWeight)
                    {
                        best = c;
                        bestWeight = info.weight;
                    }
                }
                if (Alive(best))
                    return best;
            }

            var controller = animator.runtimeAnimatorController;
            if (Alive(controller))
            {
                var all = controller.animationClips;
                if (all != null && all.Length == 1 && Alive(all[0]))
                    return all[0];
            }
        }
        catch { }

        return null;
    }

    internal static AnimationClip ResolveLegacyClip(Animation legacy, out int wrapMode)
    {
        wrapMode = MotionObject.WrapLoop;
        if (!Alive(legacy) || !legacy.enabled)
            return null;

        try
        {
            var clip = legacy.clip;
            if (Alive(clip))
            {
                wrapMode = MapWrapMode(clip.wrapMode);
                return clip;
            }
        }
        catch { }

        return null;
    }

    internal static int MapWrapMode(WrapMode mode)
    {
        if (mode == WrapMode.PingPong)
            return MotionObject.WrapPingPong;
        if (mode == WrapMode.Loop)
            return MotionObject.WrapLoop;
        return MotionObject.WrapClamp;
    }
}
