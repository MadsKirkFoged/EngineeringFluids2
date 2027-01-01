using CoolPropSharp.Helmholtz;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.PureFluids.Equilibrium;

/// <summary>
/// Finds the stable phases of an equation that can have two transitions close to its critical point, such as the one of Xiang
/// and Deiters.
/// </summary>
/// <remarks>
/// <para>
/// There an isotherm of such an equation has two loops, and three densities can exist: a thin, a middle and a dense one. Each
/// two of them have a pressure at which their Gibbs energies agree, so there are three solutions. A search from a first guess
/// finds any of them. In the colder part, the fluid changes from the thin to the dense phase at once. In the hotter part it
/// passes the middle one on the way, and only one of the two transitions goes on to the critical point.
/// </para>
/// <para>
/// A pair of phases is stable if no third one can form from it. In a diagram of the Helmholtz energy per volume over the
/// density, the line through both phases then lies below the curve everywhere.
/// </para>
/// <para>
/// An isotherm with a single loop has only one pair of phases, and nothing needs to be compared. So the fluid is asked once, on
/// first use, at which temperatures there are two loops: see <see cref="FindTwoLoops"/>.
/// </para>
/// </remarks>
/// <param name="equation">The equation of state.</param>
/// <param name="limits">Its range.</param>
internal sealed class TwoTransitions(EquationOfState equation, FluidLimits limits)
{
    /// <summary>
    /// The second transition begins less than 1 % below the critical temperature. Farther below there is nothing to choose, even
    /// if there are two loops.
    /// </summary>
    private const double LowestReducedTemperature = 0.985;

    /// <summary>Largest difference of the Gibbs energies in equilibrium, divided by R·T.</summary>
    private const double Tolerance = 1e-9;

    /// <summary>Range of densities that contains both loops, as multiples of the critical density.</summary>
    private const double Thinnest = 0.01;

    private const double Densest = 5;

    private readonly Lazy<(double Lowest, double Highest)?> _twoLoops = new(() => FindTwoLoops(equation, limits));

    /// <summary>Whether there may be more than one transition at a temperature in K.</summary>
    public bool AreNear(double temperature) =>
        _twoLoops.Value is { } range && temperature > range.Lowest && temperature < range.Highest;

    /// <summary>Returns the stable pair of phases, or null when the isotherm has no loop that can be solved.</summary>
    /// <param name="temperature">In K.</param>
    /// <param name="found">The pair that was found from a first guess, if any.</param>
    public SaturatedPhases? ChooseStable(double temperature, SaturatedPhases? found)
    {
        IEnumerable<SaturatedPhases> all = AllPairs(temperature).Select(pair => SaturatedPhases.At(
            temperature, equation.PressureAt(temperature, pair.Vapour).Pressure, pair.Liquid, pair.Vapour));
        SaturatedPhases[] pairs = [.. (found is { } known ? all.Prepend(known) : all).Where(AreInEquilibrium)];
        double[] densities = [.. pairs.SelectMany(pair => new[] { pair.Liquid.Density, pair.Vapour.Density })];
        SaturatedPhases[] stable = [.. pairs.Where(pair => densities.All(density => !CanForm(density, pair)))];

        // If both transitions are stable, the one around the critical density goes on to the critical point.
        double critical = limits.CriticalDensity;
        return stable
            .OrderByDescending(pair => pair.Vapour.Density < critical && critical < pair.Liquid.Density)
            .Select(pair => (SaturatedPhases?)pair)
            .FirstOrDefault();
    }

