using CoolPropSharp.Numerics;

namespace CoolPropSharp.Incompressible;

/// <summary>
/// Finds the temperature of a liquid from its pressure and density, enthalpy or entropy.
/// </summary>
/// <remarks>
/// <para>
/// Normally a liquid expands when it is heated, and its enthalpy and entropy rise, so there is one solution. There are
/// exceptions. Water and dilute brines are densest a little above their freezing point. And the correction of enthalpy
/// and entropy for pressure is so simple that at some hundred MPa both may fall with temperature.
/// </para>
/// <para>
/// Where a curve certainly has one direction in the whole range of the liquid, Newton's method finds the solution in a few
/// steps. For the others there are two searches. The first one is that of the original, over the whole range of the data.
/// When several temperatures fit, it decides which one is returned. It fails when the curve bends back, also in the part where
/// the liquid is frozen: see 07-A10.2 in docs/DIFFERENCES.md. Then the second one finds every solution of the liquid.
/// </para>
/// </remarks>
internal sealed class TemperatureSearch(CaloricCurves curves, LiquidRange range)
{
    /// <summary>
    /// The pressure of zero slope is only known at some temperatures. Between them it is at most a fifth lower for all liquids
    /// of the library.
    /// </summary>
    private const double SafetyFactor = 2;

    // First guesses of the temperature. Those from enthalpy and entropy are made for zero pressure.
    private readonly Lazy<InverseEstimate> _fromDensity = new(() => EstimateOf(range, new SteadyDensity(curves)));
    private readonly Lazy<InverseEstimate> _fromEnthalpy = new(() => EstimateOf(range, new SteadyEnthalpy(curves, 0)));
    private readonly Lazy<InverseEstimate> _fromEntropy = new(() => EstimateOf(range, new SteadyEntropy(curves, 0)));

    private readonly Lazy<bool> _densityIsSteady = new(() =>
        SampleTemperatures(range).All(temperature => curves.DensitySlopeAt(temperature) < 0));

    private readonly Lazy<double> _highestSteadyPressure = new(() =>
        SampleTemperatures(range).Min(curves.PressureOfZeroSlopeAt) / SafetyFactor);

    /// <summary>Whether the density certainly falls with temperature in the whole range of the liquid.</summary>
    public bool DensityIsSteady => _densityIsSteady.Value;

    /// <summary>In Pa. Up to this pressure enthalpy and entropy certainly rise with temperature.</summary>
    public double HighestSteadyPressure => _highestSteadyPressure.Value;

    /// <summary>Finds the temperature in K at which the liquid has a density in kg/m³.</summary>
    public double FromDensity(double density, double pressure) =>
        (DensityIsSteady ? FollowSlope(density, pressure, new SteadyDensity(curves), _fromDensity.Value) : null)
        ?? SearchThoroughly(density, pressure, new Curve("density", "kg/m³", -1, curves.DensityAt, curves.DensitySlopeAt));

    /// <summary>Finds the temperature in K at which the liquid has an enthalpy in J/kg.</summary>
    public double FromEnthalpy(double enthalpy, double pressure) =>
        (pressure <= HighestSteadyPressure
            ? FollowSlope(enthalpy, pressure, new SteadyEnthalpy(curves, pressure), _fromEnthalpy.Value)
            : null)
        ?? SearchThoroughly(
            enthalpy, pressure, RisingCurve("enthalpy", "J/kg", pressure, curves.EnthalpyAt, curves.EnthalpySlopeAt));

    /// <summary>Finds the temperature in K at which the liquid has an entropy in J/(kg·K).</summary>
    public double FromEntropy(double entropy, double pressure) =>
        (pressure <= HighestSteadyPressure
            ? FollowSlope(entropy, pressure, new SteadyEntropy(curves, pressure), _fromEntropy.Value)
            : null)
        ?? SearchThoroughly(
            entropy, pressure, RisingCurve("entropy", "J/(kg·K)", pressure, curves.EntropyAt, curves.EntropySlopeAt));

    /// <summary>A property that normally rises with temperature, at one pressure.</summary>
    private static Curve RisingCurve(
        string quantity,
        string unit,
        double pressure,
        Func<double, double, double> at,
        Func<double, double, double> slopeAt) =>
        new(quantity, unit, UsualDirection: 1, T => at(T, pressure), T => slopeAt(T, pressure));

    private static InverseEstimate EstimateOf<TCurve>(LiquidRange range, TCurve curve)
        where TCurve : struct, ISteadyCurve
    {
        (double lowest, double slopeAtLowest) = curve.At(range.LowestTemperature);
        (double highest, double slopeAtHighest) = curve.At(range.HighestTemperature);
        return new InverseEstimate(
            new CurvePoint(range.LowestTemperature, lowest),
            slopeAtLowest,
            new CurvePoint(range.HighestTemperature, highest),
            slopeAtHighest);
    }

