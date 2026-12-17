using System;
using GolfTrajectory.Game;
using GolfTrajectory.Rendering;
using GolfTrajectory.Simulation;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;

namespace GolfTrajectory;

public class TrajectoryController : MonoBehaviour
{
    private readonly PhysicsSceneSimulator _simulator = new();
    private readonly TrajectoryLine _line = new();

    private BallMovement _ball;
    private bool _faulted;
    private bool _userHidden;

    private int _lastHits = -1;
    private int _lastHole = -1;
    private float _lastPower;
    private Vector3 _lastAim = Vector3.forward;

    private bool _awaitingLaunch;
    private float _awaitingSince;
    private float _shotPower;
    private Vector3 _shotAim = Vector3.forward;

    private bool _shotInFlight;
    private float _restSince = -1f;
    private float _shotStart;
    private float _nextDragLog;
    private Vector3? _predictedForShot;
    private float _shotDrawnPower;
    private float _shotDrawnSpeed;
    private Vector3 _shotDrawnVelocity;

    private float _nextSim;
    private float _nextRefresh;
    private bool _jobActive;
    private bool _jobIsStability;
    private float _jobPower;
    private Vector3 _jobAim = Vector3.forward;
    private Vector3 _jobVelocity;
    private long _jobStart;
    private bool _stabilityPending;
    private int _stabilityProbeIndex;
    private bool _stabilityRisky;
    private bool _lastInHoleRisky;
    private Vector3 _stabilityPos;
    private float _stabilityPower;
    private Vector3 _stabilityAim = Vector3.forward;
    private float _lastFrameSimMs;
    private float _autoBudgetMs;
    private int _restartsSincePublish;
    private Vector3 _worldAnchor;
    private float _simPower = -1f;
    private Vector3 _simAim = Vector3.forward;
    private Vector3 _predictedEnd;
    private Vector3 _drawnEnd;
    private float _drawnPower;
    private float _drawnSpeed;
    private Vector3 _drawnVelocity;
    private bool _drawnValid;
    private Vector3[] _drawnPoints;
    private SimSample[] _drawnTrace;
    private SimEvent[] _drawnEvents;
    private float _drawnDuration;
    private bool _drawnStopped;
    private bool _drawnInHole;
    private float _lastSimMs;
    private string _worldKey;
    private BallProfile _profile;
    private bool _hasProfile;
    private float _lastLoggedPower = float.NaN;
    private float _nextDiag;
    private int _selfTestSceneHandle = -1;

    static TrajectoryController()
    {
        ClassInjector.RegisterTypeInIl2Cpp<TrajectoryController>();
    }

    public TrajectoryController(IntPtr ptr) : base(ptr) { }

    private void Update()
    {
        if (_faulted)
            return;

        try
        {
            Tick();
        }
        catch (Exception e)
        {
            _faulted = true;
            CancelJob();
            _line.Hide();
            Plugin.Log.LogError($"Trajectory preview stopped after an error: {e}");
        }
    }

    private void OnDestroy()
    {
        CancelJob();
        _line.Dispose();
        _simulator.Dispose();
    }

