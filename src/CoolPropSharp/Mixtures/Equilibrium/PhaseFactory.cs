using CoolPropSharp.Helmholtz;

namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>Creates phases of any composition at one temperature and pressure. Its task is to find their densities.</summary>
/// <remarks>
/// <see cref="Isotherm"/> knows every density that belongs to a pressure, but it examines the whole curve first. An iteration
/// asks for hundreds of phases, so <see cref="DensityApproach"/> goes straight to the wanted density first. <see cref="Isotherm"/> is
/// asked only where that decides nothing: multi-fluid equations have more branches between gas and liquid, which mean nothing.
/// </remarks>
/// <param name="equation">The equation of the components.</param>
/// <param name="temperature">In K.</param>
/// <param name="pressure">In Pa.</param>
internal sealed class PhaseFactory(IMixtureEquation equation, double temperature, double pressure)
{
    /// <summary>
    /// Mole fractions below this are raised to it. Even smaller ones, which occur in cold vapours and for helium in cold
    /// liquids, would vanish when two of them are multiplied. The amount has no influence on any property.
    /// </summary>
    public const double SmallestFraction = 1e-150;

    /// <summary>In K.</summary>
    public double Temperature => temperature;

    /// <summary>In Pa.</summary>
    public double Pressure => pressure;

    /// <summary>The phase with the density of the lowest Gibbs energy, or null if no density leads to this pressure.</summary>
    public UniformPhase? MostStable(Composition composition)
    {
        IMixtureAtComposition mixture = equation.At(composition);
        var isotherm = new Isotherm(mixture, temperature);
        return (StableDensityByApproach(mixture, isotherm) ?? isotherm.FindStableDensity(pressure)) is { } density
            ? Create(mixture, density)
            : null;
    }

    /// <summary>
    /// A gas or a liquid of a composition that was not examined before. If only the other one exists, that is returned.
    /// </summary>
    /// <param name="amounts">Amounts of the components. Only their ratio counts.</param>
    /// <param name="side">The wanted phase.</param>
    /// <returns>The phase, or null if no density leads to this pressure.</returns>
    public UniformPhase? Create(ReadOnlySpan<double> amounts, Side side)
    {
        if (CompositionOf(amounts) is not { } composition)
        {
            return null;
        }

        IMixtureAtComposition mixture = equation.At(composition);
        double? density = mixture.SolveForDensities(temperature, pressure) is null
            ? DensityByApproach(mixture, side) ?? ExamineBranches(mixture, side)
            : ExamineBranches(mixture, side);
        return density is { } found ? Create(mixture, found) : null;
    }

    /// <summary>Whether the equation has no liquid of a composition although there must be one.</summary>
    /// <param name="amounts">Amounts of the components. Only their ratio counts.</param>
    public bool LacksLiquid(ReadOnlySpan<double> amounts)
    {
        if (CompositionOf(amounts) is not { } composition)
        {
            return false;
        }

        IMixtureAtComposition mixture = equation.At(composition);
        EquationAtTemperature pressures = mixture.Equation.AtTemperature(temperature);
        DensityApproach liquid = DensityApproach.From(Side.Liquid, mixture, pressures, pressure);
        return liquid.Density is null
            && !(liquid.Ends && GasReaches(liquid.LastPressure))
            && new Isotherm(mixture, temperature).IsLiquidMissingAt(pressure);

        // Then the liquid is not missing. It only begins at a higher pressure than the wanted one, as it does in every fluid.
        bool GasReaches(double higher) =>
            DensityApproach.From(Side.Gas, mixture, pressures, higher).Density is { } gas
            && new Isotherm(mixture, temperature).MostStableOf(gas, liquid: null, higher) is not null;
    }

    /// <summary>A phase that differs little from a known one.</summary>
    /// <param name="previous">The known phase. Its temperature and pressure may differ a little as well.</param>
    /// <param name="amounts">Amounts of the components. Only their ratio counts.</param>
    /// <param name="order">See <see cref="UniformPhase"/>.</param>
    /// <param name="isStrict">See <see cref="Isotherm.DensityNear"/>.</param>
    /// <returns>The phase, or null if there is none that is similar to the known one.</returns>
    public UniformPhase? Follow(
        UniformPhase previous,
        ReadOnlySpan<double> amounts,
        CompositionOrder order = CompositionOrder.First,
        bool isStrict = false)
    {
        // When a phase ceases to exist, the density jumps by more than this.
        const double LargestRatio = 1.25;
        if (CompositionOf(amounts) is not { } composition)
        {
            return null;
        }

        IMixtureAtComposition mixture = equation.At(composition);
        var isotherm = new Isotherm(mixture, temperature);
        double guess = previous.EstimateDensityAt(temperature, pressure, composition);
        double? density = isotherm.DensityNear(pressure, guess, isStrict);
        return density is { } found && found < LargestRatio * guess && guess < LargestRatio * found
            ? Create(mixture, found, order)
            : null;
    }