    /// <summary>
    /// Evenly spaced temperatures from the lowest to the highest one of the liquid. A model is often created for a single
    /// state, so there are only as many as necessary.
    /// </summary>
    private static IEnumerable<double> SampleTemperatures(LiquidRange range)
    {
        const int Intervals = 50;
        double step = (range.HighestTemperature - range.LowestTemperature) / Intervals;
        return Enumerable.Range(0, Intervals + 1).Select(i => range.LowestTemperature + i * step);
    }

    /// <summary>The two searches for a curve that may bend back.</summary>
    private double SearchThoroughly(double wanted, double pressure, Curve curve)
    {
        if (range.IsAlwaysFrozen)
        {
            throw NoSolution(wanted, pressure, curve);
        }

        bool IsLiquid(double temperature) => range.FindProblem(temperature, pressure) is null;

        if (SearchWholeRange(wanted, curve) is { } found && IsLiquid(found))
        {
            return found;
        }

        double[] solutions = [.. SearchEveryPart(wanted, curve)];
        if (solutions.Length == 0)
        {
            throw NoSolution(wanted, pressure, curve);
        }

        // A solution at which the liquid would boil is no solution. The caller explains why the first one is refused.
        return solutions.FirstOrDefault(IsLiquid, defaultValue: solutions[0]);
    }

    /// <summary>
    /// Newton's method for a curve with one direction in the whole range of the liquid, so that there is one solution. Returns null
    /// when it does not end within the range, or when the liquid boils there; the other searches then decide.
    /// </summary>
    private double? FollowSlope<TCurve>(double wanted, double pressure, TCurve curve, InverseEstimate estimate)
        where TCurve : struct, ISteadyCurve
    {
        if (range.IsAlwaysFrozen)
        {
            return null;
        }

        const int MaximumSteps = 20;
        const double Rounding = 1e-11; // In K.
        double lastSize = 0; // Not known yet, so the first step is only the last one if it is tiny.
        (double lowest, double highest) = (range.LowestTemperature, range.HighestTemperature);
        double temperature = estimate.At(wanted) is var guess && double.IsFinite(guess)
            ? Math.Clamp(guess, lowest, highest)
            : (lowest + highest) / 2;
        for (int i = 0; i < MaximumSteps; i++)
        {
            (double value, double slope) = curve.At(temperature);
            double next = temperature - (value - wanted) / slope;
            double size = Math.Abs(next - temperature);
            if (IsLastStep(size, lastSize))
            {
                double inside = Math.Clamp(next, lowest, highest);
                return Math.Abs(next - inside) <= Rounding && range.FindProblem(inside, pressure) is null ? inside : null;
            }

            next = Math.Clamp(next, lowest, highest);
            if (next == temperature)
            {
                return null; // The solution lies beyond this end.
            }

            (temperature, lastSize) = (next, size);
        }

        return null;
    }

    /// <summary>Whether the error after a step of Newton's method is negligible. Both sizes are in K.</summary>
    /// <remarks>
    /// The error is c·size² with c = |f''/(2f')|. For most liquids c is less than 1/100 per kelvin. But next to the temperature at
    /// which a dilute brine is densest it can exceed 10. So after a step of medium size, c is estimated from the step before.
    /// </remarks>
    private static bool IsLastStep(double size, double lastSize)
    {
        const double TinyStep = 1e-6;
        const double MediumStep = 1e-5;
        const double NegligibleError = 1e-12;
        double ratio = size / lastSize;
        return size <= TinyStep || (size <= MediumStep && size * ratio * ratio <= NegligibleError);
    }

    /// <summary>
    /// Searches as the original does: by Brent's method between the lowest and the highest temperature of the data,
    /// frozen states included.
    /// </summary>
    /// <returns>A solution, which may be a frozen state, or null when both ends are on the same side.</returns>
    private double? SearchWholeRange(double wanted, Curve curve)
    {
        (double lowest, double highest) = (range.LowestTemperatureOfData, range.HighestTemperature);
        double averageSlope = Math.Abs(curve.At(highest) - curve.At(lowest)) / (highest - lowest);
        if (averageSlope == 0)
        {
            return null; // Every temperature or none would fit.
        }

        double rounding = 1e-12 * averageSlope + 1e-15 * Math.Abs(wanted);

        // Once only rounding errors are left, the search must end. Their sign could lead it to another solution.
        double Difference(double temperature) =>
            curve.At(temperature) - wanted is var difference && Math.Abs(difference) > rounding ? difference : 0;

        RootResult result = BracketedRoot.BrentOfOriginal(Difference, lowest, highest);
        return result.Found ? result.Root : null;
    }

