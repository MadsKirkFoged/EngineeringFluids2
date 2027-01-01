namespace CoolPropSharp.Mixtures.Aga8;

/// <summary>
/// Tells whether a mixture is a gas. The equations of AGA 8 cannot tell, because they are wrong for liquids. So GERG-2008 is
/// asked, which has the same components.
/// </summary>
/// <remarks>
/// <para>
/// The models of AGA 8 check their own range, which lies within that of GERG-2008. Who turns this off wants no other limit instead.
/// So GERG-2008 is used without limits.
/// </para>
/// <para>
/// A dense fluid is a gas if it is warmer than the critical point, or less dense. Otherwise it is a liquid: it would boil if it
/// was expanded at the same temperature. Some mixtures have several critical points. Then it must be a gas according to each. For
/// others, among them many natural gases, none is found. They are expanded until it is clear whether they boil.
/// </para>
/// <para>
/// The search for the critical points takes about a second for a natural gas, so it is avoided where the answer is clear. The
/// limits for this come from all pairs of the 21 components in 9 compositions, and from the 200 natural gases in the test data of
/// NIST.
/// </para>
/// </remarks>
internal sealed class Aga8GasTest
{
    /// <summary>
    /// A fluid with a smaller part of the reducing density is not a liquid. The lowest critical density was 0.50 of it, for
    /// heptane with 10 % of helium.
    /// </summary>
    private const double LowestReducedDensityOfLiquid = 0.4;

    /// <summary>Critical points with less than this part of the reducing density were below 1.47 reducing temperatures.</summary>
    private const double ReducedDensityOfUsualGas = 0.9;

    /// <summary>A fluid above this multiple of the reducing temperature with less than the density above is a gas.</summary>
    private const double ReducedTemperatureOfUsualGas = 1.6;

    private readonly MixtureModel? _mixture;
    private readonly PureGergModel? _pure;
    private readonly Lazy<CriticalPoint[]> _criticalPoints;

    /// <param name="components">The names of the components.</param>
    /// <param name="composition">Their mole fractions.</param>
    public Aga8GasTest(IReadOnlyList<string> components, Composition composition)
    {
        int[] present = composition.PresentComponents();
        if (present.Length == 1)
        {
            _pure = PureGergModel.Create(
                GergEdition.Gerg2008, components[present[0]], new PureFluidOptions { CheckLimits = false });
        }
        else
        {
            _mixture = GergModel.Create(
                GergEdition.Gerg2008,
                [.. present.Select(i => components[i])],
                Composition.FromAmounts([.. present.Select(i => composition[i])]),
                new MixtureOptions { CheckLimits = false });
        }

        _criticalPoints = new Lazy<CriticalPoint[]>(
            () => [.. _mixture!.FindCriticalPoints().Where(point => point.IsStable)]);
    }

    /// <summary>Returns the density of GERG-2008 in mol/m³ if the mixture is a gas.</summary>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    /// <exception cref="OutOfRangeException">The mixture is liquid or partly liquid.</exception>
    /// <exception cref="SolutionNotFoundException">GERG-2008 cannot tell.</exception>
    public double DensityOfGas(double temperature, double pressure)
    {
        FluidState state = StableStateAt(temperature, pressure);
        string? problem = state.Phase == Phase.TwoPhase ? "consists of liquid and vapour"
            : IsLiquid(state) ? "is a liquid"
            : null;
        if (problem is not null)
        {
            throw new OutOfRangeException(
                $"The equations of AGA 8 are only for gases, but the fluid {problem} at {temperature} K and {pressure} Pa "
                + $"according to GERG-2008. Use GERG-2008 here.");
        }

        return state.MolarDensity;
    }

    /// <summary>The pressure of GERG-2008 in Pa, or NaN if it finds no state.</summary>
    /// <param name="temperature">In K.</param>
    /// <param name="density">In mol/m³.</param>
    public double PressureAt(double temperature, double density)
    {
        try
        {
            return ((FluidModel?)_mixture ?? _pure!)
                .StateAt(Property.Temperature, temperature, Property.MolarDensity, density).Pressure;
        }
        catch (SolutionNotFoundException)
        {
            return double.NaN;
        }
    }

    private FluidState StableStateAt(double temperature, double pressure)
    {
        try
        {
            return ((FluidModel?)_mixture ?? _pure!)
                .StateAt(Property.Temperature, temperature, Property.Pressure, pressure);
        }
        catch (AmbiguousStateException)
        {
            throw new OutOfRangeException(
                $"The equations of AGA 8 are only for gases, but the fluid boils at {temperature} K and {pressure} Pa.");
        }
        catch (SolutionNotFoundException reason)
        {
            throw CannotTell(temperature, pressure, reason);
        }
    }

    private static SolutionNotFoundException CannotTell(double temperature, double pressure, Exception reason) => new(
        $"GERG-2008 cannot tell whether the mixture is a gas at {temperature} K and {pressure} Pa. If it is known to be one, "
        + $"impose {nameof(Phase)}.{nameof(Phase.Gas)}.",
        reason);

    private bool IsLiquid(FluidState state)
    {
        if (_pure is not null)
        {
            return state.Phase is Phase.Liquid or Phase.SupercriticalLiquid
                && state.MolarDensity > _pure.Constant(Property.CriticalMolarDensity);
        }

        double reducedDensity = state.MolarDensity / _mixture!.Constant(Property.ReducingMolarDensity);
        double reducedTemperature = state.Temperature / _mixture.Constant(Property.ReducingTemperature);
        if (reducedDensity < LowestReducedDensityOfLiquid
            || (reducedDensity < ReducedDensityOfUsualGas && reducedTemperature > ReducedTemperatureOfUsualGas))
        {
            return false;
        }

        if (reducedDensity > 1 && reducedTemperature < 1)
        {
            return true;
        }

        return _criticalPoints.Value.Length > 0
            ? _criticalPoints.Value.Any(critical =>
                state.Temperature < critical.Temperature && state.MolarDensity > critical.MolarDensity)
            : BoilsWhenExpanded(state);
    }

    private static bool BoilsWhenExpanded(FluidState state)
    {
        try
        {
            return IsothermalExpansion.LeadsToBoiling(state);
        }
        catch (SolutionNotFoundException reason)
        {
            throw CannotTell(state.Temperature, state.Pressure, reason);
        }
    }
}