    /// <summary>
    /// Returns the density in mol/m³ with the lowest Gibbs energy of all that have a pressure. Returns null where the usual
    /// search is good enough.
    /// </summary>
    /// <remarks>
    /// The usual search expects that the pressure of a gas rises ever more slowly with its density, and that of a liquid ever
    /// faster. If an equation can have two loops, neither is true close to the critical point, even where there is only one.
    /// </remarks>
    /// <param name="isotherm">The equation of state at the temperature.</param>
    /// <param name="pressure">In Pa.</param>
    public double? FindStableDensity(EquationAtTemperature isotherm, double pressure)
    {
        double temperature = isotherm.Temperature;
        bool isNear = temperature > LowestReducedTemperature * limits.CriticalTemperature
            && temperature < limits.CriticalTemperature;
        if (!isNear || _twoLoops.Value is null)
        {
            return null;
        }

        // Between two of these points the pressure only rises or only falls. A fluid is stable where it rises.
        List<CurvePoint> points = PressuresAlong(isotherm);
        var phases = new List<PhasePoint>();
        for (int i = 1; i < points.Count; i++)
        {
            if (points[i - 1].Y < pressure && points[i].Y >= pressure)
            {
                RootResult density = BracketedRoot.Toms748(
                    density => isotherm.PressureAt(density).Pressure / pressure - 1, points[i - 1].X, points[i].X);
                phases.Add(new PhasePoint(temperature, pressure, density.Root));
            }
        }

        return phases.Count == 0 ? null : phases.MinBy(GibbsEnergy).Density;
    }

    /// <summary>
    /// Follows an isotherm through both loops in small steps. The points where the pressure has a maximum or a minimum are
    /// included, because next to the critical point a whole loop lies between two steps.
    /// </summary>
    /// <returns>Densities in mol/m³ and pressures in Pa.</returns>
    private List<CurvePoint> PressuresAlong(EquationAtTemperature isotherm)
    {
        const double Step = 1.02;
        var points = new List<CurvePoint>();
        double thin = Thinnest * limits.CriticalDensity;
        PressureAndSlopes atThin = isotherm.PressureAt(thin);
        points.Add(new CurvePoint(thin, atThin.Pressure));
        for (double dense = Step * thin; dense < Densest * limits.CriticalDensity; dense *= Step)
        {
            PressureAndSlopes atDense = isotherm.PressureAt(dense);
            AddTurningPoints(points, isotherm, (thin, atThin), (dense, atDense));
            points.Add(new CurvePoint(dense, atDense.Pressure));
            (thin, atThin) = (dense, atDense);
        }

        return points;
    }

    /// <summary>Adds the points between two others at which the pressure has a maximum or a minimum.</summary>
    /// <remarks>
    /// If a whole loop lies between the two points, the slope is positive at both of them. But it has a minimum below zero in
    /// between, and the second derivative of the pressure shows this by a change of its sign.
    /// </remarks>
    private static void AddTurningPoints(
        List<CurvePoint> points,
        EquationAtTemperature isotherm,
        (double Density, PressureAndSlopes Pressure) thin,
        (double Density, PressureAndSlopes Pressure) dense)
    {
        if (thin.Pressure.Second < 0 == dense.Pressure.Second < 0)
        {
            AddTurningPoint(points, isotherm, thin, dense);
            return;
        }

        double steepest = RootOf(isotherm, pressure => pressure.Second, thin.Density, dense.Density);
        (double, PressureAndSlopes) middle = (steepest, isotherm.PressureAt(steepest));
        AddTurningPoint(points, isotherm, thin, middle);
        AddTurningPoint(points, isotherm, middle, dense);
    }

    /// <summary>Adds the point at which the slope of the pressure changes its sign, if there is one.</summary>
    private static void AddTurningPoint(
        List<CurvePoint> points,
        EquationAtTemperature isotherm,
        (double Density, PressureAndSlopes Pressure) thin,
        (double Density, PressureAndSlopes Pressure) dense)
    {
        if (thin.Pressure.First < 0 != dense.Pressure.First < 0)
        {
            double density = RootOf(isotherm, pressure => pressure.First, thin.Density, dense.Density);
            points.Add(new CurvePoint(density, isotherm.PressureAt(density).Pressure));
        }
    }

    private static double RootOf(
        EquationAtTemperature isotherm, Func<PressureAndSlopes, double> derivative, double thin, double dense) =>
        BracketedRoot.Toms748(density => derivative(isotherm.PressureAt(density)), thin, dense).Root;

