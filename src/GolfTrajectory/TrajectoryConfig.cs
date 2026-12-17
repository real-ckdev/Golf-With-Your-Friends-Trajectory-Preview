using System;
using BepInEx.Configuration;
using UnityEngine;

namespace GolfTrajectory;

internal static class TrajectoryConfig
{
    private const string General = "1. General";
    private const string Prediction = "2. Prediction";
    private const string Launch = "3. Launch model";
    private const string Fallback = "4. Ball fallback";
    private const string Visuals = "5. Visuals";

    public static ConfigEntry<bool> Enabled;
    public static ConfigEntry<bool> RequireHold;
    public static ConfigEntry<string> HoldKey;
    public static ConfigEntry<string> ToggleKey;
    public static ConfigEntry<int> RefreshMs;
    public static ConfigEntry<bool> Calibrate;
    public static ConfigEntry<bool> Verbose;
    public static ConfigEntry<bool> Verify;
    public static ConfigEntry<bool> SelfTest;

    public static ConfigEntry<float> MaxSeconds;
    public static ConfigEntry<float> FixedStep;
    public static ConfigEntry<int> TargetFps;
    public static ConfigEntry<float> FrameBudgetMs;
    public static ConfigEntry<float> StationarySpeed;
    public static ConfigEntry<int> MaxSteps;
    public static ConfigEntry<int> MaxPoints;
    public static ConfigEntry<int> MaxColliders;
    public static ConfigEntry<float> ColliderRadius;

    public static ConfigEntry<bool> UseExactLaunch;
    public static ConfigEntry<float> PowerMin;
    public static ConfigEntry<float> PowerMax;
    public static ConfigEntry<float> SpeedAtPowerMin;
    public static ConfigEntry<float> SpeedAtPowerMax;
    public static ConfigEntry<float> LaunchUpPerPower;
    public static ConfigEntry<float> YawOffsetDegrees;

    public static ConfigEntry<float> FallbackRadius;
    public static ConfigEntry<float> FallbackMass;
    public static ConfigEntry<float> FallbackDrag;
    public static ConfigEntry<float> FallbackAngularDrag;
    public static ConfigEntry<float> FallbackBounciness;
    public static ConfigEntry<float> FallbackFriction;

    public static ConfigEntry<string> HoleColor;
    public static ConfigEntry<string> RiskyHoleColor;
    public static ConfigEntry<string> NoHoleColor;
    public static ConfigEntry<float> LineWidth;
    public static ConfigEntry<bool> StabilityCheck;
    public static ConfigEntry<float> StabilityPowerPercent;
    public static ConfigEntry<float> StabilityAimDegrees;

    public static KeyCode ToggleKeyCode = KeyCode.F7;
    public static KeyCode HoldKeyCode = KeyCode.None;

