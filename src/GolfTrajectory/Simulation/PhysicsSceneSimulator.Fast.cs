using System;
using System.Collections.Generic;
using Unity.Jobs.LowLevel.Unsafe;
using UnityEngine;

namespace GolfTrajectory.Simulation;

/// <summary>Time spent in one fast prediction, split into phases.</summary>
internal struct SimTiming
{
    public double TotalMs;
    public double PhysicsMs;
    public double MoverMs;
    public double PreMs;
    public double PostMs;
    public int Steps;
    public int MoverWrites;
    public int MoversTotal;
}

internal sealed partial class PhysicsSceneSimulator
{
    /// <summary>Wall time of the fast simulation, for diagnostics.</summary>
    public SimTiming LastTiming { get; private set; }

    public bool PredictionRunning => _jobRunning;

    // Resumable fast simulation state. A prediction can run to completion in one
    // call (verification) or in small frame-sized slices (normal aiming).
    private bool _jobRunning;
    private bool _jobFinished;
    private Vector3 _jobOrigin;
    private Vector3 _jobGravity;
    private Vector3 _jobCurrentVelocity;
    private Vector3 _jobCurrentPosition;
    private float _jobStep;
    private float _jobCurrentDrag;
    private float _jobCurrentAngDrag = float.NaN;
    private float _jobSimulated;
    private int _jobMaxSteps;
    private int _jobMaxPoints;
    private int _jobIndex;
    private int _jobStillFrames;
    private int _jobLastEventStep;
    private int _jobMoverWrites;
    private int _jobTeleports;
    private bool _jobManualGravity;
    private bool _jobStopped;
    private bool _jobInHole;
    private bool _jobCollectTrace;
    private long _jobElapsedTicks;
    private long _jobPreTicks;
    private long _jobMoveTicks;
    private long _jobPhysTicks;
    private long _jobPostTicks;
    private int _jobMoversTotal;

    /// <summary>
    /// Blocking prediction. With Verify on, runs the reference simulation and the
    /// fast one on the same snapshot and compares the results.
    /// </summary>
    public TrajectoryResult Simulate(Vector3 origin, Vector3 velocity, float step, float maxSeconds, bool checkReferenceStability = false)
    {
        if (!CanSimulate())
            return TrajectoryResult.Empty;

        CaptureMotions();

        if (!TrajectoryConfig.Verify.Value && !checkReferenceStability)
        {
            RestoreMotions();
            long start = SimClock.Now();
            if (!BeginFastSimulation(origin, velocity, step, maxSeconds))
                return TrajectoryResult.Empty;
            AdvanceFastSimulation(double.PositiveInfinity);
            TrajectoryResult result = FinishPrediction();
            var timing = LastTiming;
            timing.TotalMs = SimClock.ToMs(SimClock.Now() - start);
            LastTiming = timing;
            return result;
        }

        RestoreMotions();
        long oldStart = SimClock.Now();
        TrajectoryResult reference = SimulateLegacy(origin, velocity, step, maxSeconds);
        double oldMs = SimClock.ToMs(SimClock.Now() - oldStart);

        // Optional check: does a second reference run give the same result as the
        // first one? Tells a real fast-path difference from Physics-scene noise.
        bool referenceStable = true;
        if (checkReferenceStability)
        {
            RestoreMotions();
            TrajectoryResult second = SimulateLegacy(origin, velocity, step, maxSeconds);
            referenceStable = ResultsMatch(reference, second, out _);
        }

        RestoreMotions();
        long newStart = SimClock.Now();
        if (!BeginFastSimulation(origin, velocity, step, maxSeconds))
            return reference;
        AdvanceFastSimulation(double.PositiveInfinity);
        TrajectoryResult fast = FinishPrediction();
        double newMs = SimClock.ToMs(SimClock.Now() - newStart);
        var fastTiming = LastTiming;
        fastTiming.TotalMs = newMs;
        LastTiming = fastTiming;

        bool match = ResultsMatch(reference, fast, out string detail);

        // Also run the same fast path in small slices, like the normal aiming path
        // does, so pausing between steps is covered by the check too.
        RestoreMotions();
        bool sliceOk = false;
        if (BeginFastSimulation(origin, velocity, step, maxSeconds))
        {
            while (!AdvanceFastSimulation(1.0)) { }
            TrajectoryResult sliced = FinishPrediction();
            sliceOk = ResultsMatch(reference, sliced, out string sliceDetail) &&
                      fast.Points.Length == sliced.Points.Length &&
                      fast.End.x == sliced.End.x && fast.End.y == sliced.End.y && fast.End.z == sliced.End.z;
            if (!sliceOk)
                detail += $" sliced=[{sliceDetail}]";
        }
        LastTiming = fastTiming;
        match = match && sliceOk;

        string line =
            $"Trajectory: verify {(match ? "OK" : "DIFF")} slice={(sliceOk ? "OK" : "DIFF")} new={fastTiming.TotalMs:F1}ms old={oldMs:F1}ms " +
            $"phys={fastTiming.PhysicsMs:F1} move={fastTiming.MoverMs:F1} pre={fastTiming.PreMs:F1} post={fastTiming.PostMs:F1} " +
            $"steps={fastTiming.Steps} moverWrites={fastTiming.MoverWrites}/{fastTiming.MoversTotal} " +
            (checkReferenceStability ? $"refStable={referenceStable} " : string.Empty) + detail;
        if (match)
            Plugin.Log.LogInfo(line);
        else
            Plugin.Log.LogWarning(line + " -- using the reference result.");

        return match ? fast : reference;
    }