    private void Tick()
    {
        if (!TrajectoryConfig.Enabled.Value)
        {
            Hide();
            return;
        }

        if (Input.GetKeyDown(TrajectoryConfig.ToggleKeyCode))
        {
            _userHidden = !_userHidden;
            Plugin.Log.LogInfo(_userHidden ? "Trajectory: preview off." : "Trajectory: preview on.");
            if (_userHidden)
                Hide();
        }

        if (_userHidden)
        {
            Hide();
            return;
        }

        if (!BallAccess.TryGet(out var ball))
        {
            if (Input.GetMouseButton(0) && Time.unscaledTime >= _nextDiag)
            {
                _nextDiag = Time.unscaledTime + 1f;
                Plugin.Log.LogInfo("Trajectory: aiming but no local ball found.");
            }

            Hide();
            return;
        }

        if (!BallStateReader.TryRead(ball, out var state))
        {
            Hide();
            return;
        }

        _ball = ball;

        if (TrajectoryConfig.Verbose.Value &&
            (float.IsNaN(_lastLoggedPower) || Mathf.Abs(state.Power - _lastLoggedPower) >= 0.25f))
        {
            _lastLoggedPower = state.Power;
            Plugin.Log.LogInfo($"Trajectory: HitForce={state.Power:F2}, speed={state.Speed:F2}, hole={state.Hole}");
        }

        if (_lastHits < 0)
        {
            _lastHits = state.Hits;
            _lastHole = state.Hole;
            return;
        }

        bool newHole = state.Hole != _lastHole || state.Hits < _lastHits;
        bool shotStarted = state.Hits > _lastHits;
        _lastHole = state.Hole;
        _lastHits = state.Hits;

        if (newHole)
        {
            ResetShot();
            _worldKey = null;
            Hide();
            return;
        }

        // Rebuild when the scene or hole changes, or when the stationary ball has
        // moved far enough that the culled collider window should re-center.
        if (state.Scene.IsValid())
        {
            string key = state.Scene.name + "#" + state.Scene.handle + "#" + state.Hole;
            bool needRebuild = key != _worldKey;
            if (!needRebuild && state.Speed <= TrajectoryConfig.StationarySpeed.Value)
            {
                float radius = TrajectoryConfig.ColliderRadius.Value;
                if (radius > 0f)
                {
                    float drift = radius * 0.4f;
                    if ((state.Position - _worldAnchor).sqrMagnitude > drift * drift)
                        needRebuild = true;
                }
            }

            if (needRebuild)
                EnsureWorld(state, key);
        }

        if (Input.GetMouseButton(0) && Time.unscaledTime >= _nextDiag)
        {
            _nextDiag = Time.unscaledTime + 1f;
            string rbState = "";
            try
            {
                var rb = ball.m_rigidBody;
                if (!ReferenceEquals(rb, null) && rb.Pointer != IntPtr.Zero)
                    rbState = $" rbVel={rb.velocity.magnitude:F2} rbAng={rb.angularVelocity.magnitude:F2}";
            }
            catch
            {
                // Diagnostics must never break the preview.
            }

            var timing = _simulator.LastTiming;
            Plugin.Log.LogInfo(
                $"Trajectory: aiming power={state.Power:F1} speed={state.Speed:F2} done={state.HoleDone} " +
                $"hole={state.Hole} scene='{state.Scene.name}' world='{_worldKey}' line={_line.IsVisible} " +
                $"sim={_lastSimMs:F0}ms fast={timing.TotalMs:F1}ms phys={timing.PhysicsMs:F1} move={timing.MoverMs:F1} " +
                $"pre={timing.PreMs:F1} post={timing.PostMs:F1} steps={timing.Steps} " +
                $"moverWrites={timing.MoverWrites}/{timing.MoversTotal} verify={TrajectoryConfig.Verify.Value} " +
                $"dur={_drawnDuration:F1}s stop={_drawnStopped} end={_drawnEnd}{rbState}" +
                BallFields(ball));
        }

        if (shotStarted && _lastPower > 0f)
        {
            _shotPower = _lastPower;
            _shotAim = _lastAim;
            _awaitingLaunch = true;
            _awaitingSince = Time.unscaledTime;
            _shotInFlight = true;
            _restSince = -1f;
            _shotStart = Time.unscaledTime;
            _nextDragLog = Time.unscaledTime;

            // Compare against the last path that was actually drawn, not the last
            // simulation slot: the line the player saw can be up to RefreshMs old.
            _predictedForShot = _drawnValid ? _drawnEnd : (Vector3?)null;
            _shotDrawnPower = _drawnPower;
            _shotDrawnSpeed = _drawnSpeed;
            _shotDrawnVelocity = _drawnVelocity;
            _drawnValid = false;

            string drawnEnd = _predictedForShot.HasValue ? _predictedForShot.Value.ToString() : "none";
            Plugin.Log.LogInfo(
                $"Trajectory: shot start power={_shotPower:F2} aim=({_shotAim.x:F3},{_shotAim.z:F3}) " +
                $"drawnPower={_shotDrawnPower:F2} drawnSpeed={_shotDrawnSpeed:F2} drawnVel={_shotDrawnVelocity} drawnEnd={drawnEnd} " +
                $"drawnDur={_drawnDuration:F2}s drawnStopped={_drawnStopped} drawnInHole={_drawnInHole} drawnRisky={_stabilityRisky} drawnPoints={_drawnPoints?.Length ?? 0}");

            if (_drawnPoints != null && _drawnPoints.Length > 1)
            {
                var path = new System.Text.StringBuilder("Trajectory: preview path");
                for (int i = 0; i < _drawnPoints.Length; i += 100)
                    path.Append($" [{i}]={_drawnPoints[i]}");
                Plugin.Log.LogInfo(path.ToString());
            }

            LogPreviewTrace();

            Hide();
        }

        LearnFromShot(state);
        CheckAccuracy(state);

        if (shotStarted)
            return;

        if (state.HoleDone || state.Speed > TrajectoryConfig.StationarySpeed.Value)
        {
            Hide();
            return;
        }

        if (state.Power <= 0.001f)
        {
            Hide();
            return;
        }

        if (TrajectoryConfig.RequireHold.Value && !AimInput.IsShootHeld())
        {
            Hide();
            return;
        }

        Vector3 aim = AimInput.FlatForward();
        _lastPower = state.Power;
        _lastAim = aim;

        if (TrajectoryConfig.Verify.Value)
        {
            // Test mode: run the reference and fast simulations back to back,
            // blocking, and compare the two results.
            _lastFrameSimMs = 0f;
            if (Time.unscaledTime < _nextSim)
                return;

            // Moving objects change the path even when power and aim stay the same, so
            // keep refreshing every RefreshMs while the level has moving colliders.
            // Otherwise keep the drawn line tight to the live aim: 0.3 deg was 0.24 m
            // at 46 m, and that was enough to change the result on hole 5's bowl rim.
            if (_simulator.MotionCount == 0 &&
                Mathf.Abs(state.Power - _simPower) < 0.001f && Vector3.Angle(aim, _simAim) < 0.02f)
                return;

            Predict(state, aim);
            return;
        }

        bool unchangedInput = Mathf.Abs(state.Power - _simPower) < 0.001f && Vector3.Angle(aim, _simAim) < 0.02f;

        if (_jobActive && _jobIsStability && !unchangedInput)
        {
            // Never let a background stability probe delay a live aim/power change.
            CancelJob();
            ClearStability();
        }
        else if (_jobActive && !_jobIsStability && _drawnValid && _restartsSincePublish < 1)
        {
            bool powerJumped = Mathf.Abs(state.Power - _jobPower) > 250f;
            bool aimJumped = Vector3.Angle(aim, _jobAim) > 1.5f;
            if (powerJumped || aimJumped)
            {
                CancelJob();
                _restartsSincePublish++;
            }
        }

        if (!_jobActive)
        {
            _lastFrameSimMs = 0f;
            bool needPrimary = !(unchangedInput && (_simulator.MotionCount == 0 || Time.unscaledTime < _nextRefresh)) &&
                               !(_simPower < 0f && Time.unscaledTime < _nextRefresh);

            if (needPrimary)
            {
                ClearStability();
                StartJob(state, aim);
            }
            else if (_stabilityPending)
            {
                StartStabilityProbe();
            }

            if (!_jobActive)
                return;
        }

        double budget = FrameBudgetMs();
        long frameStart = SimClock.Now();
        bool done = _simulator.AdvancePrediction(budget);
        double spentMs = SimClock.ToMs(SimClock.Now() - frameStart);
        if (!done)
        {
            _lastFrameSimMs = (float)spentMs;
            return;
        }

        if (_jobIsStability)
            CompleteStabilityProbe();
        else
            CompleteJob();

        bool sameInput = Mathf.Abs(state.Power - _simPower) < 0.001f && Vector3.Angle(aim, _simAim) < 0.02f;
        bool needNext = !(sameInput && (_simulator.MotionCount == 0 || Time.unscaledTime < _nextRefresh)) &&
                        !(_simPower < 0f && Time.unscaledTime < _nextRefresh);
        if (needNext)
        {
            ClearStability();
            StartJob(state, aim);
        }
        else if (_stabilityPending)
        {
            StartStabilityProbe();
        }

        double remaining = budget - spentMs;
        if (_jobActive && remaining >= 0.5)
        {
            if (_simulator.AdvancePrediction(remaining))
            {
                if (_jobIsStability)
                    CompleteStabilityProbe();
                else
                    CompleteJob();
            }
            spentMs = SimClock.ToMs(SimClock.Now() - frameStart);
        }

        _lastFrameSimMs = (float)spentMs;
    }

