# Golf Trajectory Preview

A client-side BepInEx 6 (IL2CPP) mod for **Golf With Your Friends**. While you hold the
shoot button and charge power, it simulates your shot forward in an isolated Unity
`LocalPhysicsMode.Physics3D` scene using the real level geometry and draws the predicted
trajectory with a `LineRenderer`.

- **Green line** — predicted path enters a hole detector trigger.
- **Blue line** — predicted path misses the hole.

## Supported Level Mechanics

- **Real level geometry & ball physics:** copies active Box, Sphere, Capsule, Mesh,
  Convex Mesh, and Terrain colliders along with the live ball's `Rigidbody` profile,
  `PhysicMaterial`, and speed-dependent angular drag curve.
- **Boosters & conveyors:** `Booster`, `InstantBooster`, `ConveyorBelt`, and
  `ConveyorBelt_LevelEditor` (including gradient conveyors, local/global directions, and
  object rotation).
- **Portals & teleporters:** `Teleporter`, `TeleporterExit`, and `TeleportPlayer`
  (linked by `portalID` or direct destination, with velocity reset or exit orientation
  rotation and two-way loop protection).
- **Gravity change zones:** `GravityChangeZone` (zero-G, low/high-G, sideways, and
  custom gravity volumes, with seam blending across overlapping zones).
- **Target velocity volumes:** `TargetVelocityVolume` (wind tunnels and speed volumes).
- **Black holes:** `GravityWell` (pre-sampled `AnimationCurve` gravitational pull across
  the outer radius, stopping cleanly on inner core capture).
- **Moving & animated obstacles:** `StaticRotator` (transform & Rigidbody modes),
  `PingPongMotion`, `VariableSpeedRotation`, `BasicRotate`, `ObjectRotation`, and active
  `Animator` / legacy `Animation` clips (gates, lifts, presses, hammers, etc.,
  pre-sampled into pose tables and synced to live phase).

## Install (Players)

No .NET installation is required—BepInEx 6 bundles its own runtime.

1. Download the latest **BepInEx 6 `Unity.IL2CPP-win-x64`** build from
   [builds.bepinex.dev](https://builds.bepinex.dev/projects/bepinex_be) *(choose
   **IL2CPP** + **win-x64**, not Mono or BepInEx 5)*.
2. Extract it into your **Golf With Your Friends** folder (Steam → right-click game →
   **Manage** → **Browse local files**) so `winhttp.dll` and the `BepInEx` folder sit
   next to `Golf With Your Friends.exe`.
3. Launch the game once to the main menu, then close it so BepInEx creates
   `BepInEx/plugins/`.
4. Download **`GolfTrajectory.dll`** from the [Releases](../../releases) page and place
   it in:
   `Golf With Your Friends/BepInEx/plugins/GolfTrajectory.dll`
5. Launch the game and hold left-click to aim. Press **`F7`** to toggle the preview on
   or off.

## How It Works

1. **Input.** While the ball is still and `HitForce` is above zero, the mod reads the
   camera's flat forward as the aim direction and `HitForce` as the power. The line
   hides the moment the ball moves.
2. **Launch calibration.** After each real shot, the mod pairs the `HitForce` you
   charged with the actual launch velocity the game applied, fitting speed and upward
   launch against power. Samples are saved to
   `BepInEx/config/gwyf_trajectory_samples.txt` so calibration persists across restarts.
3. **Isolated physics simulation.** On hole load, active colliders within
   `ColliderRadius` are sorted closest-first and copied into a private
   `LocalPhysicsMode.Physics3D` scene, stepped at `Time.fixedDeltaTime` without mutating
   the live game scene. If the ball moves far on the same hole, the preview world
   automatically re-centers around the ball.
4. **Fast frame-sliced execution.** The hot loop runs plain-float math (`SimMath`),
   temporarily disables `Physics.autoSyncTransforms` and PhysX worker wakeups during
   each single-ball slice (`~0.028–0.045 ms/step`), skips kinematic body writes for
   movers outside the ball's reach, and slices long shots across frames using a
   VSync-safe adaptive budget around `TargetFps` (cancelling stale in-flight jobs if aim
   or power jumps).
5. **Verification (`Verify` / `SelfTest`).** When enabled, the mod runs the reference
   path (`SimulateLegacy`), the fast path, and the frame-sliced fast path on the same
   snapshot and verifies `0.000mm` agreement.

## Build (Developers)

Requires the **.NET 6 SDK** and **BepInEx 6 IL2CPP x64 (`be.792` or newer)** (older
`be.697` builds crash this game on component injection). Launch the game once with
BepInEx installed so it generates `BepInEx/interop/`.

