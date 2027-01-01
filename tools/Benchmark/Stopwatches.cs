using System.Diagnostics;

namespace CoolPropSharp.Benchmark;

/// <summary>Measures how long short calculations take.</summary>
internal static class Stopwatches
{
    /// <summary>In ms. The compiler replaces code that runs often by a faster version, which must be finished before.</summary>
    private const double WarmUp = 60;

    /// <summary>In ms. Rounds this short often pass without an interruption by another program.</summary>
    private const double Round = 1.5;

    private const int Rounds = 24;

    /// <summary>
    /// Returns the time of a calculation in microseconds. It is the shortest of many rounds, because everything that disturbs a
    /// measurement makes it longer.
    /// </summary>
    /// <param name="calculation">Its result is kept, so that the compiler cannot leave anything out.</param>
    public static double MicrosecondsOf(Func<double> calculation)
    {
        double kept = 0;
        var watch = Stopwatch.StartNew();
        while (watch.Elapsed.TotalMilliseconds < WarmUp)
        {
            kept += calculation();
        }

        double shortest = double.PositiveInfinity;
        for (int i = 0; i < Rounds; i++)
        {
            int count = 0;
            watch.Restart();
            while (watch.Elapsed.TotalMilliseconds < Round)
            {
                kept += calculation();
                count++;
            }

            shortest = Math.Min(shortest, watch.Elapsed.TotalMicroseconds / count);
        }

        GC.KeepAlive(kept);
        return shortest;
    }
}