    /// <summary>
    /// Starts a frame-sliced prediction. The moving objects are snapshotted here;
    /// call AdvancePrediction once per frame, then FinishPrediction when it returns true.
    /// </summary>
    public bool BeginPrediction(Vector3 origin, Vector3 velocity, float step, float maxSeconds)
    {
        if (!CanSimulate())
            return false;

        CaptureMotions();
        RestoreMotions();
        return BeginFastSimulation(origin, velocity, step, maxSeconds);
    }

    /// <summary>Runs simulation steps until budgetMs is used or the path is finished.</summary>
    public bool AdvancePrediction(double budgetMs)
    {
        return AdvanceFastSimulation(budgetMs);
    }

    public void CancelPrediction()
    {
        _jobRunning = false;
        _jobFinished = false;
    }

    private bool CanSimulate()
    {
        return _scene.IsValid() && !ReferenceEquals(_ballBody, null) && _ballBody.Pointer != IntPtr.Zero;
    }

    private void CaptureMotions()
    {
        // Freeze the moving objects once, so every run of this prediction starts
        // from exactly the same pose and phase.
        for (int m = 0; m < _motionObjects.Count; m++)
        {
            var motion = _motionObjects[m];
            motion.Captured = false;
            if (!Alive(motion.SourceTransform))
                continue;
            try
            {
                motion.CaptureFromSource();
                motion.Captured = true;
            }
            catch { }
        }
    }

    private void RestoreMotions()
    {
        for (int m = 0; m < _motionObjects.Count; m++)
        {
            if (!_motionObjects[m].Captured)
                continue;
            try { _motionObjects[m].RestoreSnapshot(); } catch { }
        }
    }

    private bool BeginFastSimulation(Vector3 origin, Vector3 velocity, float step, float maxSeconds)
    {
        if (!CanSimulate())
            return false;

        step = Mathf.Clamp(step, 0.002f, 0.05f);
        _jobStep = step;
        _jobMaxSteps = Mathf.Clamp(
            Mathf.CeilToInt(maxSeconds / step),
            1,
            Mathf.Max(1, TrajectoryConfig.MaxSteps.Value));
        _jobMaxPoints = Mathf.Max(2, TrajectoryConfig.MaxPoints.Value);
        _jobCollectTrace = TrajectoryConfig.Verbose.Value;
        _jobOrigin = origin;
        _jobIndex = 0;
        _jobStillFrames = 0;
        _jobLastEventStep = -EventCooldownSteps;
        _jobSimulated = 0f;
        _jobStopped = false;
        _jobInHole = false;
        _jobCurrentAngDrag = float.NaN;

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
        _jobTeleports = 0;

        Vector3 gravity = Physics.gravity;
        _jobManualGravity = gravity.sqrMagnitude < 0.01f;
        if (_jobManualGravity)
            gravity = new Vector3(0f, -9.81f, 0f);
        _jobGravity = gravity;

        _jobCurrentVelocity = velocity;
        _jobCurrentPosition = origin;
        float baseDrag = _initialDrag < 0f ? 0f : _initialDrag;
        _jobCurrentDrag = baseDrag;
        _ballBody.drag = baseDrag;

        for (int m = 0; m < _motionObjects.Count; m++)
            _motionObjects[m].PrepareStep(step);

        _jobElapsedTicks = 0;
        _jobPreTicks = 0;
        _jobMoveTicks = 0;
        _jobPhysTicks = 0;
        _jobPostTicks = 0;
        _jobMoverWrites = 0;
        _jobMoversTotal = _motionObjects.Count;
        _jobFinished = false;
        _jobRunning = true;
        return true;
    }

