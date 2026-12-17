# Golf Trajectory Preview

A BepInEx 6 mod for **Golf With Your Friends**. While you hold the shoot button and
charge power, it draws the whole path the ball will take, from the ball to where it
stops.

It does not replay an old shot. It simulates the shot forward in a private physics
scene, using the real level colliders and the real ball setup.

## Install (Players)

No .NET installation is required—BepInEx 6 bundles its own runtime.

1. Download the latest **BepInEx 6 `Unity.IL2CPP-win-x64`** build from [builds.bepinex.dev](https://builds.bepinex.dev/projects/bepinex_be) *(choose **IL2CPP** + **win-x64**, not Mono or BepInEx 5)*.
2. Extract it into your **Golf With Your Friends** folder (Steam → right-click game → **Manage** → **Browse local files**) so `winhttp.dll` and the `BepInEx` folder sit next to `Golf With Your Friends.exe`.
3. Launch the game once to the main menu, then close it so BepInEx creates `BepInEx/plugins/`.
4. Download **`GolfTrajectory.dll`** from the [Releases](../../releases) page and place it in:
   `Golf With Your Friends/BepInEx/plugins/GolfTrajectory.dll`
5. Launch the game and hold left-click to aim. Press **`F7`** to toggle the preview on or off.

## How it works

1. **Input.** While the ball is still and `HitForce` is above zero, the mod reads the
   camera's flat forward as the aim and `HitForce` as the power. The line is hidden the
   moment the ball moves.
2. **Launch model.** The game does not expose its shot impulse. The mod learns it:
   after every real shot it pairs the power you had with the velocity the game gave
   the ball, and fits speed and upward launch against power. Samples are saved, so the
   fit survives a restart.
3. **Simulation.** At load it copies the level's colliders into a local physics scene
   (`LocalPhysicsMode.Physics3D`) and steps that scene with `PhysicsScene.Simulate` at
   `Time.fixedDeltaTime`. This is Unity's documented way to predict a trajectory. The
   game's own physics keeps running untouched. Level triggers and special zones are
   copied too: `Booster`, `InstantBooster`, `ConveyorBelt`, `ConveyorBelt_LevelEditor`,
   `GravityChangeZone` (zero-G, low/high-G, sideways and custom gravity with seam
   blending), `TargetVelocityVolume`, `GravityWell` (black hole outer gravitational
   pull and core capture stop), and `Teleporter` / `TeleporterExit` / `TeleportPlayer`
   portals (with exit velocity rotation or reset). Moving and rotating solid objects
   are copied under kinematic preview roots and follow the game's motion:
   `StaticRotator` (transform and Rigidbody modes), `PingPongMotion`,
   `VariableSpeedRotation`, `BasicRotate`, `ObjectRotation`, and active `Animator` /
   legacy `Animation` clips (pre-sampled into pose tables). Each simulation starts from
   the object's live pose and phase, then predicts its motion forward.
4. **Render.** One `LineRenderer` draws the accepted points. The line is green when the predicted path enters a hole detector trigger, and blue when it does not.

The simulation stops when the ball rests, falls 80 m below the start, or hits the
time or point limit. Each prediction is logged against the real resting position, so
you can see the error in metres.

### Fast path and verification

The hot loop does its vector, quaternion and overlap math in plain floats to avoid
IL2CPP overhead, temporarily disables `Physics.autoSyncTransforms` and PhysX worker
wakeups during the single-ball simulation (`~0.028–0.045 ms/step`), and only writes
rotating mover bodies while the ball is within their reach. On level/hole load,
colliders are sorted closest-first by world-space AABB distance and culled beyond
`ColliderRadius` (automatically re-centering if the ball travels far on the same hole).

Predictions are sliced across frames using a VSync-safe adaptive budget around
`TargetFps` (starting immediately on the first frame, and cancelling stale in-flight
jobs if aim or power jumps significantly). Short shots complete in a single frame
(60 Hz); longer 8-second shots span 2–4 frames.

With `Verify = true` (test mode), every prediction blocks and runs the original
simulation, the fast one, and the fast one in slices, all from the same snapshotted
mover pose. Results are compared by point count, flags, duration and position error,
and one `Trajectory: verify OK/DIFF slice=OK/DIFF` line is logged. On a mismatch the
preview uses the original result. One extra `self-test` prediction (which also checks
that two reference runs agree) and a physics-step benchmark run once on each level load
when `SelfTest` is on.

## Build

Needs the .NET 6 SDK and BepInEx 6 IL2CPP x64, build **be.792 or newer**. The older
pre.2 build (be.697) crashes this game as soon as a plugin injects a component; be.792
was tested. BepInEx generates the interop assemblies on the first run.

```bash
dotnet build src/GolfTrajectory/GolfTrajectory.csproj -c Release
```

The project reads `CoreDir` and `InteropDir` from the Steam install by default. If your
game is elsewhere:

```bash
dotnet build src/GolfTrajectory/GolfTrajectory.csproj -c Release \
  -p:CoreDir="D:/Games/Golf With Your Friends/BepInEx/core" \
  -p:InteropDir="D:/Games/Golf With Your Friends/BepInEx/interop"
```

Copy `bin/Release/net6.0/GolfTrajectory.dll` to
`Golf With Your Friends/BepInEx/plugins/`.

## Config

`BepInEx/config/com.golf.trajectorypreview.cfg` is created on first launch.

| Setting | Default | What it does |
| --- | --- | --- |
| `Enabled` | `true` | Master switch. |
| `RequireHold` | `true` | Show only while the shoot button is held. |
| `HoldKey` | `None` | Extra hold key, e.g. `Space`. Mouse 0 and joystick button 0 always count. |
| `ToggleKey` | `F7` | Turn the preview on and off in game. |
| `RefreshMs` | `16` | Minimum gap in milliseconds between simulations. Lower feels smoother, costs more CPU. |
| `MaxSeconds` | `8` | Longest travel to simulate. |
| `FixedStep` | `0` | `0` uses `Time.fixedDeltaTime`. |
| `TargetFps` | `60` | Frame rate the preview keeps while a path is computing. Used when `FrameBudgetMs` is 0. |
| `FrameBudgetMs` | `0` | Main-thread time in milliseconds one prediction may use per frame. `0` picks the budget from `TargetFps`. |
| `MaxColliders` | `3000` | Cap when copying level geometry (sorted closest to the ball first). |
| `ColliderRadius` | `180` | Only copy level colliders within this many meters of the ball. `0` disables culling. |
| `PowerMin` / `PowerMax` | `0` / `10000` | `HitForce` range, used only before the first sample. |
| `SpeedAtPowerMin` / `SpeedAtPowerMax` | `0` / `50` | Placeholder launch speeds in m/s before calibration. |
| `LaunchUpPerPower` | `0` | Placeholder upward speed per power unit. |
| `YawOffsetDegrees` | `0` | Placeholder aim offset. |
| `HoleColor` / `NoHoleColor` | `#33FF77` / `#3399FF` | Line color when the path goes in the hole / misses. |
| `Width` | `0.12` | Line width in meters. |
| `Verbose` | `false` | Log each simulation: time, points, speed vs real time, and `HitForce`. |
| `Verify` | `false` | Test mode: run the old and new simulation on the same input, compare them, and block frames. |
| `SelfTest` | `true` | Compare old, fast and sliced predictions once when a level loads, plus the physics benchmark. Adds a short pause on level load; turn off after testing. |

The fitted values are written to `BepInEx/config/gwyf_trajectory_samples.txt`. Delete
that file to start calibration over.

## Calibration and accuracy

Set `Verbose = true` on the first runs. You will see:

```
Trajectory: learned shot 3, power=2.40, speed=17.31 m/s. fit: speed=6.85*power+1.02, ...
Trajectory: predicted rest (12.4, 0.2, 44.1), actual (12.1, 0.2, 43.6), error 0.55 m.
```

A large, consistent error means the game damps the ball in a way the preview does not.
Lower `SpeedAtPowerMin`/`SpeedAtPowerMax`, or tune `Drag`/`AngularDrag` in section 4,
until the error drops. Calibration removes the launch error, not a drag mismatch.

## Known limits

- **Other triggers are not copied.** Water, teleporters, out-of-bounds zones, gravity
  change zones and target-velocity volumes do not affect the line. Boosters and
  conveyors are handled; the ball can still be shown rolling through water.
- **Animator state transitions mid-shot are not predicted.** Active `Animator` and
  legacy `Animation` clips (lifts, gates, presses, hammers) are pre-sampled into pose
  tables and stepped forward from their live phase, but an Animator that switches to a
  different clip mid-shot keeps following the clip active when aiming started.
- **Motion starts from the game's current pose.** A prediction is a snapshot from the
  moment it was simulated; a fast mover can advance during the refresh delay before
  the shot starts.
- **Ball physics is PhysX.** If the game drives the ball with custom code instead of a
  `Rigidbody`, the preview ball will not match exactly. The mod copies the real
  `Rigidbody` and `PhysicMaterial` when it finds them, which covers the normal case.
- **Custom ball shapes** are previewed as spheres.
- **Online play.** The mod is client-side and sends nothing. Do not use it to spoil
  other players' games.

## Code layout

```
src/GolfTrajectory/
  Plugin.cs                       BepInEx entry point
  TrajectoryConfig.cs             every setting
  TrajectoryController.cs         per-frame state machine
  Game/BallAccess.cs              find the local BallMovement
  Game/BallState.cs               guarded state read + snapshot
  Game/AimInput.cs                shoot hold, camera aim
  Game/BallProfileReader.cs       copy radius, mass, drag, material
  Simulation/ShotModel.cs         power -> velocity, learned from shots
  Simulation/SimClock.cs          high-resolution stopwatch helpers
  Simulation/PhysicsSceneSimulator.cs       local physics scene, collider copy & reference path
  Simulation/PhysicsSceneSimulator.Fast.cs  fast hot loop, frame slicing, verification & benchmark
  Rendering/TrajectoryLine.cs     LineRenderer wrapper
```

To change the physics, implement a new simulator with the same two methods
(`Rebuild`, `Simulate`) and swap it in `TrajectoryController`. To change the launch
model, replace `ShotModel.PredictVelocity`. To add trigger handling, listen for
`OnTriggerEnter` on the preview ball inside `PhysicsSceneSimulator` and cut the path
there.
