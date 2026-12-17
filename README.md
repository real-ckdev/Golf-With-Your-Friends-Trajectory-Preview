# Golf Trajectory Preview

A client-side BepInEx 6 (IL2CPP) mod for **Golf With Your Friends**. While you hold the
shoot button and charge power, it simulates your shot in an isolated Unity physics scene
using the real level geometry and draws the predicted path in real time.

- **Green** — predicted path enters the hole.
- **Yellow** — predicted path enters the hole, but is sensitive to small aim or power
  changes.
- **Blue** — predicted path misses the hole.

Press **`F7`** in-game to toggle the preview on or off. Settings can be customized in
`BepInEx/config/com.golf.trajectorypreview.cfg` (created on first launch).

## Install

No .NET installation is required—BepInEx 6 bundles its own runtime.

1. Download the latest **BepInEx 6 `Unity.IL2CPP-win-x64`** build (`be.792` or newer)
   from [builds.bepinex.dev](https://builds.bepinex.dev/projects/bepinex_be) *(choose
   **IL2CPP** + **win-x64**, not Mono or BepInEx 5)*.
2. Extract it into your **Golf With Your Friends** folder (Steam → right-click game →
   **Manage** → **Browse local files**) so `winhttp.dll` and the `BepInEx` folder sit
   next to `Golf With Your Friends.exe`.
3. Launch the game once to the main menu, then close it so BepInEx creates
   `BepInEx/plugins/`.
4. Download **`GolfTrajectory.dll`** from the [Releases](../../releases) page and place
   it in:
   `Golf With Your Friends/BepInEx/plugins/GolfTrajectory.dll`
5. Launch the game and hold left-click to aim.

## Update

1. Close **Golf With Your Friends**.
2. Download the latest **`GolfTrajectory.dll`** from the [Releases](../../releases) page.
3. Replace the existing `GolfTrajectory.dll` in `Golf With Your Friends/BepInEx/plugins/`.
4. Launch the game.
