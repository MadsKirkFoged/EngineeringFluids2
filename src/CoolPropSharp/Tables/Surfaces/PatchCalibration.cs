namespace CoolPropSharp.Tables.Surfaces;

/// <summary>
/// Finds the smallest box around the critical point outside of which the tables are accurate enough.
/// </summary>
/// <remarks>
/// The search starts with the default box and moves its four sides one after the other towards the critical point. A
/// side may move as long as the tables agree with the model on a line next to it. The method and its numbers are those
/// of the original.
/// </remarks>
internal sealed class PatchCalibration
{
    private const int ProbesPerLine = 12;

    /// <summary>
    /// A few probes may fail. The box is meant for the critical point, not for a single inaccurate cell.
    /// </summary>
    private const int ToleratedFailures = 2;

    /// <summary>Relative distance between a side of the box and the line on which the tables are tested.</summary>
    private const double DistanceOfLine = 0.005;

    /// <summary>Number of times the way of a side is halved.</summary>
    private const int Steps = 6;

    private static readonly (Property Property, double Tolerance)[] s_tolerances =
    [
        (Property.MassDensity, 0.01),
        (Property.MassEnthalpy, 0.01),
        (Property.MassEntropy, 0.01),
        (Property.SpeedOfSound, 0.05),
    ];

    private readonly SurfaceSource _source;
    private readonly Surface _surface;

    private PatchCalibration(SurfaceSource source, Surface surface)
    {
        _source = source;
        _surface = surface;
    }

    /// <summary>Finds the box.</summary>
    /// <param name="source">The model that will calculate the states in the box.</param>
    /// <param name="surface">The tables for pressure and temperature.</param>
    public static CriticalPatchBox FindBox(SurfaceSource source, Surface surface)
    {
        var calibration = new PatchCalibration(source, surface);
        CriticalPatchBox start = CriticalPatchBox.Default;

        // Next to the highest temperature of a model the box could not be filled with states.
        double hottest = source.HighestTemperature / source.CriticalTemperature;
        return new CriticalPatchBox(
            LowestTemperature: MoveSide(
                start.LowestTemperature, side => calibration.IsAccurateAtTemperature(side * (1 - DistanceOfLine))),
            HighestTemperature: MoveSide(
                Math.Min(start.HighestTemperature, hottest),
                side => calibration.IsAccurateAtTemperature(side * (1 + DistanceOfLine))),
            LowestPressure: MoveSide(
                start.LowestPressure, side => calibration.IsAccurateAtPressure(side * (1 - DistanceOfLine))),
            HighestPressure: MoveSide(
                start.HighestPressure, side => calibration.IsAccurateAtPressure(side * (1 + DistanceOfLine))));
    }

    /// <summary>
    /// Returns the position closest to 1, the critical point, at which the tables next to the side are accurate.
    /// </summary>
    private static double MoveSide(double start, Func<double, bool> isAccurateNextTo)
    {
        if (!isAccurateNextTo(start))
        {
            return start;
        }

        double accurate = start;
        double inaccurate = 1;
        for (int step = 0; step < Steps; step++)
        {
            double middle = (accurate + inaccurate) / 2;
            if (isAccurateNextTo(middle))
            {
                accurate = middle;
            }
            else
            {
                inaccurate = middle;
            }
        }

        return accurate;
    }

    private bool IsAccurateAtTemperature(double reducedTemperature) => IsAccurateOn(
        CriticalPatchBox.Default.LowestPressure,
        CriticalPatchBox.Default.HighestPressure,
        reducedPressure => ErrorAt(reducedTemperature, reducedPressure));

    private bool IsAccurateAtPressure(double reducedPressure) => IsAccurateOn(
        CriticalPatchBox.Default.LowestTemperature,
        CriticalPatchBox.Default.HighestTemperature,
        reducedTemperature => ErrorAt(reducedTemperature, reducedPressure));

    /// <summary>
    /// Tests points on a line. Without a single point that can be compared, the tables do not count as accurate.
    /// </summary>
    private static bool IsAccurateOn(double start, double end, Func<double, double?> errorAt)
    {
        double[] errors =
        [
            .. Enumerable.Range(0, ProbesPerLine)
                .Select(i => errorAt(start + (i + 0.5) / ProbesPerLine * (end - start)))
                .OfType<double>(),
        ];
        return errors.Length > 0 && errors.Count(error => error > 1) <= ToleratedFailures;
    }

    /// <summary>
    /// Returns the largest error of the tables in multiples of the tolerance, or null when there is nothing to compare.
    /// </summary>
    private double? ErrorAt(double reducedTemperature, double reducedPressure)
    {
        double temperature = reducedTemperature * _source.CriticalTemperature;
        double pressure = reducedPressure * _source.CriticalPressure;
        if (_surface.Find(pressure, temperature) is not { } point)
        {
            return null;
        }

        double largest = 0;
        try
        {
            FluidState state = _source.StateAt(SurfaceKind.PressureTemperature, pressure, temperature);
            foreach ((Property property, double tolerance) in s_tolerances)
            {
                double exact = state[property];
                largest = Math.Max(largest, Math.Abs(point[property] - exact) / Math.Abs(exact) / tolerance);
            }
        }
        catch (PropertyNotAvailableException)
        {
            // Close to the critical point there may be no speed of sound. The others decide.
        }
        catch (FluidPropertyException)
        {
            return null;
        }

        return largest;
    }
}
