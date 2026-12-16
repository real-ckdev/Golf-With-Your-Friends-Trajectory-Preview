using System.Runtime.InteropServices;

namespace GolfTrajectory.Simulation;

/// <summary>
/// High-resolution timer for diagnostics. The game's IL2CPP reference set does not
/// expose the static Stopwatch members, so this calls the Windows counter directly.
/// </summary>
internal static class SimClock
{
    [DllImport("kernel32.dll")]
    private static extern bool QueryPerformanceCounter(out long count);

    [DllImport("kernel32.dll")]
    private static extern bool QueryPerformanceFrequency(out long frequency);

    public static readonly double MsPerTick;
    private static readonly bool Available;

    static SimClock()
    {
        try
        {
            if (QueryPerformanceFrequency(out long frequency) && frequency > 0)
            {
                MsPerTick = 1000.0 / frequency;
                Available = true;
            }
        }
        catch
        {
            Available = false;
        }
    }

    public static long Now()
    {
        if (Available && QueryPerformanceCounter(out long count))
            return count;
        return 0;
    }

    public static double ToMs(long ticks) => ticks * MsPerTick;
}