    private Vector3 PredictShotVelocity(float power, Vector3 aim)
    {
        return ShotModel.PredictExactVelocity(_ball, _profile, power, aim);
    }

    /// <summary>Blocking prediction for Verify mode. The normal aiming path is sliced.</summary>
    private void Predict(BallState state, Vector3 aim)
    {
        if (!state.Scene.IsValid() || _worldKey == null)
            return;

        ApplyProfileIfChanged();

        Vector3 velocity = PredictShotVelocity(state.Power, aim);
        float step = TrajectoryConfig.FixedStep.Value > 0f
            ? TrajectoryConfig.FixedStep.Value
            : Time.fixedDeltaTime;

        long started = SimClock.Now();
        TrajectoryResult result = _simulator.Simulate(state.Position, velocity, step, TrajectoryConfig.MaxSeconds.Value);
        double milliseconds = SimClock.ToMs(SimClock.Now() - started);

        _nextSim = Time.unscaledTime + Mathf.Max(10, TrajectoryConfig.RefreshMs.Value) / 1000f;
        _simPower = state.Power;
        _simAim = aim;

        PublishResult(state.Position, state.Power, aim, velocity, result, milliseconds, queueStability: false);
    }

    /// <summary>Starts a sliced prediction from the current aim and power.</summary>
    private void StartJob(BallState state, Vector3 aim)
    {
        if (!state.Scene.IsValid() || _worldKey == null)
            return;

        ApplyProfileIfChanged();

        Vector3 velocity = PredictShotVelocity(state.Power, aim);
        float step = TrajectoryConfig.FixedStep.Value > 0f
            ? TrajectoryConfig.FixedStep.Value
            : Time.fixedDeltaTime;

        if (!_simulator.BeginPrediction(state.Position, velocity, step, TrajectoryConfig.MaxSeconds.Value))
            return;

        _jobActive = true;
        _jobIsStability = false;
        _jobPower = state.Power;
        _jobAim = aim;
        _jobVelocity = velocity;
        _jobStart = SimClock.Now();
        _stabilityPos = state.Position;
    }