    public static void Init(ConfigFile config)
    {
        Enabled = config.Bind(General, "Enabled", true,
            "Master switch for the trajectory preview.");
        RequireHold = config.Bind(General, "RequireHold", true,
            "Only show the line while the shoot button is held. Mouse 0 and joystick button 0 always count.");
        HoldKey = config.Bind(General, "HoldKey", "None",
            "Extra key that counts as holding the shoot button. Use a UnityEngine.KeyCode name, e.g. Space or LeftAlt.");
        ToggleKey = config.Bind(General, "ToggleKey", "F7",
            "Key that turns the preview on and off at runtime.");
        RefreshMs = config.Bind(General, "RefreshMs", 16,
            "Minimum time in milliseconds between two simulations while you charge power.");
        Calibrate = config.Bind(General, "Calibrate", true,
            "Learn the launch speed from your own shots and save the samples.");
        Verbose = config.Bind(General, "Verbose", false,
            "Log every simulation: duration, points, and speed compared to real time.");
        Verify = config.Bind(General, "Verify", false,
            "Run the old and new simulation on the same input and compare them. Test mode: it blocks frames and doubles prediction time.");
        SelfTest = config.Bind(General, "SelfTest", true,
            "Compare old, fast and sliced predictions once when a level loads. Adds a short pause on level load; turn off after testing.");

        MaxSeconds = config.Bind(Prediction, "MaxSeconds", 8f,
            "Longest ball travel to simulate, in seconds.");
        FixedStep = config.Bind(Prediction, "FixedStep", 0f,
            "Physics step for the preview. 0 uses Time.fixedDeltaTime.");
        TargetFps = config.Bind(Prediction, "TargetFps", 60,
            "Frame rate the preview keeps while a path is computing. Used when FrameBudgetMs is 0.");
        FrameBudgetMs = config.Bind(Prediction, "FrameBudgetMs", 0f,
            "Main-thread time in milliseconds one prediction may use per frame. 0 picks the budget from TargetFps.");
        StationarySpeed = config.Bind(Prediction, "StationarySpeed", 0.3f,
            "Ball speed below which it counts as ready to aim.");
        MaxSteps = config.Bind(Prediction, "MaxSteps", 4000,
            "Hard cap on simulation steps. Protects against a tiny FixedStep.");
        MaxPoints = config.Bind(Prediction, "MaxPoints", 1200,
            "Hard cap on line points.");
        MaxColliders = config.Bind(Prediction, "MaxColliders", 3000,
            "Maximum level colliders copied into the preview scene.");
        ColliderRadius = config.Bind(Prediction, "ColliderRadius", 180f,
            "Only copy level colliders within this many meters of the ball (sorted closest first). 0 disables distance culling.");

        UseExactLaunch = config.Bind(Launch, "UseExactLaunch", true,
            "Compute launch velocity directly from the game's HitForce physics formula (AddForce + m_PowerCurve + mass) instead of the learned ShotModel fit.");
        PowerMin = config.Bind(Launch, "PowerMin", 0f,
            "HitForce value at minimum power. This game reports 0 to about 10000.");
        PowerMax = config.Bind(Launch, "PowerMax", 10000f,
            "HitForce value at maximum power.");
        SpeedAtPowerMin = config.Bind(Launch, "SpeedAtPowerMin", 0f,
            "Horizontal launch speed in m/s at PowerMin, before calibration.");
        SpeedAtPowerMax = config.Bind(Launch, "SpeedAtPowerMax", 50f,
            "Horizontal launch speed in m/s at PowerMax, before calibration.");
        LaunchUpPerPower = config.Bind(Launch, "LaunchUpPerPower", 0f,
            "Upward launch speed in m/s per HitForce unit, before calibration.");
        YawOffsetDegrees = config.Bind(Launch, "YawOffsetDegrees", 0f,
            "Direction offset in degrees, before calibration. Positive turns the shot clockwise.");

        FallbackRadius = config.Bind(Fallback, "Radius", 0.15f,
            "Ball radius used when the game ball has no readable collider.");
        FallbackMass = config.Bind(Fallback, "Mass", 1f,
            "Rigidbody mass used when the game ball has no readable rigidbody.");
        FallbackDrag = config.Bind(Fallback, "Drag", 0.05f,
            "Rigidbody drag used when the game ball has no readable rigidbody.");
        FallbackAngularDrag = config.Bind(Fallback, "AngularDrag", 0.05f,
            "Rigidbody angular drag used when the game ball has no readable rigidbody.");
        FallbackBounciness = config.Bind(Fallback, "Bounciness", 0.35f,
            "Bounce used when the game ball collider has no physics material.");
        FallbackFriction = config.Bind(Fallback, "Friction", 0.6f,
            "Friction used when the game ball collider has no physics material.");

        HoleColor = config.Bind(Visuals, "HoleColor", "#33FF77",
            "Line color in HTML hex when the predicted path goes into the hole.");
        RiskyHoleColor = config.Bind(Visuals, "RiskyHoleColor", "#FFCC33",
            "Line color in HTML hex when the predicted path goes into the hole, but a tiny power or aim wiggle misses (knife-edge shot).");
        NoHoleColor = config.Bind(Visuals, "NoHoleColor", "#3399FF",
            "Line color in HTML hex when the predicted path misses the hole.");
        LineWidth = config.Bind(Visuals, "Width", 0.12f,
            "Line width in meters.");
        StabilityCheck = config.Bind(Visuals, "StabilityCheck", true,
            "When a shot predicts In Hole, run small background power/aim perturbation checks to warn on knife-edge rim shots.");
        StabilityPowerPercent = config.Bind(Visuals, "StabilityPowerPercent", 0.5f,
            "Power perturbation percentage (+/-%) used for the knife-edge stability check.");
        StabilityAimDegrees = config.Bind(Visuals, "StabilityAimDegrees", 0.15f,
            "Aim yaw perturbation in degrees (+/-deg) used for the knife-edge stability check.");

        HoldKey.SettingChanged += (_, __) => ParseKeys();
        ToggleKey.SettingChanged += (_, __) => ParseKeys();
        ParseKeys();
    }

    private static void ParseKeys()
    {
        ToggleKeyCode = ParseKey(ToggleKey.Value, KeyCode.F7);
        HoldKeyCode = ParseKey(HoldKey.Value, KeyCode.None);
    }

    private static KeyCode ParseKey(string value, KeyCode fallback)
    {
        return Enum.TryParse(value, true, out KeyCode key) && key != KeyCode.None
            ? key
            : fallback;
    }
}