    /// <summary>
    /// Returns the temperatures in K between which an isotherm has two loops, or null if the equation has no such isotherm.
    /// </summary>
    /// <remarks>
    /// The pressure falls at every density whose spinodal temperature is higher than that of the isotherm. So an isotherm has one
    /// loop for each peak of the spinodal curve that rises above it. The highest peak is the critical point. If there is a second
    /// one, two loops exist from the valley between both up to the lower peak. The points on the curve are so close that a peak
    /// between them would change the Gibbs energy by less than <see cref="Tolerance"/>.
    /// </remarks>
    private static (double Lowest, double Highest)? FindTwoLoops(EquationOfState equation, FluidLimits limits)
    {
        const int Points = 200;
        const double Thin = 0.5;
        const double Dense = 1.5;
        double[] curve = [.. Enumerable.Range(0, Points + 1)
            .Select(i => limits.CriticalDensity * (Thin + (Dense - Thin) * i / Points))
            .Select(density => SpinodalTemperatureAt(equation, limits, density))];
        int[] peaks = [.. Enumerable.Range(1, Points - 1).Where(i => curve[i] > curve[i - 1] && curve[i] >= curve[i + 1])];
        if (peaks.Length < 2)
        {
            return null;
        }

        // Valley and peak lie between the points, so they are a little lower and higher.
        double margin = 1e-5 * limits.CriticalTemperature;
        double valley = curve[peaks[0]..peaks[^1]].Min();
        double lowerPeak = peaks.Select(i => curve[i]).Order().ElementAt(^2);
        return (valley - margin, lowerPeak + margin);
    }

    /// <summary>
    /// Returns the temperature in K below which a fluid of a density in mol/m³ is unstable, or the lowest one that counts if it
    /// is stable even there.
    /// </summary>
    private static double SpinodalTemperatureAt(EquationOfState equation, FluidLimits limits, double density)
    {
        double Slope(double temperature) => equation.PressureAt(temperature, density).First;
        double lowest = LowestReducedTemperature * limits.CriticalTemperature;
        if (Slope(lowest) >= 0)
        {
            return lowest;
        }

        // At the critical point itself, rounding may leave a slope below zero.
        RootResult found = BracketedRoot.Toms748(Slope, lowest, limits.CriticalTemperature);
        return found.Found ? found.Root : limits.CriticalTemperature;
    }

    /// <summary>Liquid and vapour of every loop, and of the thinnest and the densest phase.</summary>
    private IEnumerable<(double Liquid, double Vapour)> AllPairs(double temperature)
    {
        double thinnest = Thinnest * limits.CriticalDensity;
        double densest = Densest * limits.CriticalDensity;
        return new[]
            {
                // The only one of the three that finds the small loop next to the critical point.
                EqualAreaConstruction.Solve(equation, temperature, limits.CriticalDensity),
                EqualAreaConstruction.SolveBetween(equation, temperature, thinnest, densest),
            }
            .OfType<(double Liquid, double Vapour)>()
            .Concat(EqualAreaConstruction.SolveEachOfTwoLoops(equation, temperature, thinnest, densest));
    }

    private bool AreInEquilibrium(SaturatedPhases pair) =>
        Math.Abs(GibbsEnergy(pair.Liquid) - GibbsEnergy(pair.Vapour)) <= Tolerance;

    /// <summary>Whether the Gibbs energy falls when a phase of another density forms from a pair of phases.</summary>
    private bool CanForm(double density, SaturatedPhases pair)
    {
        double thermalPressure = density * equation.GasConstant * pair.Vapour.Temperature;
        double change = HelmholtzEnergy(pair.Vapour.Temperature, density)
            + pair.Vapour.Pressure / thermalPressure
            - GibbsEnergy(pair.Vapour);
        return change < -Tolerance;
    }

    /// <summary>g / (R·T) without the part that only depends on temperature.</summary>
    private double GibbsEnergy(PhasePoint phase) =>
        HelmholtzEnergy(phase.Temperature, phase.Density)
        + equation.PressureAt(phase.Temperature, phase.Density).Pressure
        / (phase.Density * equation.GasConstant * phase.Temperature);

    /// <summary>a / (R·T) without the part that only depends on temperature.</summary>
    private double HelmholtzEnergy(double temperature, double density) =>
        equation.ResidualAt(temperature, density).Value + Math.Log(density / equation.ReducingDensity);
}