    /// <summary>Publishes a finished sliced prediction and updates the refresh time.</summary>
    private void CompleteJob()
    {
        if (!_jobActive)
            return;

        _jobActive = false;
        _jobIsStability = false;
        _restartsSincePublish = 0;
        TrajectoryResult result = _simulator.FinishPrediction();
        double milliseconds = SimClock.ToMs(SimClock.Now() - _jobStart);

        _simPower = _jobPower;
        _simAim = _jobAim;
        _nextRefresh = Time.unscaledTime + Mathf.Max(0, TrajectoryConfig.RefreshMs.Value) / 1000f;

        PublishResult(_stabilityPos, _jobPower, _jobAim, _jobVelocity, result, milliseconds, queueStability: true);
    }

    /// <summary>
    /// Starts the next background perturbation probe (+power, -power, +yaw, -yaw)
    /// to test whether a predicted hole-in is solid or a knife-edge rim graze.
    /// </summary>
    private void StartStabilityProbe()
    {
        if (!_stabilityPending || _stabilityProbeIndex >= 4 || _worldKey == null)
        {
            _stabilityPending = false;
            return;
        }

        float pct = Mathf.Clamp(TrajectoryConfig.StabilityPowerPercent.Value, 0f, 10f) * 0.01f;
        float deg = Mathf.Clamp(TrajectoryConfig.StabilityAimDegrees.Value, 0f, 5f);

        float probePower = _stabilityPower;
        Vector3 probeAim = _stabilityAim;
        switch (_stabilityProbeIndex)
        {
            case 0:
                if (pct <= 0f) { _stabilityProbeIndex++; StartStabilityProbe(); return; }
                probePower = _stabilityPower * (1f + pct);
                break;
            case 1:
                if (pct <= 0f) { _stabilityProbeIndex++; StartStabilityProbe(); return; }
                probePower = Mathf.Max(1f, _stabilityPower * (1f - pct));
                break;
            case 2:
                if (deg <= 0f) { _stabilityProbeIndex++; StartStabilityProbe(); return; }
                probeAim = Quaternion.Euler(0f, deg, 0f) * _stabilityAim;
                break;
            case 3:
                if (deg <= 0f) { MarkStabilitySafe(); return; }
                probeAim = Quaternion.Euler(0f, -deg, 0f) * _stabilityAim;
                break;
        }

        Vector3 velocity = PredictShotVelocity(probePower, probeAim);
        float step = TrajectoryConfig.FixedStep.Value > 0f
            ? TrajectoryConfig.FixedStep.Value
            : Time.fixedDeltaTime;

        if (!_simulator.BeginPrediction(_stabilityPos, velocity, step, TrajectoryConfig.MaxSeconds.Value))
        {
            _stabilityPending = false;
            return;
        }

        _jobActive = true;
        _jobIsStability = true;
    }