```bash
# Build Release plugin (reads CoreDir and InteropDir from Steam by default)
dotnet build src/GolfTrajectory/GolfTrajectory.csproj -c Release

# Or specify a custom game path:
dotnet build src/GolfTrajectory/GolfTrajectory.csproj -c Release \
  -p:CoreDir="D:/Games/Golf With Your Friends/BepInEx/core" \
  -p:InteropDir="D:/Games/Golf With Your Friends/BepInEx/interop"

# Stub compile check (works without game assemblies)
dotnet build tools/CompileCheck/CompileCheck.csproj
```

Copy `src/GolfTrajectory/bin/Release/net6.0/GolfTrajectory.dll` to
`Golf With Your Friends/BepInEx/plugins/`.

## Configuration

`BepInEx/config/com.golf.trajectorypreview.cfg` is created on first launch.

| Setting | Default | What it does |
| --- | --- | --- |
| `Enabled` | `true` | Master switch. |
| `RequireHold` | `true` | Show only while the shoot button is held. |
| `HoldKey` | `None` | Extra hold key, e.g. `Space`. Mouse 0 and joystick button 0 always count. |
| `ToggleKey` | `F7` | Turn the preview on and off in-game. |
| `RefreshMs` | `16` | Minimum gap in milliseconds between simulations. |
| `MaxSeconds` | `8` | Longest travel duration to simulate (raise to `12` for very long Space Station shots). |
| `FixedStep` | `0` | `0` uses `Time.fixedDeltaTime`. |
| `TargetFps` | `60` | Frame rate target while a path is computing (used when `FrameBudgetMs` is `0`). |
| `FrameBudgetMs` | `0` | Main-thread time in ms one prediction may use per frame (`0` picks automatically from `TargetFps`). |
| `MaxColliders` | `3000` | Cap when copying level geometry (sorted closest to the ball first). |
| `ColliderRadius` | `180` | Only copy level colliders within this many meters of the ball (`0` disables culling). |
| `PowerMin` / `PowerMax` | `0` / `10000` | `HitForce` range used only before the first real shot sample. |
| `SpeedAtPowerMin` / `SpeedAtPowerMax` | `0` / `50` | Placeholder launch speeds (m/s) before calibration. |
| `LaunchUpPerPower` | `0` | Placeholder upward speed per power unit. |
| `YawOffsetDegrees` | `0` | Placeholder aim offset. |
| `HoleColor` / `NoHoleColor` | `#33FF77` / `#3399FF` | Line color when the path enters the hole / misses. |
| `Width` | `0.12` | Line width in meters. |
| `Verbose` | `false` | Log per-prediction timing, path diagnostics, and `HitForce`. |
| `Verify` | `false` | Test mode: compare reference and fast paths on every prediction (blocks frames). |
| `SelfTest` | `true` | Run one parity check + physics benchmark on level load. Turn off after testing. |

Delete `BepInEx/config/gwyf_trajectory_samples.txt` to reset launch calibration.

## Known Limits

- **Water and out-of-bounds triggers are not cut off:** the ball can be shown rolling
  through water or OOB triggers rather than resetting.
- **Black hole exit launch is not predicted:** the outer gravitational pull curves the
  trajectory accurately and stops cleanly if the ball is captured by the inner core.
- **Mid-shot Animator state transitions:** active `Animator` and legacy `Animation`
  clips are pre-sampled and stepped from their live phase, but an Animator that switches
  to a different clip mid-shot continues following the clip active when aiming started.
- **Snapshot timing:** moving obstacles advance from their live pose when each slice
  starts; fast movers can shift slightly during the brief delay before you release the
  shot.
- **Custom ball shapes** are simulated as spheres.
- **Online play:** the mod is strictly client-side and sends nothing. Please respect
  other players.

## Code Layout

```text
src/GolfTrajectory/
  Plugin.cs                                     BepInEx entry point
  TrajectoryConfig.cs                           Config bindings
  TrajectoryController.cs                       Frame-sliced scheduler, re-anchoring & calibration
  Game/
    BallAccess.cs                               Local BallMovement discovery
    BallState.cs                                Guarded live ball state reader
    AimInput.cs                                 Shoot hold & camera aim
    BallProfileReader.cs                        Ball radius, mass, drag & PhysicMaterial reader
  Simulation/
    ShotModel.cs                                Power -> velocity calibration model
    SimClock.cs                                 Stopwatch timing helpers
    PhysicsSceneSimulator.cs                    Local physics scene, collider copy, scripted movers & reference path
    PhysicsSceneSimulator.Fast.cs               Fast hot loop, frame slicing, verification & benchmark
    PhysicsSceneSimulator.Animation.cs          Animator & legacy Animation pose-table baking
    PhysicsSceneSimulator.Portals.cs            Teleporter, TeleporterExit & TeleportPlayer zones
    PhysicsSceneSimulator.Zones.cs              GravityChangeZone, TargetVelocityVolume & GravityWell
  Rendering/
    TrajectoryLine.cs                           LineRenderer wrapper
tools/CompileCheck/
  CompileCheck.csproj                           Standalone type/syntax check against Stubs.cs
  Stubs.cs                                      Unity/BepInEx/game stubs
```