    /// <summary>
    /// Divides the range of the liquid at the turning points of the curve and searches in every part. The solutions with
    /// the normal behaviour come first.
    /// </summary>
    private IEnumerable<double> SearchEveryPart(double wanted, Curve curve)
    {
        double[] borders = [range.LowestTemperature, .. TurningPoints(curve), range.HighestTemperature];
        var unusual = new List<double>();
        for (int i = 1; i < borders.Length; i++)
        {
            int direction = Math.Sign(curve.At(borders[i]) - curve.At(borders[i - 1]));
            if (direction == 0 || FindBetween(borders[i - 1], borders[i], direction, wanted, curve) is not { } temperature)
            {
                continue;
            }

            if (direction == curve.UsualDirection)
            {
                yield return temperature;
            }
            else
            {
                unusual.Add(temperature);
            }
        }

        foreach (double temperature in unusual)
        {
            yield return temperature;
        }
    }

    /// <summary>The temperatures in K where the curve changes between rising and falling, in ascending order.</summary>
    private IReadOnlyList<double> TurningPoints(Curve curve)
    {
        // The borders do not need to be exact, because the search uses the curve itself.
        const int Degree = 24;
        return ChebyshevSeries
            .Interpolate(curve.SlopeAt, range.LowestTemperature, range.HighestTemperature, Degree)
            .Roots();
    }

    /// <summary>Searches a part of the curve that only rises or only falls.</summary>
    private static double? FindBetween(double lowest, double highest, int direction, double wanted, Curve curve)
    {
        // Values that differ by less than this temperature are the same but for rounding.
        const double Rounding = 1e-11;
        double averageSlope = Math.Abs(curve.At(highest) - curve.At(lowest)) / (highest - lowest);

        // Turning a falling curve upside down makes it a rising one.
        RisingRoot result = RisingFunction.FindRoot(
            temperature => (direction * (curve.At(temperature) - wanted), direction * curve.SlopeAt(temperature)),
            lowest,
            highest,
            start: (lowest + highest) / 2,
            residualTolerance: Rounding * averageSlope);
        return result.Position == RootPosition.InRange ? result.X : null;
    }

    private OutOfRangeException NoSolution(double wanted, double pressure, Curve curve)
    {
        bool isTooCold = range.IsAlwaysFrozen
            || curve.UsualDirection * (wanted - curve.At(range.LowestTemperature)) < 0;
        (string reason, double limit) = isTooCold
            ? (range.LowestTemperature == range.FreezingTemperature
                ? "The liquid freezes"
                : "The liquid would be too cold. The data begin", range.LowestTemperature)
            : ("The liquid would be too hot. The data end", range.HighestTemperature);
        return new OutOfRangeException(
            $"The liquid cannot have the {curve.Quantity} {wanted:G8} {curve.Unit} at {pressure:G8} Pa. {reason} at "
            + $"{limit:F2} K, where it has {curve.At(limit):G8} {curve.Unit}.");
    }

    /// <summary>A function of the temperature at fixed pressure, with what is needed to search on it.</summary>
    /// <param name="Quantity">Name of the property for messages.</param>
    /// <param name="Unit">Its unit for messages.</param>
    /// <param name="UsualDirection">1 when the property normally rises with temperature, -1 when it falls.</param>
    /// <param name="At">Returns the property at a temperature in K.</param>
    /// <param name="SlopeAt">Returns the slope of the property at a temperature in K.</param>
    private sealed record Curve(
        string Quantity,
        string Unit,
        int UsualDirection,
        Func<double, double> At,
        Func<double, double> SlopeAt);

    /// <summary>
    /// A property and its slope together. The compiler merges such a structure into <see cref="FollowSlope"/>, which is several times
    /// faster than the functions of a <see cref="Curve"/>.
    /// </summary>
    private interface ISteadyCurve
    {
        (double Value, double Slope) At(double temperature);
    }

    private readonly struct SteadyDensity(CaloricCurves curves) : ISteadyCurve
    {
        public (double Value, double Slope) At(double temperature) =>
            (curves.DensityAt(temperature), curves.DensitySlopeAt(temperature));
    }

    private readonly struct SteadyEnthalpy(CaloricCurves curves, double pressure) : ISteadyCurve
    {
        public (double Value, double Slope) At(double temperature) => curves.EnthalpyWithSlopeAt(temperature, pressure);
    }

    private readonly struct SteadyEntropy(CaloricCurves curves, double pressure) : ISteadyCurve
    {
        public (double Value, double Slope) At(double temperature) => curves.EntropyWithSlopeAt(temperature, pressure);
    }
}
