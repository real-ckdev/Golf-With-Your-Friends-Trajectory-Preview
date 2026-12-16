# Contributing to Golf Trajectory Preview

Contributions, bug reports, and pull requests are welcome.

## Prerequisites

- [.NET 6 SDK](https://dotnet.microsoft.com/download/dotnet/6.0) (to build `GolfTrajectory.dll`)
- Golf With Your Friends with **BepInEx 6 IL2CPP win-x64** (`be.792+`) launched at least once so `BepInEx/core` and `BepInEx/interop` exist
- Optional: .NET SDK for `tools/CompileCheck` (compiles the mod sources against stubs without requiring a local game install)

## Building

```bash
dotnet build src/GolfTrajectory/GolfTrajectory.csproj -c Release
```

If Steam is installed in a custom location, pass `CoreDir` and `InteropDir`:

```bash
dotnet build src/GolfTrajectory/GolfTrajectory.csproj -c Release \
  -p:CoreDir="D:/Games/Golf With Your Friends/BepInEx/core" \
  -p:InteropDir="D:/Games/Golf With Your Friends/BepInEx/interop"
```

To run the standalone stub compile check (no game install needed):

```bash
dotnet build tools/CompileCheck/CompileCheck.csproj
```

Copy `src/GolfTrajectory/bin/Release/net6.0/GolfTrajectory.dll` into `<GameDir>/BepInEx/plugins/` to test in-game.

## Testing & Accuracy

Accuracy against Unity's PhysX simulation is the top priority—avoid changes that alter physics behavior (such as changing solver iterations or step size) unless opt-in via config.

When changing simulation code:

1. Set `SelfTest = true` (or `Verify = true` for every shot) in `BepInEx/config/com.golf.trajectorypreview.cfg`.
2. Load a level in-game and check `BepInEx/LogOutput.log` for:
   ```
   Trajectory: verify OK slice=OK ... maxDiff=0.000mm endDiff=0.000mm
   ```
3. If you add new Unity/BepInEx API calls, also add matching minimal stubs to `tools/CompileCheck/Stubs.cs` so `CompileCheck` stays green.

## Pull Requests

- Keep changes focused and small; avoid committing build artifacts or local dumps.
- Describe what changed, why, and how you tested it (including `verify` / `maxDiff` output for simulation changes).
- Update `README.md` if you add or change config options.
