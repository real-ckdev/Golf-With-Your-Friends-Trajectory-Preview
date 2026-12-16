# AGENTS.md

Guidance for coding agents working in this repository.

## Project Overview

**Golf Trajectory Preview** is a client-side BepInEx 6 (IL2CPP) plugin for *Golf With Your Friends* that simulates ball trajectories in an isolated Unity `LocalPhysicsMode.Physics3D` scene and renders the predicted path with a `LineRenderer`.

## Repository Layout

- `src/GolfTrajectory/` — Main plugin (`net6.0`, IL2CPP interop).
  - `Plugin.cs` — BepInEx entry point.
  - `TrajectoryConfig.cs` — Config bindings (`com.golf.trajectorypreview.cfg`).
  - `TrajectoryController.cs` — Frame-sliced scheduler, VSync-safe adaptive budget, world re-anchoring, calibration & accuracy logging.
  - `Game/` — Ball discovery (`BallAccess`), state/profile readers (`BallState`, `BallProfileReader`), camera/shoot input (`AimInput`).
  - `Simulation/PhysicsSceneSimulator.cs` — Local physics scene setup, AABB distance culling & closest-first collider copying, movers, effect/hole zones, `SimMath`, and `SimulateLegacy` reference path.
  - `Simulation/PhysicsSceneSimulator.Fast.cs` — Hot loop (`AdvanceFastSimulation`), resumable frame-slicing, `ResultsMatch` verification, and `RunPhysicsBenchmark`.
  - `Simulation/ShotModel.cs` — Power-to-velocity calibration model.
  - `Simulation/SimClock.cs` — Stopwatch timing helpers.
  - `Rendering/TrajectoryLine.cs` — `LineRenderer` wrapper.
- `tools/CompileCheck/` — Compiles `src/GolfTrajectory/**/*.cs` against `Stubs.cs` so syntax/type checks work without game assemblies.

## Build & Verification Commands

```bash
# Release plugin build (requires BepInEx core + interop assemblies)
dotnet build src/GolfTrajectory/GolfTrajectory.csproj -c Release

# Stub compile check (works without game files)
dotnet build tools/CompileCheck/CompileCheck.csproj
```

Always run both builds after edits and keep both at 0 warnings / 0 errors. If a change uses a new Unity/BepInEx member, update `tools/CompileCheck/Stubs.cs` to match.

## Engineering Rules

- **Preserve simulation accuracy:** `AdvanceFastSimulation` must match `SimulateLegacy` within `ResultsMatch` (`0.000mm` diff in `SelfTest` / `Verify`). Do not alter `Time.fixedDeltaTime`, PhysX solver settings, or collision modes by default.
- **Avoid IL2CPP overhead in the hot loop:** Use plain-float math (`SimMath`) instead of `UnityEngine.Vector3` / `Quaternion` / `Mathf` operators inside per-step simulation loops, and keep `Physics.autoSyncTransforms = false` / `JobsUtility.JobWorkerCount = 0` guarded in `try/finally`.
- **Main-thread Unity APIs:** All `PhysicsScene.Simulate` and UnityEngine calls must stay on Unity's main thread.
- **IL2CPP null/cast safety:** Always guard native object pointers (`!ReferenceEquals(x, null) && x.Pointer != IntPtr.Zero`) and use `.TryCast<T>()` for `Collider` subtypes.
- **No secrets or game dumps:** Never commit game assemblies, `Il2CppDumper` outputs, or local user paths.