    private void CompleteStabilityProbe()
    {
        if (!_jobActive)
            return;

        _jobActive = false;
        _jobIsStability = false;
        TrajectoryResult probe = _simulator.FinishPrediction();

        if (!probe.InHole)
        {
            _stabilityRisky = true;
            _lastInHoleRisky = true;
            _stabilityPending = false;
            _line.SetColor(ParseColor(TrajectoryConfig.RiskyHoleColor.Value));
            return;
        }

        _stabilityProbeIndex++;
        if (_stabilityProbeIndex >= 4)
            MarkStabilitySafe();
    }

    private void MarkStabilitySafe()
    {
        _stabilityPending = false;
        _stabilityRisky = false;
        if (_lastInHoleRisky)
        {
            _lastInHoleRisky = false;
            _line.SetColor(ParseColor(TrajectoryConfig.HoleColor.Value));
        }
    }

    private void ClearStability()
    {
        _stabilityPending = false;
        _stabilityProbeIndex = 0;
        _stabilityRisky = false;
    }

    private void CancelJob()
    {
        if (!_jobActive)
            return;
        _jobActive = false;
        _jobIsStability = false;
        _simulator.CancelPrediction();
    }

    private void ApplyProfileIfChanged()
    {
        BallProfile profile = BallProfileReader.Read(_ball);
        if (_hasProfile && SameProfile(profile, _profile))
            return;

        _profile = profile;
        _hasProfile = true;
        _simulator.UpdateProfile(profile);
    }

    /// <summary>
    /// Main-thread time this frame's slice may use. With FrameBudgetMs = 0 it adapts
    /// around TargetFps without letting VSync idle time shrink the budget.
    /// </summary>
    private double FrameBudgetMs()
    {
        float fixedBudget = TrajectoryConfig.FrameBudgetMs.Value;
        if (fixedBudget > 0f)
            return fixedBudget;

        int target = Mathf.Clamp(TrajectoryConfig.TargetFps.Value, 20, 240);
        float targetMs = 1000f / target;
        float maxBudget = Mathf.Clamp(targetMs * 0.75f, 1f, 16f);

        if (_autoBudgetMs <= 0f)
        {
            _autoBudgetMs = maxBudget;
            return _autoBudgetMs;
        }

        if (_lastFrameSimMs > 0f)
        {
            float frameMs = Time.unscaledDeltaTime * 1000f;
            if (frameMs > targetMs + 0.5f)
                _autoBudgetMs -= (frameMs - targetMs) * 0.5f;
            else
                _autoBudgetMs += 0.5f;
        }

        _autoBudgetMs = Mathf.Clamp(_autoBudgetMs, 0.5f, maxBudget);
        return _autoBudgetMs;
    }

    private void PublishResult(Vector3 position, float power, Vector3 aim, Vector3 velocity, TrajectoryResult result, double milliseconds, bool queueStability)
    {
        if (result.Points.Length < 2)
        {
            Hide();
            return;
        }

        _predictedEnd = result.End;
        _drawnEnd = result.End;
        _drawnPower = power;
        _drawnSpeed = velocity.magnitude;
        _drawnVelocity = velocity;
        _drawnValid = true;
        _drawnPoints = result.Points;
        _drawnTrace = result.Trace;
        _drawnEvents = result.Events;
        _drawnDuration = result.Duration;
        _drawnStopped = result.Stopped;
        _drawnInHole = result.InHole;
        _lastSimMs = (float)milliseconds;
        if (queueStability && _drawnInHole && TrajectoryConfig.StabilityCheck.Value)
        {
            _stabilityPending = true;
            _stabilityProbeIndex = 0;
            _stabilityRisky = _lastInHoleRisky;
            _stabilityPos = position;
            _stabilityPower = power;
            _stabilityAim = aim;
        }
        else
        {
            _stabilityPending = false;
            _stabilityProbeIndex = 0;
            _stabilityRisky = false;
            if (!_drawnInHole)
                _lastInHoleRisky = false;
        }

        string colorValue = !_drawnInHole
            ? TrajectoryConfig.NoHoleColor.Value
            : (_stabilityRisky ? TrajectoryConfig.RiskyHoleColor.Value : TrajectoryConfig.HoleColor.Value);
        _line.Show(result.Points, ParseColor(colorValue), TrajectoryConfig.LineWidth.Value);

        if (TrajectoryConfig.Verbose.Value)
        {
            float ratio = milliseconds > 0.01 ? (float)(result.Duration / (milliseconds / 1000.0)) : 0f;
            var timing = _simulator.LastTiming;
            Plugin.Log.LogInfo(
                $"Trajectory: power={power:F2} simulated {result.Duration:F1}s in {milliseconds:F1} ms " +
                $"({ratio:F0}x real time), fast={timing.TotalMs:F1}ms phys={timing.PhysicsMs:F1} move={timing.MoverMs:F1} " +
                $"pre={timing.PreMs:F1} post={timing.PostMs:F1} steps={timing.Steps} " +
                $"moverWrites={timing.MoverWrites}/{timing.MoversTotal}, {result.Points.Length} points, end {result.End}, " +
                $"stopped={result.Stopped}, inHole={result.InHole}, colliders={_simulator.ColliderCount}");
        }
    }

