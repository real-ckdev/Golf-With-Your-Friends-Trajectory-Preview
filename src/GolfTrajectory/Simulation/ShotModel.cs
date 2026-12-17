using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BepInEx;
using UnityEngine;

namespace GolfTrajectory.Simulation;

internal readonly struct ShotSample
{
    public readonly float Power;
    public readonly Vector3 Aim;
    public readonly Vector3 Velocity;

    public ShotSample(float power, Vector3 aim, Vector3 velocity)
    {
        Power = power;
        Aim = aim;
        Velocity = velocity;
    }
}

/// <summary>
/// Turns a power value into a launch velocity. The curve is learned from real shots:
/// every shot pairs the observed HitForce with the ball velocity the game produced.
/// </summary>
internal static class ShotModel
{
    private const int MaxSamples = 200;
    private static readonly List<ShotSample> Samples = new();

    private static float _speedSlope;
    private static float _speedIntercept;
    private static float _upPerPower;
    private static float _yawOffset;

    public static int SampleCount => Samples.Count;

    private static string FilePath => Path.Combine(Paths.ConfigPath, "gwyf_trajectory_samples.txt");

    public static void Load()
    {
        Refit();

        try
        {
            if (!File.Exists(FilePath))
                return;

            foreach (string line in File.ReadAllLines(FilePath))
            {
                if (line.Length == 0 || line[0] == '#')
                    continue;

                string[] parts = line.Split('|');
                if (parts.Length != 7)
                    continue;

                if (!TryFloat(parts[0], out float power) ||
                    !TryFloat(parts[1], out float ax) ||
                    !TryFloat(parts[2], out float ay) ||
                    !TryFloat(parts[3], out float az) ||
                    !TryFloat(parts[4], out float vx) ||
                    !TryFloat(parts[5], out float vy) ||
                    !TryFloat(parts[6], out float vz))
                    continue;

                Samples.Add(new ShotSample(power, new Vector3(ax, ay, az), new Vector3(vx, vy, vz)));
            }

            if (Samples.Count > 0)
                Plugin.Log.LogInfo($"Trajectory: loaded {Samples.Count} launch samples. {Describe()}");
        }
        catch (Exception e)
        {
            Plugin.Log.LogWarning($"Trajectory: sample load failed: {e.Message}");
        }

        Refit();
    }

    public static void AddSample(float power, Vector3 aim, Vector3 velocity)
    {
        aim.y = 0f;

        if (power <= 0.01f || aim.sqrMagnitude < 0.25f || velocity.magnitude < 0.5f)
            return;

        // A frame hitch at launch can make the first velocity read late: the ball
        // has already slid and slowed down. Skip samples that strongly disagree
        // with the learned curve instead of poisoning the fit.
        float flatSpeed = Mathf.Sqrt(velocity.x * velocity.x + velocity.z * velocity.z);
        float predicted = _speedSlope * power + _speedIntercept;
        if (Samples.Count >= 8 && predicted > 1f &&
            Mathf.Abs(flatSpeed - predicted) > Mathf.Max(0.08f * predicted, 1f))
        {
            Plugin.Log.LogInfo(
                $"Trajectory: sample skipped (late read or power mismatch): power={power:F2}, " +
                $"speed={flatSpeed:F2} m/s, expected {predicted:F2} m/s.");
            return;
        }

        Samples.Add(new ShotSample(power, aim.normalized, velocity));
        if (Samples.Count > MaxSamples)
            Samples.RemoveAt(0);

        Refit();
        Save();

        Plugin.Log.LogInfo($"Trajectory: learned shot {Samples.Count}, power={power:F2}, speed={velocity.magnitude:F2} m/s. {Describe()}");
    }

    public static Vector3 PredictVelocity(float power, Vector3 flatAim)
    {
        float horizontal = Mathf.Clamp(_speedSlope * power + _speedIntercept, 0f, 120f);
        float upward = Mathf.Clamp(_upPerPower * power, -5f, 40f);
        Vector3 direction = Quaternion.Euler(0f, _yawOffset, 0f) * flatAim;

        return direction * horizontal + Vector3.up * upward;
    }

    /// <summary>
    /// Computes the exact launch velocity produced by BallMovement.CheckForBallHit:
    /// AddForce(dir * (HitForce * m_PowerCurve.Evaluate(t) + 1f), ForceMode.Force)
    /// integrates as dv = force * Time.fixedDeltaTime / mass on the first PhysX step.
    /// </summary>
    public static Vector3 PredictExactVelocity(BallMovement ball, in BallProfile profile, float power, Vector3 flatAim)
    {
        if (!TrajectoryConfig.UseExactLaunch.Value || ReferenceEquals(ball, null) || ball.Pointer == IntPtr.Zero)
            return PredictVelocity(power, flatAim);

        try
        {
            float force = power;
            var curve = ball.m_PowerCurve;
            if (!ReferenceEquals(curve, null) && curve.Pointer != IntPtr.Zero)
            {
                var minData = ball.minForce;
                var maxData = ball.m_maxForce;
                float minF = !ReferenceEquals(minData, null) && minData.Pointer != IntPtr.Zero ? minData.Value : 0f;
                float maxF = !ReferenceEquals(maxData, null) && maxData.Pointer != IntPtr.Zero ? maxData.Value : 10500f;
                float span = maxF - minF;
                if (span > 0.0001f)
                    force *= curve.Evaluate((power - minF) / span);
            }

            force += 1f;

            float dt = Time.fixedDeltaTime > 0.0001f ? Time.fixedDeltaTime : 0.005f;
            float mass = profile.Mass > 0.0001f ? profile.Mass : 1f;
            float speed = Mathf.Clamp(force * dt / mass, 0f, 120f);

            flatAim.y = 0f;
            Vector3 direction = flatAim.sqrMagnitude > 0.0001f ? flatAim.normalized : Vector3.forward;
            return direction * speed;
        }
        catch
        {
            return PredictVelocity(power, flatAim);
        }
    }