    /// <summary>
    /// The same as <see cref="Follow"/>. But if the phase ceases to exist, a new search starts on the side on which it was.
    /// </summary>
    public UniformPhase? FollowOrCreate(UniformPhase previous, ReadOnlySpan<double> amounts) =>
        Follow(previous, amounts) ?? Create(amounts, SideOf(previous));

    /// <summary>
    /// Whether the density of a phase is one that means something: that of a gas or of a liquid. A short search can end at
    /// another one.
    /// </summary>
    public bool Confirms(UniformPhase phase)
    {
        const double Rounding = 1e-6;
        (Side likely, Side other) = SideOf(phase) == Side.Gas ? (Side.Gas, Side.Liquid) : (Side.Liquid, Side.Gas);
        EquationAtTemperature pressures = phase.Mixture.Equation.AtTemperature(temperature);
        return IsSame(DensityApproach.From(likely, phase.Mixture, pressures, pressure).Density)
            || IsSame(DensityApproach.From(other, phase.Mixture, pressures, pressure).Density)
            || IsSame(ExamineBranches(phase.Mixture, likely))
            || IsSame(ExamineBranches(phase.Mixture, other));

        bool IsSame(double? density) => density is { } value && Math.Abs(value / phase.Density - 1) < Rounding;
    }

    /// <summary>
    /// The density of the most stable uniform state in mol/m³, or null if the two searches from both ends do not decide it.
    /// </summary>
    private double? StableDensityByApproach(IMixtureAtComposition mixture, Isotherm isotherm)
    {
        if (mixture.SolveForDensities(temperature, pressure) is not null)
        {
            return null;
        }

        DensityApproach liquid = DensityApproach.From(Side.Liquid, mixture, isotherm.Equation, pressure);
        if (!liquid.IsCertain)
        {
            return null;
        }

        DensityApproach gas = DensityApproach.From(Side.Gas, mixture, isotherm.Equation, pressure);
        return gas.IsCertain ? isotherm.MostStableOf(gas.Density, liquid.Density, pressure) : null;
    }

    /// <summary>The density on one side, or on the other one if the wanted side is known to end before the pressure.</summary>
    private double? DensityByApproach(IMixtureAtComposition mixture, Side side)
    {
        EquationAtTemperature pressures = mixture.Equation.AtTemperature(temperature);
        DensityApproach wanted = DensityApproach.From(side, mixture, pressures, pressure);
        return wanted.Ends
            ? DensityApproach.From(side == Side.Gas ? Side.Liquid : Side.Gas, mixture, pressures, pressure).Density
            : wanted.Density;
    }

    private static Side SideOf(UniformPhase phase) =>
        phase.Density > phase.Mixture.DensityBetweenGasAndLiquid ? Side.Liquid : Side.Gas;

    private double? ExamineBranches(IMixtureAtComposition mixture, Side side)
    {
        var isotherm = new Isotherm(mixture, temperature);
        (double? gas, double? liquid) = (isotherm.GasDensityAt(pressure), isotherm.LiquidDensityAt(pressure));
        return side == Side.Gas ? gas ?? liquid : liquid ?? gas;
    }

    private UniformPhase Create(
        IMixtureAtComposition mixture, double density, CompositionOrder order = CompositionOrder.First) =>
        new(mixture, temperature, pressure, density, order);

    /// <summary>Returns null if an iteration has led to amounts that are too large or too small for numbers.</summary>
    private static Composition? CompositionOf(ReadOnlySpan<double> amounts)
    {
        double sum = 0;
        foreach (double amount in amounts)
        {
            sum += amount;
        }

        if (!double.IsFinite(sum) || sum <= 0)
        {
            return null;
        }

        // Divided first: the sum itself can be so small that a part of it would vanish.
        var fractions = new double[amounts.Length];
        for (int i = 0; i < fractions.Length; i++)
        {
            fractions[i] = Math.Max(amounts[i] / sum, SmallestFraction);
        }

        return Composition.FromAmounts(fractions);
    }
}
