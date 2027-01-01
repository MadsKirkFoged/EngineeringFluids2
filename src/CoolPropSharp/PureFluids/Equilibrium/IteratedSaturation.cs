using CoolPropSharp.Data;
using CoolPropSharp.Helmholtz;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.PureFluids.Equilibrium;

/// <summary>
/// Saturation of a pure fluid by solving for equal pressures and equal Gibbs energies of liquid and vapour. Needed for
/// fluids without superancillary functions, and to check these functions.
/// </summary>
/// <remarks>
/// The equations and their solution with Newton's method are those of R. Akasaka, J. Therm. Sci. Technol. 3 (2008) 442.
/// </remarks>
/// <param name="equation">The equation of state.</param>
/// <param name="limits">Its range.</param>
/// <param name="ancillaries">Starting values.</param>
/// <param name="splines">Densities close to the critical point, or null to calculate them like all others.</param>
/// <param name="criticalMargin">
/// A temperature closer than this, in K, to the critical temperature counts as critical.
/// </param>
/// <param name="transitions">
/// Chooses the stable phases if the equation can have two transitions, or null for all others.
/// </param>
internal sealed class IteratedSaturation(
    EquationOfState equation,
    FluidLimits limits,
    SaturationAncillaries ancillaries,
    CriticalSplinesData? splines,
    double criticalMargin,
    TwoTransitions? transitions = null)
    : SaturationCurve(equation, limits)
{
    private const int MaximumIterations = 200;

    /// <summary>Allowed difference of the reduced pressures and Gibbs energies before the last step.</summary>
    private const double Tolerance = 1e-10;

    /// <summary>The original accepts a pressure outside of the curve by this fraction.</summary>
    private const double PressureMargin = 1e-6;

    /// <summary>A pressure this close to the critical one, as a fraction, counts as critical.</summary>
    private const double CriticalPressureMargin = 1e-10;

    /// <summary>
    /// The published critical temperature and pressure do not fit to the equation of state exactly. So the temperature
    /// that belongs to a pressure close to the critical one can be higher than the published critical temperature. Most
    /// fluids differ by less than 0.01 %, but R40 by 0.56 %.
    /// </summary>
    private const double CriticalTemperatureMargin = 0.01;

    /// <summary>
    /// The published triple-point pressure can be lower than the lowest pressure of the equation of state, for methyl linoleate by
    /// 2.4 %. A fluid boils at such a pressure a little further below the triple point than <see cref="SaturationCurve.Covers"/>
    /// allows. In K.
    /// </summary>
    private const double ExtrapolationToTriplePressure = 1;

    /// <inheritdoc/>
    public override bool IsCritical(double temperature) =>
        Math.Abs(temperature - Limits.HighestSaturationTemperature) <= criticalMargin;

    /// <inheritdoc/>
    public override SaturatedPhases AtTemperature(double temperature)
    {
        double highest = Limits.HighestSaturationTemperature;
        if (IsCritical(temperature))
        {
            return CriticalPointAt(temperature);
        }

        if (!Covers(temperature))
        {
            throw new OutOfRangeException(
                $"There is no saturated state at {temperature} K. The saturation curve extends from "
                + $"{Limits.TripleTemperature} K to {highest} K.");
        }

        return splines is not null && temperature > splines.MinimumTemperature
            ? FromSplines(splines, temperature) ?? Solve(temperature)
            : Solve(temperature);
    }

    /// <inheritdoc/>
    public override SaturatedPhases AtPressure(double pressure)
    {
        double highest = Limits.HighestSaturationPressure;
        if (!(pressure >= Limits.TriplePressure * (1 - PressureMargin) && pressure <= highest * (1 + PressureMargin)))
        {
            throw new OutOfRangeException(
                $"There is no saturated state at {pressure} Pa. The saturation curve extends from "
                + $"{Limits.TriplePressure} Pa to {highest} Pa.");
        }

        if (Math.Abs(pressure / highest - 1) <= CriticalPressureMargin)
        {
            return SaturatedPhases.At(
                Limits.HighestSaturationTemperature, highest, Limits.CriticalDensity, Limits.CriticalDensity);
        }

        RisingRoot temperature = FindTemperature(pressure, Limits.TripleTemperature - AllowedExtrapolation);
        if (temperature.Position == RootPosition.BelowRange)
        {
            temperature = FindTemperature(pressure, Limits.TripleTemperature - ExtrapolationToTriplePressure);
        }

        if (temperature.Position != RootPosition.InRange)
        {
            throw new SolutionNotFoundException(
                $"Could not find the temperature at which the fluid boils at {pressure} Pa.");
        }

        SaturatedPhases found = Solve(temperature.X);
        return SaturatedPhases.At(temperature.X, pressure, found.Liquid.Density, found.Vapour.Density);
    }

    /// <summary>The temperature in K, not below the lowest one, at which the fluid boils at a pressure.</summary>
    private RisingRoot FindTemperature(double pressure, double lowest) => RisingFunction.FindRoot(
        t =>
        {
            // The logarithm of the pressure is nearly a straight line over 1/T, so few steps are needed.
            SaturatedPhases phases = Solve(t);
            double difference = Math.Log(phases.Liquid.Pressure / pressure);
            return (difference, PressureSlope(phases) / phases.Liquid.Pressure);
        },
        lowest,
        Limits.HighestSaturationTemperature * (1 + CriticalTemperatureMargin),
        start: StartAtPressure(pressure),
        residualTolerance: 1e-9);

    /// <summary>
    /// Close to the critical point the equations for equilibrium become singular. Splines replace them there. Returns
    /// null where they end a little below the critical temperature.
    /// </summary>
    private SaturatedPhases? FromSplines(CriticalSplinesData data, double temperature)
    {
        double critical = Limits.CriticalDensity;
        if (Root(data.Liquid, critical, data.MaximumDensity) is not { } liquid
            || Root(data.Vapour, data.MinimumDensity, critical) is not { } vapour)
        {
            return null;
        }

        double pressure = (Equation.PressureAt(temperature, liquid).Pressure
            + Equation.PressureAt(temperature, vapour).Pressure) / 2;
        return SaturatedPhases.At(temperature, pressure, liquid, vapour);

        double? Root(IReadOnlyList<double> c, double lowest, double highest)
        {
            double[] densities = [.. RealRoots.OfCubic(c[0], c[1], c[2], c[3] - temperature)
                .Where(density => density > lowest && density < highest)];
            return densities.Length == 1 ? densities[0] : null;
        }
    }

    private SaturatedPhases Solve(double temperature) =>
        TrySolve(temperature) ?? throw new SolutionNotFoundException(
            $"Could not find liquid and vapour in equilibrium at {temperature} K.");

    private SaturatedPhases? TrySolve(double temperature)
    {
        SaturatedPhases? phases = SolveWithNewton(temperature);
        phases = transitions?.AreNear(temperature) == true
            ? transitions.ChooseStable(temperature, phases)
            : phases ?? SolveWithEqualAreas(temperature);
        if (phases is not null)
        {
            return phases;
        }

        // The critical temperature of the equation can be a little lower than the published one. In between, liquid
        // and vapour are already the same.
        return EqualAreaConstruction.DensityOfMergedPhases(Equation, temperature, Limits.CriticalDensity) is { } density
            ? ToPhases(temperature, density, density)
            : null;
    }

    private SaturatedPhases? SolveWithEqualAreas(double temperature) =>
        EqualAreaConstruction.Solve(Equation, temperature, Limits.CriticalDensity) is { } densities
            ? ToPhases(temperature, densities.Liquid, densities.Vapour)
            : null;

    /// <summary>
    /// Returns dp/dT in Pa/K along the saturation curve. At the critical point, where it ends, this is the slope at constant
    /// density.
    /// </summary>
    private double PressureSlope(SaturatedPhases phases) =>
        TwoPhaseProperties.AreDistinct(phases.Liquid.Density, phases.Vapour.Density)
            ? 1 / TwoPhaseProperties.TemperatureSlope(Equation, phases)
            : Equation.At(phases.Liquid.Temperature, phases.Liquid.Density).GradientOf(Property.Pressure).X;

    private double StartAtPressure(double pressure)
    {
        try
        {
            return ancillaries.BubblePressure.TemperatureAt(pressure);
        }
        catch (SolutionNotFoundException)
        {
            return Limits.HighestSaturationTemperature; // Some fitted equations end just below the critical pressure.
        }
    }

    /// <summary>Returns null when the method does not converge.</summary>
    private SaturatedPhases? SolveWithNewton(double temperature)
    {
        // Next to the critical point the fitted densities may meet too early. A slightly colder state keeps them apart.
        double nearlyCritical = 0.9999 * Equation.ReducingTemperature;
        double start = temperature > nearlyCritical ? temperature - 0.1 : temperature;
        double liquid = ancillaries.LiquidDensity.At(start) / Equation.ReducingDensity;
        double vapour = ancillaries.VapourDensity.At(start) / Equation.ReducingDensity;

        EquationAtTemperature isotherm = Equation.AtTemperature(temperature);
        for (int i = 0; i < MaximumIterations; i++)
        {
            var l = new ReducedPhase(isotherm, liquid, Equation.ReducingDensity);
            var v = new ReducedPhase(isotherm, vapour, Equation.ReducingDensity);

            double pressures = v.Pressure - l.Pressure;
            double gibbsEnergies = v.GibbsEnergy - l.GibbsEnergy;
            double determinant = v.PressureSlope * l.GibbsSlope - l.PressureSlope * v.GibbsSlope;
            double liquidStep = (gibbsEnergies * v.PressureSlope - pressures * v.GibbsSlope) / determinant;
            double vapourStep = (gibbsEnergies * l.PressureSlope - pressures * l.GibbsSlope) / determinant;

            double fraction = FractionOfStep(liquid, liquidStep, vapour, vapourStep);
            liquid += fraction * liquidStep;
            vapour += fraction * vapourStep;

            bool isSolved = Math.Abs(pressures) + Math.Abs(gibbsEnergies) <= Tolerance;
            if (isSolved && Math.Abs(vapourStep) <= Tolerance * vapour)
            {
                return ToPhases(temperature, liquid * Equation.ReducingDensity, vapour * Equation.ReducingDensity);
            }
        }

        return null;
    }

    /// <summary>
    /// Shortens a step that would exchange the phases or leave the range of densities.
    /// </summary>
    private double FractionOfStep(double liquid, double liquidStep, double vapour, double vapourStep)
    {
        double critical = Limits.CriticalDensity / Equation.ReducingDensity;
        double fraction = 1;
        while (fraction > 1e-6)
        {
            double newLiquid = liquid + fraction * liquidStep;
            double newVapour = vapour + fraction * vapourStep;
            if (newLiquid > critical && newVapour > 0 && newVapour < critical)
            {
                break;
            }

            fraction /= 2;
        }

        return fraction;
    }

    private SaturatedPhases ToPhases(double temperature, double liquid, double vapour)
    {
        // The pressure of a cold liquid is the small difference of large terms, but that of the vapour is exact.
        double pressure = Equation.PressureAt(temperature, vapour).Pressure;
        return SaturatedPhases.At(temperature, pressure, liquid, vapour);
    }

    /// <summary>
    /// The quantities that are equal in both phases, each without the parts that only depend on temperature:
    /// J = p / (rho_r·R·T) and K = g / (R·T).
    /// </summary>
    private readonly struct ReducedPhase
    {
        public ReducedPhase(EquationAtTemperature isotherm, double delta, double reducingDensity)
        {
            HelmholtzDerivatives alpha = isotherm.ResidualAt(delta * reducingDensity);
            Pressure = delta * (1 + alpha.Delta);
            PressureSlope = 1 + 2 * alpha.Delta + alpha.DeltaDelta;
            GibbsEnergy = alpha.Delta + alpha.Value + Math.Log(delta);
            GibbsSlope = PressureSlope / delta;
        }

        public double Pressure { get; }

        public double PressureSlope { get; }

        public double GibbsEnergy { get; }

        /// <summary>From dg = dp / rho at constant temperature.</summary>
        public double GibbsSlope { get; }
    }
}