    public static string Describe()
    {
        return string.Format(
            CultureInfo.InvariantCulture,
            "fit: speed={0:F5}*power+{1:F3}, up={2:F5}*power, yaw={3:F1}deg",
            _speedSlope,
            _speedIntercept,
            _upPerPower,
            _yawOffset);
    }

    private static void Refit()
    {
        float powerMin = TrajectoryConfig.PowerMin.Value;
        float powerMax = TrajectoryConfig.PowerMax.Value;
        float span = Mathf.Max(0.0001f, powerMax - powerMin);

        _speedSlope = (TrajectoryConfig.SpeedAtPowerMax.Value - TrajectoryConfig.SpeedAtPowerMin.Value) / span;
        _speedIntercept = TrajectoryConfig.SpeedAtPowerMin.Value - _speedSlope * powerMin;
        _upPerPower = TrajectoryConfig.LaunchUpPerPower.Value;
        _yawOffset = TrajectoryConfig.YawOffsetDegrees.Value;

        if (Samples.Count == 0)
            return;

        int n = Samples.Count;
        var powers = new List<float>(n);
        var speeds = new List<float>(n);
        var upwardPerPower = new List<float>(n);
        var yaws = new List<float>(n);

        foreach (var sample in Samples)
        {
            Vector3 flat = new Vector3(sample.Velocity.x, 0f, sample.Velocity.z);
            float p = sample.Power;

            powers.Add(p);
            speeds.Add(Mathf.Min(flat.magnitude, 120f));

            if (p > 1f)
                upwardPerPower.Add(Mathf.Clamp(sample.Velocity.y / p, -0.01f, 0.05f));

            if (flat.sqrMagnitude > 0.04f)
                yaws.Add(Vector3.SignedAngle(sample.Aim, flat.normalized, Vector3.up));
        }

        // Theil-Sen: the median slope ignores one mispaired sample.
        var slopes = new List<float>();
        for (int i = 0; i < n; i++)
        {
            for (int j = i + 1; j < n; j++)
            {
                float dp = powers[j] - powers[i];
                if (Mathf.Abs(dp) < 1f)
                    continue;

                slopes.Add((speeds[j] - speeds[i]) / dp);
            }
        }

        float slope = 0f;
        if (slopes.Count > 0)
        {
            slopes.Sort();
            slope = slopes[slopes.Count / 2];
        }
        else
        {
            double sp2 = 0, sph = 0;
            for (int i = 0; i < n; i++)
            {
                sp2 += powers[i] * powers[i];
                sph += powers[i] * speeds[i];
            }

            if (sp2 > 1e-6)
                slope = (float)(sph / sp2);
        }

        if (slope > 1e-6f && !float.IsNaN(slope) && !float.IsInfinity(slope))
        {
            var offsets = new List<float>(n);
            for (int i = 0; i < n; i++)
                offsets.Add(speeds[i] - slope * powers[i]);

            offsets.Sort();
            _speedSlope = slope;
            _speedIntercept = Mathf.Max(0f, offsets[offsets.Count / 2]);
        }

        if (upwardPerPower.Count > 0)
        {
            upwardPerPower.Sort();
            _upPerPower = upwardPerPower[upwardPerPower.Count / 2];
        }

        // Median, not mean: one late or misread sample can be far off (e.g. 16 deg)
        // and would skew the mean, shifting every preview sideways by ~0.2 m.
        if (yaws.Count > 0)
        {
            yaws.Sort();
            _yawOffset = Mathf.Clamp(yaws[yaws.Count / 2], -25f, 25f);
        }
    }

    private static void Save()
    {
        try
        {
            using var writer = new StreamWriter(FilePath, false);
            writer.WriteLine("# power|aimX|aimY|aimZ|velX|velY|velZ");

            foreach (var sample in Samples)
            {
                writer.Write(sample.Power.ToString("R", CultureInfo.InvariantCulture));
                WritePart(writer, sample.Aim.x);
                WritePart(writer, sample.Aim.y);
                WritePart(writer, sample.Aim.z);
                WritePart(writer, sample.Velocity.x);
                WritePart(writer, sample.Velocity.y);
                WritePart(writer, sample.Velocity.z);
                writer.WriteLine();
            }
        }
        catch (Exception e)
        {
            Plugin.Log.LogWarning($"Trajectory: sample save failed: {e.Message}");
        }
    }

    private static void WritePart(TextWriter writer, float value)
    {
        writer.Write('|');
        writer.Write(value.ToString("R", CultureInfo.InvariantCulture));
    }

    private static bool TryFloat(string text, out float value)
    {
        return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