    private void EnsureWorld(BallState state, string key)
    {
        if (!state.Scene.IsValid())
            return;

        CancelJob();
        BallProfile profile = BallProfileReader.Read(_ball);
        _simulator.Rebuild(state.Scene, profile, key, state.Position);
        _worldAnchor = state.Position;
        _profile = profile;
        _hasProfile = true;
        _worldKey = key;

        // One full check per loaded level, not per hole, so hole changes stay quick.
        if (state.Scene.handle != _selfTestSceneHandle)
        {
            _selfTestSceneHandle = state.Scene.handle;
            if (TrajectoryConfig.Verify.Value || TrajectoryConfig.SelfTest.Value)
            {
                RunSelfTest(state);
                float step = TrajectoryConfig.FixedStep.Value > 0f ? TrajectoryConfig.FixedStep.Value : Time.fixedDeltaTime;
                _simulator.RunPhysicsBenchmark(state.Position, step, 0.5f);
            }
        }
    }

    /// <summary>
    /// Runs one full prediction right after the level is copied, so the fast path can
    /// be checked against the reference path even before the player holds aim.
    /// </summary>
    private void RunSelfTest(BallState state)
    {
        if (!TrajectoryConfig.Verify.Value && !TrajectoryConfig.SelfTest.Value)
            return;

        try
        {
            Vector3 aim = AimInput.FlatForward();
            Vector3 velocity = ShotModel.PredictVelocity(TrajectoryConfig.PowerMax.Value * 0.6f, aim);
            float step = TrajectoryConfig.FixedStep.Value > 0f ? TrajectoryConfig.FixedStep.Value : Time.fixedDeltaTime;
            long start = Simulation.SimClock.Now();
            TrajectoryResult result = _simulator.Simulate(state.Position, velocity, step, TrajectoryConfig.MaxSeconds.Value, true);
            double totalMs = Simulation.SimClock.ToMs(Simulation.SimClock.Now() - start);
            var timing = _simulator.LastTiming;
            Plugin.Log.LogInfo(
                $"Trajectory: self-test '{_worldKey}' fast={timing.TotalMs:F1}ms total={totalMs:F1}ms " +
                $"phys={timing.PhysicsMs:F1} move={timing.MoverMs:F1} steps={timing.Steps} " +
                $"moverWrites={timing.MoverWrites}/{timing.MoversTotal} points={result.Points.Length} end={result.End} " +
                $"stopped={result.Stopped} inHole={result.InHole}");
        }
        catch (Exception e)
        {
            Plugin.Log.LogWarning($"Trajectory: self-test failed: {e.GetType().Name}");
        }
    }

    private static bool SameProfile(in BallProfile a, in BallProfile b)
    {
        return a.Radius == b.Radius &&
               a.Center.x == b.Center.x && a.Center.y == b.Center.y && a.Center.z == b.Center.z &&
               a.Mass == b.Mass &&
               a.Drag == b.Drag &&
               a.AngularDrag == b.AngularDrag &&
               MaterialPointer(a.Material) == MaterialPointer(b.Material) &&
               a.Layer == b.Layer &&
               a.HasRigidbody == b.HasRigidbody &&
               a.UseGravity == b.UseGravity &&
               a.IsKinematic == b.IsKinematic &&
               a.Constraints == b.Constraints &&
               a.CollisionDetection == b.CollisionDetection &&
               a.Interpolation == b.Interpolation &&
               a.MaxAngularVelocity == b.MaxAngularVelocity &&
               a.MaxDepenetrationVelocity == b.MaxDepenetrationVelocity &&
               a.SleepThreshold == b.SleepThreshold &&
               a.CenterOfMass.x == b.CenterOfMass.x && a.CenterOfMass.y == b.CenterOfMass.y && a.CenterOfMass.z == b.CenterOfMass.z &&
               a.InertiaTensor.x == b.InertiaTensor.x && a.InertiaTensor.y == b.InertiaTensor.y && a.InertiaTensor.z == b.InertiaTensor.z &&
               a.InertiaTensorRotation.x == b.InertiaTensorRotation.x && a.InertiaTensorRotation.y == b.InertiaTensorRotation.y &&
               a.InertiaTensorRotation.z == b.InertiaTensorRotation.z && a.InertiaTensorRotation.w == b.InertiaTensorRotation.w &&
               a.DetectCollisions == b.DetectCollisions &&
               a.InitialDrag == b.InitialDrag &&
               a.AngularDragSlow == b.AngularDragSlow &&
               a.SandDrag == b.SandDrag &&
               a.GlueDrag == b.GlueDrag;
    }

