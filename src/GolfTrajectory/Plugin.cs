using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using GolfTrajectory.Simulation;

namespace GolfTrajectory;

[BepInPlugin(Guid, "Golf Trajectory Preview", "0.1.0")]
public class Plugin : BasePlugin
{
    public const string Guid = "com.golf.trajectorypreview";

    internal static new ManualLogSource Log;

    public override void Load()
    {
        Log = base.Log;
        TrajectoryConfig.Init(Config);
        ShotModel.Load();
        AddComponent<TrajectoryController>();
        Log.LogInfo("Golf Trajectory Preview loaded. Hold the shoot button to see the predicted path.");
    }
}
