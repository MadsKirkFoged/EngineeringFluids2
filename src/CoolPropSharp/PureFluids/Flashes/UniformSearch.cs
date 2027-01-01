using CoolPropSharp.Helmholtz;

namespace CoolPropSharp.PureFluids.Flashes;

/// <summary>Finds a single phase with an enthalpy and an entropy by Newton's method for temperature and density.</summary>
/// <remarks>
/// This is many times faster than <see cref="EnthalpyEntropyFlash"/> without it, but it needs a start close to the solution, and
/// it finds no boiling fluid. <see cref="ResultCheck"/> decides about each result.
/// </remarks>
internal sealed class UniformSearch(PureFluidEquations fluid)
{
    /// <summary>
    /// How far a result may exceed the highest temperature of the equation, as a factor. It is that of the original.
    /// </summary>
    private const double TemperatureMargin = 1.01;

    /// <summary>Density of a thin gas, as a fraction of the critical one.</summary>
    private const double ThinGas = 0.01;

    private readonly ResultCheck _check = new(fluid);

    private readonly double _enthalpyOfThinGas =
        fluid.Equation.At(fluid.Limits.CriticalTemperature, ThinGas * fluid.Limits.CriticalDensity).Enthalpy;

    /// <summary>In K. A hotter state is not accepted.</summary>
    public double HighestTemperature => TemperatureMargin * fluid.Limits.MaximumTemperature;

    /// <summary>
    /// Temperatures in K and densities in mol/m³ of a typical liquid, a fluid above its critical point and a thin gas.
    /// </summary>
    public IReadOnlyList<(double Temperature, double Density)> TypicalStates { get; } =
    [
        (0.8 * fluid.Limits.CriticalTemperature, 2.3 * fluid.Limits.CriticalDensity),
        (1.2 * fluid.Limits.CriticalTemperature, fluid.Limits.CriticalDensity),
        (fluid.Limits.CriticalTemperature, ThinGas * fluid.Limits.CriticalDensity),
    ];

    /// <summary>
    /// Finds most single phases from one of the <see cref="TypicalStates"/> or from one that is much hotter or colder. Returns null
    /// for the others and for a boiling fluid.
    /// </summary>
    /// <param name="enthalpy">In J/mol.</param>
    /// <param name="entropy">In J/(mol·K).</param>
    public FlashResult? FindFromTypicalStates(double enthalpy, double entropy)
    {
        FlashResult? From((double Temperature, double Density) start) =>
            AcceptableOrNull(FindNear(start, enthalpy, entropy), enthalpy, entropy);

        foreach ((double Temperature, double Density) start in TypicalStates)
        {
            if (From(start) is { } result)
            {
                return result;
            }
        }

        // The entropy rises with the logarithm of the temperature. So a step from a cold gas to a much hotter one leads far astray,
        // but a step in the other direction does not.
        if (enthalpy > _enthalpyOfThinGas)
        {
            return From((fluid.Limits.MaximumTemperature, ThinGas * fluid.Limits.CriticalDensity));
        }

        // A cold liquid of a pure fluid is found from its saturation curve.
        return fluid.IsBlend ? From((fluid.Limits.TripleTemperature, fluid.ColdestLiquidDensity)) : null;
    }

    /// <summary>
    /// Returns null if Newton's method does not converge, or if a fluid in the state that it finds boils or is unstable.
    /// </summary>
    /// <param name="start">The temperature in K and the density in mol/m³ from which the search starts.</param>
    /// <param name="enthalpy">In J/mol.</param>
    /// <param name="entropy">In J/(mol·K).</param>
    public FlashResult? FindNear((double Temperature, double Density) start, double enthalpy, double entropy)
    {
        if (Solve(start, enthalpy, entropy) is not { } state
            || !_check.Confirms(
                state,
                new KnownProperty(Property.MolarEnthalpy, enthalpy),
                new KnownProperty(Property.MolarEntropy, entropy)))
        {
            return null;
        }

        return state.Pressure > 0
            ? fluid.SinglePhase(state, state.Pressure)
            : SaturatedLiquidAt(state.Temperature, state.Density);
    }

    /// <summary>
    /// The solution of Newton's method for temperature and density, not checked yet. Returns null when it does not converge.
    /// </summary>
    /// <inheritdoc cref="FindNear"/>
    public HomogeneousState? Solve((double Temperature, double Density) start, double enthalpy, double entropy)
    {
        const int MaximumSteps = 20;
        (double temperature, double density) = start;
        bool isFound = false;
        for (int i = 0; i < MaximumSteps && temperature > 0 && density > 0; i++)
        {
            HomogeneousState state = fluid.Equation.At(temperature, density);
            if (isFound)
            {
                return state;
            }

            Gradient h = state.GradientOf(Property.MolarEnthalpy);
            Gradient s = state.GradientOf(Property.MolarEntropy);
            double enthalpyError = state.Enthalpy - enthalpy;
            double entropyError = state.Entropy - entropy;

            // One more step makes the result as exact as possible.
            isFound = Math.Abs(enthalpyError) < fluid.ToleranceOf(Property.MolarEnthalpy)
                && Math.Abs(entropyError) < fluid.ToleranceOf(Property.MolarEntropy);
            double determinant = h.X * s.Y - h.Y * s.X;
            temperature -= (enthalpyError * s.Y - entropyError * h.Y) / determinant;

            // The entropy of a gas is proportional to ln(rho), so this converges faster than a step in rho.
            density *= Math.Exp((enthalpyError * s.X - entropyError * h.X) / determinant / density);
        }

        return null;
    }

    /// <summary>
    /// Returns a result, of one or two phases, only if it really has the given values. Values far out of reach lead to densities at
    /// which the equation has no meaning.
    /// </summary>
    public FlashResult? AcceptableOrNull(FlashResult? result, double enthalpy, double entropy)
    {
        bool isAcceptable = result is not null
            && _check.Has(result, new KnownProperty(Property.MolarEnthalpy, enthalpy))
            && _check.Has(result, new KnownProperty(Property.MolarEntropy, entropy))
            && result.Temperature <= HighestTemperature
            && result.Pressure <= fluid.Limits.SearchPressure;
        return isAcceptable ? result : null;
    }

    /// <summary>
    /// The pressure of a cold liquid is the small difference of large terms. Next to saturation, rounding can make it
    /// negative, and the saturation curve gives a better value. Returns null when the density is not that of the
    /// saturated liquid.
    /// </summary>
    private FlashResult? SaturatedLiquidAt(double temperature, double density)
    {
        if (!fluid.Saturation.Covers(temperature))
        {
            return null;
        }

        SaturatedPhases phases = fluid.Saturation.AtTemperature(temperature);
        return Math.Abs(density / phases.Liquid.Density - 1) <= ResultCheck.SaturationMargin
            ? FlashResult.TwoPhase(fluid.Equation, phases, 0)
            : null;
    }
}