    /// <summary>
    /// Same physics and stopping rules as the reference run, with local float math.
    /// Runs to completion when budgetMs is very large; otherwise stops between steps
    /// once budgetMs of wall time has been used.
    /// </summary>
    private bool AdvanceFastSimulation(double budgetMs)
    {
        if (!_jobRunning || _jobFinished)
            return true;

        long chunkStart = SimClock.Now();
        long budgetTicks = long.MaxValue;
        if (budgetMs < 1e9 && SimClock.MsPerTick > 0)
            budgetTicks = (long)(budgetMs / SimClock.MsPerTick);

        Vector3 currentVelocity = _jobCurrentVelocity;
        Vector3 currentPosition = _jobCurrentPosition;
        float baseDrag = _initialDrag < 0f ? 0f : _initialDrag;
        float currentDrag = _jobCurrentDrag;
        float currentAngDrag = _jobCurrentAngDrag;
        float simulated = _jobSimulated;
        float step = _jobStep;
        int stillFrames = _jobStillFrames;
        int lastEventStep = _jobLastEventStep;
        int moverWrites = _jobMoverWrites;
        bool stopped = _jobStopped;
        bool inHole = _jobInHole;
        int i = _jobIndex;
        int maxSteps = _jobMaxSteps;
        int maxPoints = _jobMaxPoints;
        bool manualGravity = _jobManualGravity;
        Vector3 gravity = _jobGravity;
        Vector3 origin = _jobOrigin;
        bool collectTrace = _jobCollectTrace;
        bool finished = false;
        int effectCount = _effectZones.Count;
        int portalCount = _portalZones.Count;
        int motionCount = _motionObjects.Count;
        int holeCount = _holeZones.Count;
        int teleports = _jobTeleports;
        float gx = gravity.x * step;
        float gy = gravity.y * step;
        float gz = gravity.z * step;
        float minY = origin.y - 80f;
        Vector3 lastPoint = _points[_points.Count - 1];
        float speedSq = currentVelocity.x * currentVelocity.x +
                        currentVelocity.y * currentVelocity.y +
                        currentVelocity.z * currentVelocity.z;

        long preTicks = 0, moveTicks = 0, physTicks = 0, postTicks = 0;

        // Avoid per-step SyncTransforms and PhysX worker-thread wakeups for a 1-ball scene.
        bool prevAutoSync = false;
        bool changedAutoSync = false;
        int prevWorkers = -1;
        bool changedWorkers = false;
        try
        {
            try
            {
                prevAutoSync = Physics.autoSyncTransforms;
                if (prevAutoSync)
                {
                    Physics.autoSyncTransforms = false;
                    changedAutoSync = true;
                }
            }
            catch { }

            try
            {
                prevWorkers = JobsUtility.JobWorkerCount;
                if (prevWorkers > 0)
                {
                    JobsUtility.JobWorkerCount = 0;
                    changedWorkers = true;
                }
            }
            catch { }

            long s0 = SimClock.Now();
            for (; i < maxSteps; )
            {
                int stepIndex = i;

                bool velocityChanged = false;
                if (manualGravity)
                {
                    currentVelocity.x += gx;
                    currentVelocity.y += gy;
                    currentVelocity.z += gz;
                    velocityChanged = true;
                }

                // Continuous effects (boosters, conveyors, gravity zones, target velocity volumes, black holes)
                // affect the ball every physics step while it overlaps their collider.
                bool capturedByWell = false;
                bool inSand = false;
                bool inGlue = false;
                if (effectCount > 0)
                {
                    int gravZoneHits = 0;
                    float gravDefScaleSum = 0f;
                    float gravArtX = 0f, gravArtY = 0f, gravArtZ = 0f;
                    for (int z = 0; z < effectCount; z++)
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
                {
                    finished = true;
                    break;
                }

                if (velocityChanged)
                {
                    _ballBody.velocity = currentVelocity;
                    speedSq = currentVelocity.x * currentVelocity.x +
                              currentVelocity.y * currentVelocity.y +
                              currentVelocity.z * currentVelocity.z;
                }

                float targetDrag = baseDrag + (inSand ? _sandDrag : 0f) + (inGlue ? _glueDrag : 0f);
                if (targetDrag != currentDrag)
                {
                    _ballBody.drag = targetDrag;
                    currentDrag = targetDrag;
                }

                // Angular drag is 1.0 above 1 m/s, then rises as the ball slows:
                // angularDrag = anglularDragToSlow * (1 - clamp(speed, 0.1, 1))^2.
                float angDrag;
                float speedNow = -1f;
                if (speedSq >= 1f)
                {
                    angDrag = 1f;
                }
                else
                {
                    speedNow = MathF.Sqrt(speedSq);
                    float s = speedNow < 0.1f ? 0.1f : speedNow;
                    float x = 1f - s;
                    angDrag = _angularDragSlow * x * x;
                }

                if (angDrag != currentAngDrag)
                {
                    _ballBody.angularDrag = angDrag;
                    currentAngDrag = angDrag;
                }
                long s1 = SimClock.Now();

                // Movers farther than the ball can travel this step are not written to
                // their physics body. They still advance their own rotation in floats.
                if (motionCount > 0)
                {
                    if (speedNow < 0f)
                        speedNow = MathF.Sqrt(speedSq);
                    float ballMargin = speedNow * step + 0.25f;
                    for (int m = 0; m < motionCount; m++)
                    {
                        if (_motionObjects[m].StepFast(step, currentPosition, _ballRadius, ballMargin))
                            moverWrites++;
                    }
                }
                long s2 = SimClock.Now();

                Vector3 velocityBefore = currentVelocity;
                _physics.Simulate(step);
                long s3 = SimClock.Now();

                simulated += step;
                Vector3 position = _ballBody.position;
                currentPosition = position;
                Vector3 velocityAfter = _ballBody.velocity;
                currentVelocity = velocityAfter;
                speedSq = velocityAfter.x * velocityAfter.x +
                          velocityAfter.y * velocityAfter.y +
                          velocityAfter.z * velocityAfter.z;

                // Instant boosters fire once when the ball enters their trigger.
                if (effectCount > 0)
                {
                    bool instantChanged = false;
                    for (int z = 0; z < effectCount; z++)
                    {
                        var zone = _effectZones[z];
                        if (zone.Kind != EffectKind.InstantBooster)
                            continue;

                        bool overlaps = zone.Shape.Overlaps(position, _ballRadius);
                        if (overlaps && !zone.Inside)
                        {
                            float currentSpeed = MathF.Sqrt(speedSq);
                            float newSpeed = zone.Speed > currentSpeed ? zone.Speed : currentSpeed;
                            currentVelocity.x = zone.Direction.x * newSpeed;
                            currentVelocity.y = zone.Direction.y * newSpeed;
                            currentVelocity.z = zone.Direction.z * newSpeed;
                            _ballBody.velocity = currentVelocity;
                            speedSq = newSpeed * newSpeed;

                            if (zone.ModifyAngular)
                            {
                                Vector3 angVel = _ballBody.angularVelocity;
                                float curAngSpeed = MathF.Sqrt(angVel.x * angVel.x + angVel.y * angVel.y + angVel.z * angVel.z);
                                float angularSpeed = curAngSpeed > newSpeed ? curAngSpeed : newSpeed;
                                Vector3 nextAng = default;
                                nextAng.x = zone.AngularDirection.x * angularSpeed;
                                nextAng.y = zone.AngularDirection.y * angularSpeed;
                                nextAng.z = zone.AngularDirection.z * angularSpeed;
                                _ballBody.angularVelocity = nextAng;
                            }

                            instantChanged = true;
                        }

                        zone.Inside = overlaps;
                    }

                    if (instantChanged)
                        velocityAfter = currentVelocity;
                }

                if (portalCount > 0 && TryApplyPortalZones(ref position, ref currentVelocity, ref lastPoint, ref teleports))
                {
                    currentPosition = position;
                    velocityAfter = currentVelocity;
                    speedSq = currentVelocity.x * currentVelocity.x +
                              currentVelocity.y * currentVelocity.y +
                              currentVelocity.z * currentVelocity.z;
                }

                // Trace and impact collection only feed logs.
                if (collectTrace)
                {
                    if (stepIndex % TraceEverySteps == 0)
                        _trace.Add(new SimSample(simulated, position, velocityAfter, _ballBody.angularVelocity));

                    if (stepIndex - lastEventStep >= EventCooldownSteps)
                    {
                        float dvx = velocityAfter.x - velocityBefore.x;
                        float dvy = velocityAfter.y - velocityBefore.y;
                        float dvz = velocityAfter.z - velocityBefore.z;
                        if (dvx * dvx + dvy * dvy + dvz * dvz > 9f)
                        {
                            Vector3 dv = default;
                            dv.x = dvx;
                            dv.y = dvy;
                            dv.z = dvz;
                            _events.Add(new SimEvent(simulated, position, dv));
                            lastEventStep = stepIndex;
                        }
                    }
                }

                float pdx = position.x - lastPoint.x;
                float pdy = position.y - lastPoint.y;
                float pdz = position.z - lastPoint.z;
                if (pdx * pdx + pdy * pdy + pdz * pdz >= 0.0025f)
                {
                    _points.Add(position);
                    lastPoint = position;
                }

                if (holeCount > 0)
                {
                    for (int z = 0; z < holeCount; z++)
                    {
                        if (_holeZones[z].Overlaps(position, _ballRadius))
                        {
                            inHole = true;
                            break;
                        }
                    }
                }

                long s4 = SimClock.Now();
                preTicks += s1 - s0;
                moveTicks += s2 - s1;
                physTicks += s3 - s2;
                postTicks += s4 - s3;
                s0 = s4;

                i = stepIndex + 1;

                if (inHole)
                {
                    finished = true;
                    break;
                }

                if (position.y < minY)
                {
                    finished = true;
                    break;
                }

                // Ignore the first steps: a fresh body can read as still before gravity acts.
                if (stepIndex > 6 && speedSq < 0.0064f)
                {
                    if (++stillFrames >= 10)
                    {
                        stopped = true;
                        finished = true;
                        break;
                    }
                }
                else
                {
                    stillFrames = 0;
                }

                if (_points.Count >= maxPoints)
                {
                    finished = true;
                    break;
                }

                if (budgetTicks != long.MaxValue && s4 - chunkStart >= budgetTicks)
                    break;
            }
        }
        finally
        {
            if (changedWorkers)
                try { JobsUtility.JobWorkerCount = prevWorkers; } catch { }
            if (changedAutoSync)
                try { Physics.autoSyncTransforms = prevAutoSync; } catch { }
        }

        _jobIndex = i;
        _jobCurrentVelocity = currentVelocity;
        _jobCurrentPosition = currentPosition;
        _jobCurrentDrag = currentDrag;
        _jobCurrentAngDrag = currentAngDrag;
        _jobSimulated = simulated;
        _jobStillFrames = stillFrames;
        _jobLastEventStep = lastEventStep;
        _jobMoverWrites = moverWrites;
        _jobTeleports = teleports;
        _jobStopped = stopped;
        _jobInHole = inHole;

        _jobElapsedTicks += SimClock.Now() - chunkStart;
        _jobPreTicks += preTicks;
        _jobMoveTicks += moveTicks;
        _jobPhysTicks += physTicks;
        _jobPostTicks += postTicks;

        if (finished || i >= maxSteps)
            _jobFinished = true;

        return _jobFinished;
    }

    /// <summary>Returns the finished prediction and clears the job.</summary>
    public TrajectoryResult FinishPrediction()
    {
        if (!_jobRunning)
            return TrajectoryResult.Empty;

        _jobRunning = false;
        double toMs = SimClock.MsPerTick;
        LastTiming = new SimTiming
        {
            TotalMs = _jobElapsedTicks * toMs,
            PreMs = _jobPreTicks * toMs,
            MoverMs = _jobMoveTicks * toMs,
            PhysicsMs = _jobPhysTicks * toMs,
            PostMs = _jobPostTicks * toMs,
            Steps = _jobIndex,
            MoverWrites = _jobMoverWrites,
            MoversTotal = _jobMoversTotal,
        };

        Vector3 end = _points[_points.Count - 1];
        return new TrajectoryResult(
            _points.ToArray(),
            end,
            _jobSimulated,
            _jobStopped,
            _jobInHole,
            _jobCollectTrace ? _trace.ToArray() : Array.Empty<SimSample>(),
            _jobCollectTrace ? _events.ToArray() : Array.Empty<SimEvent>());
    }

    private static bool ResultsMatch(TrajectoryResult reference, TrajectoryResult fast, out string detail)
    {
        const float toleranceMm = 0.5f;

        int count = Math.Min(reference.Points.Length, fast.Points.Length);
        float maxDistanceSq = 0f;
        for (int i = 0; i < count; i++)
        {
            float dx = reference.Points[i].x - fast.Points[i].x;
            float dy = reference.Points[i].y - fast.Points[i].y;
            float dz = reference.Points[i].z - fast.Points[i].z;
            float d = dx * dx + dy * dy + dz * dz;
            if (d > maxDistanceSq)
                maxDistanceSq = d;
        }

        float ex = reference.End.x - fast.End.x;
        float ey = reference.End.y - fast.End.y;
        float ez = reference.End.z - fast.End.z;
        float endMm = (float)Math.Sqrt(ex * ex + ey * ey + ez * ez) * 1000f;
        float maxMm = (float)Math.Sqrt(maxDistanceSq) * 1000f;
        float durationDiff = Math.Abs(reference.Duration - fast.Duration);

        bool match =
            reference.Points.Length == fast.Points.Length &&
            reference.InHole == fast.InHole &&
            reference.Stopped == fast.Stopped &&
            maxMm <= toleranceMm &&
            endMm <= toleranceMm &&
            durationDiff <= 0.0005f;

        detail =
            $"pts={reference.Points.Length}/{fast.Points.Length} dur={reference.Duration:F3}/{fast.Duration:F3} " +
            $"maxDiff={maxMm:F3}mm endDiff={endMm:F3}mm " +
            $"hole={reference.InHole}/{fast.InHole} stopped={reference.Stopped}/{fast.Stopped}";
        return match;
    }

    /// <summary>
    /// One-shot timing test on the preview scene. Shows what drives the cost of one
    /// physics step: the scene itself, the collision mode, or a collider type.
    /// </summary>
    public void RunPhysicsBenchmark(Vector3 origin, float step, float simulatedSeconds)
    {
        if (!CanSimulate())
            return;

        try
        {
            step = Mathf.Clamp(step, 0.002f, 0.05f);
            int steps = Mathf.Clamp(Mathf.CeilToInt(simulatedSeconds / step), 20, 400);
            CollisionDetectionMode ccd = _ballBody.collisionDetectionMode;

            double full = TimeStepsPerStep(origin, step, steps);
            _colliderRoot.SetActive(false);
            double ballOnly = TimeStepsPerStep(origin, step, steps);
            _colliderRoot.SetActive(true);

            _ballBody.collisionDetectionMode = CollisionDetectionMode.Discrete;
            double discrete = TimeStepsPerStep(origin, step, steps);
            _ballBody.collisionDetectionMode = CollisionDetectionMode.Continuous;
            double continuous = TimeStepsPerStep(origin, step, steps);
            _ballBody.collisionDetectionMode = ccd;

            SetCollidersEnabled(_meshCopies, false);
            double noMesh = TimeStepsPerStep(origin, step, steps);
            SetCollidersEnabled(_terrainCopies, false);
            double noMeshNoTerrain = TimeStepsPerStep(origin, step, steps);
            SetCollidersEnabled(_meshCopies, true);
            double noTerrain = TimeStepsPerStep(origin, step, steps);
            SetCollidersEnabled(_terrainCopies, true);

            SetCollidersEnabled(_solidCopies, false);
            double noSolids = TimeStepsPerStep(origin, step, steps);
            SetCollidersEnabled(_solidCopies, true);

            bool defAutoSync = false;
            int defWorkers = -1;
            double noAutoSync = double.NaN;
            double workers0 = double.NaN;
            double workers1 = double.NaN;
            double noSyncW0 = double.NaN;
            try
            {
                defAutoSync = Physics.autoSyncTransforms;
                Physics.autoSyncTransforms = false;
                noAutoSync = TimeStepsPerStep(origin, step, steps);
                Physics.autoSyncTransforms = defAutoSync;
            }
            catch { }

            try
            {
                defWorkers = JobsUtility.JobWorkerCount;
                JobsUtility.JobWorkerCount = 0;
                workers0 = TimeStepsPerStep(origin, step, steps);
                JobsUtility.JobWorkerCount = 1;
                workers1 = TimeStepsPerStep(origin, step, steps);
                Physics.autoSyncTransforms = false;
                JobsUtility.JobWorkerCount = 0;
                noSyncW0 = TimeStepsPerStep(origin, step, steps);
                JobsUtility.JobWorkerCount = defWorkers;
                Physics.autoSyncTransforms = defAutoSync;
            }
            catch
            {
                try { if (defWorkers >= 0) JobsUtility.JobWorkerCount = defWorkers; } catch { }
                try { Physics.autoSyncTransforms = defAutoSync; } catch { }
            }

            _ballBody.collisionDetectionMode = ccd;
            ResetBallForBenchmark(origin);

            Plugin.Log.LogInfo(
                $"Trajectory: bench ms/step full={full:F3} ballOnly={ballOnly:F3} discrete={discrete:F3} continuous={continuous:F3} " +
                $"noMesh={noMesh:F3} noTerrain={noTerrain:F3} noMeshNoTerrain={noMeshNoTerrain:F3} noBoxCap={noSolids:F3} " +
                $"noAutoSync={noAutoSync:F3} workers0={workers0:F3} workers1={workers1:F3} noSyncW0={noSyncW0:F3} " +
                $"defAutoSync={defAutoSync} defWorkers={defWorkers} " +
                $"copies={_solidCopies.Count}box+{_meshCopies.Count}mesh+{_terrainCopies.Count}terrain steps={steps}");
        }
        catch (Exception e)
        {
            Plugin.Log.LogWarning($"Trajectory: bench failed: {e.GetType().Name}: {e.Message}");
            try
            {
                _colliderRoot.SetActive(true);
                SetCollidersEnabled(_meshCopies, true);
                SetCollidersEnabled(_terrainCopies, true);
                SetCollidersEnabled(_solidCopies, true);
            }
            catch { }
        }
    }

    private double TimeStepsPerStep(Vector3 origin, float step, int steps)
    {
        ResetBallForBenchmark(origin);
        for (int i = 0; i < 5; i++)
            _physics.Simulate(step);

        long start = SimClock.Now();
        for (int i = 0; i < steps; i++)
            _physics.Simulate(step);
        return SimClock.ToMs(SimClock.Now() - start) / steps;
    }

    private void ResetBallForBenchmark(Vector3 origin)
    {
        _ballBody.velocity = Vector3.zero;
        _ballBody.angularVelocity = Vector3.zero;
        _ballBody.position = origin;
        _ballBody.rotation = Quaternion.identity;
        _ballBody.WakeUp();
        _ballBody.velocity = Vector3.zero;
        _ballBody.drag = _initialDrag < 0f ? 0f : _initialDrag;
        _ballBody.angularDrag = 1f;
    }

    private static void SetCollidersEnabled(List<Collider> colliders, bool value)
    {
        for (int i = 0; i < colliders.Count; i++)
        {
            try { colliders[i].enabled = value; } catch { }
        }
    }
}