    private static IntPtr MaterialPointer(PhysicMaterial material)
    {
        return ReferenceEquals(material, null) ? IntPtr.Zero : material.Pointer;
    }

    private void LearnFromShot(BallState state)
    {
        if (!_awaitingLaunch)
            return;

        if (Time.unscaledTime - _awaitingSince > 0.5f)
        {
            _awaitingLaunch = false;
            return;
        }

        if (state.Speed <= 0.5f)
            return;

        _awaitingLaunch = false;

        if (TrajectoryConfig.Calibrate.Value)
            ShotModel.AddSample(_shotPower, _shotAim, state.Velocity);

        // Diagnostic: the real ball's launch spin and drag values.
        try
        {
            string angVel = "n/a";
            var rb = _ball.m_rigidBody;
            if (!ReferenceEquals(rb, null) && rb.Pointer != IntPtr.Zero)
                angVel = rb.angularVelocity.ToString();

            string spin = "";
            var spinning = _ball.m_ballSpinning;
            if (!ReferenceEquals(spinning, null) && spinning.Pointer != IntPtr.Zero)
                spin = $" haveSpin={spinning.HaveSpin} intensity={spinning.Intensity} charge={spinning.m_spinCharge}";

            string hitInfo = "";
            var user = _ball.Player;
            if (!ReferenceEquals(user, null) && user.Pointer != IntPtr.Zero)
                hitInfo = $" lastHit={user.LastHitForce} spinForce={user.SpinForce}";

            Plugin.Log.LogInfo(
                $"Trajectory: launch real vel={state.Velocity} angVel={angVel} spinHeld={_ball.IsSpinHeld}{spin}{hitInfo}" +
                BallFields(_ball));
        }
        catch (Exception e)
        {
            Plugin.Log.LogInfo($"Trajectory: launch diag error: {e.GetType().Name}");
        }
    }

    private static string BallFields(BallMovement ball)
    {
        try
        {
            return $" init={ball.initialDrag} hit=({ball.dragToHitBall},{ball.angDragToHitBall})" +
                   $" slow=({ball.dragToSlow},{ball.anglularDragToSlow})" +
                   $" angSlowBall={ball.angDragToSlowBall} stopFactor={ball.stoppingDragTimesangDragToSlowBall}" +
                   $" secTillDrag={ball.SecondTillDrag} capVel={ball.capUntilOverVel}" +
                   $" sand={ball.m_sandDrag} env={ball.m_environmentalDragToApply}";
        }
        catch (Exception e)
        {
            return $" fields-error={e.GetType().Name}";
        }
    }

    private void CheckAccuracy(BallState state)
    {
        if (!_shotInFlight)
            return;

        // Diagnostic: the real ball's drag over the shot, every 0.1 s.
        if (Time.unscaledTime >= _nextDragLog)
        {
            _nextDragLog = Time.unscaledTime + 0.1f;
            try
            {
                var rb = _ball.m_rigidBody;
                if (!ReferenceEquals(rb, null) && rb.Pointer != IntPtr.Zero)
                {
                    float t = Time.unscaledTime - _shotStart;
                    string spin = "?";
                    var spinning = _ball.m_ballSpinning;
                    if (!ReferenceEquals(spinning, null) && spinning.Pointer != IntPtr.Zero)
                        spin = spinning.Intensity.ToString("F3");

                    Plugin.Log.LogInfo(
                        $"Trajectory: shot t={t:F2} speed={state.Speed:F2} angVel={rb.angularVelocity.magnitude:F2} pos={state.Position} " +
                        $"drag={rb.drag:F3} angDrag={rb.angularDrag:F3} " +
                        $"secondTillDrag={_ball.SecondTillDrag} running={_ball.SecondTillDragRunning} cap={_ball.capUntilOverVel} " +
                        $"inSand={_ball.m_inSand} env={_ball.m_environmentalDragToApply:F3} angSlowBall={_ball.angDragToSlowBall:F3} " +
                        $"spin={spin}");
                }
            }
            catch
            {
                // Diagnostics must never break the preview.
            }
        }

        if (state.Speed >= 0.05f)
        {
            _restSince = -1f;
            if (Time.unscaledTime - _shotStart > 15f)
            {
                _shotInFlight = false;
                if (_predictedForShot.HasValue)
                {
                    float movingError = Vector3.Distance(_predictedForShot.Value, state.Position);
                    Plugin.Log.LogInfo(
                        $"Trajectory: still moving after 15s, predicted {_predictedForShot.Value}, " +
                        $"actual {state.Position}, error {movingError:F2} m, speed {state.Speed:F2}.");
                }
            }

            return;
        }

        if (_restSince < 0f)
        {
            _restSince = Time.unscaledTime;
            return;
        }

        if (Time.unscaledTime - _restSince < 0.5f)
            return;

        _shotInFlight = false;

        if (!_predictedForShot.HasValue)
            return;

        float error = Vector3.Distance(_predictedForShot.Value, state.Position);

        string angVel = "n/a";
        try
        {
            var rb = _ball.m_rigidBody;
            if (!ReferenceEquals(rb, null) && rb.Pointer != IntPtr.Zero)
                angVel = rb.angularVelocity.ToString();
        }
        catch
        {
            // Keep the placeholder.
        }

        Plugin.Log.LogInfo(
            $"Trajectory: predicted rest {_predictedForShot.Value}, actual {state.Position}, " +
            $"error {error:F2} m, angVel={angVel}. {ShotModel.Describe()}");
    }

    private void ResetShot()
    {
        _awaitingLaunch = false;
        _shotInFlight = false;
        _restSince = -1f;
        _predictedForShot = null;
        _drawnValid = false;
        _simPower = -1f;
        _lastInHoleRisky = false;
        ClearStability();
    }

    private void Hide()
    {
        CancelJob();
        ClearStability();
        _lastInHoleRisky = false;
        _restartsSincePublish = 0;
        _line.Hide();

        // Force the next aim to redraw even if power and direction did not change.
        _simPower = -1f;
    }

    private void LogPreviewTrace()
    {
        if (_drawnTrace != null)
        {
            var line = new System.Text.StringBuilder("Trajectory: preview trace");
            int count = 0;
            for (int i = 0; i < _drawnTrace.Length && _drawnTrace[i].Time <= 3.05f; i++)
            {
                var s = _drawnTrace[i];
                line.Append($" [t={s.Time:F2} p=({s.Position.x:F2},{s.Position.y:F2},{s.Position.z:F2})" +
                            $" v=({s.Velocity.x:F1},{s.Velocity.y:F1},{s.Velocity.z:F1})" +
                            $" w=({s.AngularVelocity.x:F0},{s.AngularVelocity.y:F0},{s.AngularVelocity.z:F0})]");
                if (++count % 5 == 0)
                {
                    Plugin.Log.LogInfo(line.ToString());
                    line = new System.Text.StringBuilder("Trajectory: preview trace");
                }
            }

            if (count % 5 != 0)
                Plugin.Log.LogInfo(line.ToString());
        }

        if (_drawnEvents != null && _drawnEvents.Length > 0)
        {
            var line = new System.Text.StringBuilder("Trajectory: preview impacts");
            int count = 0;
            for (int i = 0; i < _drawnEvents.Length && _drawnEvents[i].Time <= 4.5f && count < 16; i++)
            {
                var e = _drawnEvents[i];
                line.Append($" [t={e.Time:F2} p=({e.Position.x:F2},{e.Position.y:F2},{e.Position.z:F2})" +
                            $" dv=({e.DeltaVelocity.x:F1},{e.DeltaVelocity.y:F1},{e.DeltaVelocity.z:F1})]");
                if (++count % 4 == 0)
                {
                    Plugin.Log.LogInfo(line.ToString());
                    line = new System.Text.StringBuilder("Trajectory: preview impacts");
                }
            }

            if (count % 4 != 0)
                Plugin.Log.LogInfo(line.ToString());
        }
    }

    private static Color ParseColor(string value)
    {
        return ColorUtility.TryParseHtmlString(value, out var color) ? color : Color.green;
    }
}
