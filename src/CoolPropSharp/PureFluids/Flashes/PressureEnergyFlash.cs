using CoolPropSharp.Helmholtz;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.PureFluids.Flashes;

/// <summary>
/// Finds the state for a pressure and enthalpy, entropy or internal energy.
/// </summary>
/// <remarks>
/// At constant pressure all three rise with temperature. So there is one solution, and the values of the saturated
/// phases show in which phase it is.
/// </remarks>
internal sealed class PressureEnergyFlash(PureFluidEquations fluid)
{
    /// <summary>A quality this little outside of the range from 0 to 1 is taken for rounding.</summary>
    private const double QualityMargin = 1e-9;

    /// <summary>
    /// Largest error of a result of <see cref="SearchThoroughly"/>, as a fraction of the typical size of the property.
    /// </summary>
    private const double LargestError = 1e-6;

    /// <summary>Accuracy of a pressure that is calculated from the density of a dense fluid.</summary>
    private const double RoundingOfPressure = 1e-14;

    /// <summary>Temperature of a thin fluid above the critical pressure, as a multiple of the critical one.</summary>
    private const double ThinTemperature = 1.15;

    /// <summary>Temperature of a dense fluid at about the critical pressure or above it, as a multiple of the critical one.</summary>
    private const double DenseTemperature = 0.9;

    /// <summary>Temperatures whose relative distance is smaller than this are neighbours in double precision.</summary>
    private const double RoundingOfTemperature = 1e-15;

    private readonly EquationOfState _equation = fluid.Equation;
    private readonly FluidLimits _limits = fluid.Limits;
    private readonly ResultCheck _check = new(fluid);

    /// <param name="pressure">In Pa.</param>
    /// <param name="property">Molar enthalpy, entropy or internal energy.</param>
    /// <param name="value">Its value.</param>
    public FlashResult Solve(double pressure, Property property, double value)
    {
        if (fluid.Phases.IsBelowTriplePoint(pressure))
        {
            return Search(pressure, property, value, _limits.TripleTemperature, _limits.SearchTemperature, Phase.Gas);
        }

        if (!fluid.Phases.CanBoilAt(pressure))
        {
            return Search(pressure, property, value, lowest: null, _limits.SearchTemperature, Phase.Supercritical);
        }

        SaturatedPhases phases = fluid.Saturation.AtPressure(pressure);
        var saturated = new TwoPhaseProperties(_equation, phases, quality: 0);
        double quality = fluid.QualityOf(saturated, property, value);
        return quality switch
        {
            < -QualityMargin when !fluid.Phases.IsWarmEnoughForLiquid(phases.Liquid.Temperature, pressure) =>
                throw new OutOfRangeException(
                    $"At {pressure} Pa the fluid is solid up to {fluid.Phases.LowestLiquidTemperature(pressure)} K, so there is no "
                    + $"liquid with the value {value} of {property}."),
            < -QualityMargin => Search(
                pressure, property, value, lowest: null, phases.Liquid.Temperature, Phase.Liquid, saturated.Liquid),
            > 1 + QualityMargin => Search(
                pressure, property, value, phases.Vapour.Temperature, _limits.SearchTemperature, Phase.Gas, saturated.Vapour),
            <= 0 => FlashResult.TwoPhase(saturated),
            _ => FlashResult.TwoPhase(new TwoPhaseProperties(saturated, Math.Min(quality, 1))),
        };
    }

    /// <param name="pressure">In Pa.</param>
    /// <param name="property">Molar enthalpy, entropy or internal energy.</param>
    /// <param name="value">Its value.</param>
    /// <param name="lowest">
    /// The lowest possible temperature in K, or null if it is that of the melting line. The fast searches hardly ever need to know it.
    /// </param>
    /// <param name="highest">The highest possible temperature in K.</param>
    /// <param name="phase">Gas, liquid or supercritical.</param>
    /// <param name="saturated">The state in which the phase boils or condenses at this pressure, if there is one.</param>
    private FlashResult Search(
        double pressure,
        Property property,
        double value,
        double? lowest,
        double highest,
        Phase phase,
        HomogeneousState? saturated = null)
    {
        HomogeneousState? quick = ResultCheck.OrNull(() => phase == Phase.Supercritical
            ? SearchFromSupercriticalStates(pressure, property, value, lowest, highest)
            : SearchFromSaturation(pressure, property, value, lowest, highest, phase, saturated));
        if (quick is not null)
        {
            return fluid.SinglePhase(quick, pressure);
        }

        double coldest = lowest ?? fluid.Phases.LowestLiquidTemperature(pressure);
        if (coldest > highest)
        {
            throw new OutOfRangeException(
                $"At {pressure} Pa the fluid is solid up to {coldest} K. This is above {highest} K, the highest temperature for "
                + $"which the equation of state can be used.");
        }

        try
        {
            return SearchThoroughly(pressure, property, value, coldest, highest, phase, saturated);
        }
        catch (SolutionNotFoundException) when (saturated is not null)
        {
            // Next to the critical point the saturated state is not exact, and the property jumps where the search leaves it.
            return (fluid.IsBlend ? SearchByDensity(pressure, property, value) : null)
                ?? SearchThoroughly(pressure, property, value, coldest, highest, phase, saturated: null);
        }
    }

    /// <summary>
    /// Searches the temperature, and for each temperature the density. This is reliable, but takes several times as long.
    /// </summary>
    /// <inheritdoc cref="Search"/>
    /// <exception cref="OutOfRangeException">The temperature would be outside of the range.</exception>
    /// <exception cref="SolutionNotFoundException">
    /// The property jumps over the wanted value at some temperature, or no density was found on the way.
    /// </exception>
    private FlashResult SearchThoroughly(
        double pressure,
        Property property,
        double value,
        double lowest,
        double highest,
        Phase phase,
        HomogeneousState? saturated)
    {
        HomogeneousState? last = saturated;
        HomogeneousState StateAt(double temperature)
        {
            // At the critical point no search for the density would succeed, but there the saturated state is known.
            last = temperature == saturated?.Temperature ? saturated : StateNear(last, temperature, pressure, phase);
            return last;
        }

        (double Value, double Slope) Difference(double temperature)
        {
            HomogeneousState state = StateAt(temperature);
            return (state[property] - value, SlopeAtConstantPressure(state, property));
        }

        double start = phase switch
        {
            Phase.Liquid => highest,
            Phase.Gas => lowest,
            _ => Math.Clamp(_limits.CriticalTemperature, lowest, highest),
        };
        double tolerance = fluid.ToleranceOf(property);
        RisingRoot root = RisingFunction.FindRoot(Difference, lowest, highest, start, tolerance);
        if (root.Position != RootPosition.InRange)
        {
            throw OutOfRange(pressure, property, value, root.Position, root.X);
        }

        // The search only watches the sign of the difference. It also ends where the property jumps over the wanted
        // value, because another density was found at one temperature than at the next. That is not a solution.
        HomogeneousState found = StateAt(root.X);
        return Math.Abs(found[property] - value) <= LargestError * fluid.SizeOf(property)
            ? fluid.SinglePhase(found, pressure)
            : (phase == Phase.Supercritical ? SearchByDensity(pressure, property, value) : null)
                ?? throw new SolutionNotFoundException(
                    $"No state at {pressure} Pa with the value {value} of {property} was found near {root.X} K.");
    }

    /// <summary>The state at a temperature, if the last one that was calculated at the same pressure is known.</summary>
    private HomogeneousState StateNear(HomogeneousState? last, double temperature, double pressure, Phase phase)
    {
        EquationAtTemperature isotherm = _equation.AtTemperature(temperature);

        // Above the critical pressure the density changes so much with temperature that the last one is no help. Below it, starting
        // from the last one saves most of the work.
        double density = phase == Phase.Supercritical
            ? fluid.Densities.SolveStable(isotherm, pressure, SupercriticalPhaseAt(temperature))
            : fluid.Densities.SolveStable(isotherm, pressure, phase, last?.Density);
        return isotherm.StateAt(density);
    }

    /// <summary>
    /// The change of a property with temperature at constant pressure, or NaN where it is too steep to be of any use. The search
    /// then takes the middle of its interval.
    /// </summary>
    /// <remarks>
    /// At the critical point the slope is infinite, and saturated states next to it are the first ones that are tried. A step
    /// along such a slope would be shorter than the distance to the next number, even if the property is wrong by more than
    /// <see cref="LargestError"/>. The search would take the start for the solution.
    /// </remarks>
    private double SlopeAtConstantPressure(HomogeneousState state, Property property)
    {
        if (!(state.GradientOf(Property.Pressure).Y > 0))
        {
            return double.NaN;
        }

        double slope = state.PartialDerivative(property, Property.Temperature, Property.Pressure);
        double steepest = LargestError * fluid.SizeOf(property) / (RoundingOfTemperature * state.Temperature);
        return slope < steepest ? slope : double.NaN;
    }

    /// <summary>
    /// The joint search for a liquid or a gas. It starts from the saturated state, but next to the critical pressure the properties
    /// change too fast there. A liquid is then found from a colder one. Returns null where the slower search has to decide.
    /// </summary>
    /// <inheritdoc cref="Search"/>
    private HomogeneousState? SearchFromSaturation(
        double pressure,
        Property property,
        double value,
        double? lowest,
        double highest,
        Phase phase,
        HomogeneousState? saturated)
    {
        const double NearlyCriticalPressure = 0.9; // as a fraction of the critical one
        if (saturated is null)
        {
            return null;
        }

        HomogeneousState? colder = phase == Phase.Liquid && pressure > NearlyCriticalPressure * _limits.CriticalPressure
            ? StartAt(DenseTemperature * _limits.CriticalTemperature, pressure, lowest, highest)
            : null;
        return (colder is null ? null : From(colder)) ?? From(saturated);

        HomogeneousState? From(HomogeneousState start) =>
            JointSearch.Find(_equation, start, pressure, property, value) is { } state
            && BelongsTo(phase, state, saturated)
            && IsWarmEnough(state.Temperature, pressure, lowest)
            && state.Temperature <= highest
            && Confirms(state, pressure, property, value) ? state : null;
    }

    /// <summary>Whether a temperature is not below the lowest possible one. See <see cref="Search"/> for the parameters.</summary>
    private bool IsWarmEnough(double temperature, double pressure, double? lowest) =>
        lowest is { } limit ? temperature >= limit : fluid.Phases.IsWarmEnoughForLiquid(temperature, pressure);

    /// <summary>
    /// The joint search for a pressure above the critical one. Around the critical temperature the properties change too fast for
    /// long steps, so it does not start there, but from a thin fluid, or from a dense one if the wanted value is smaller than that
    /// of the thin fluid.
    /// </summary>
    /// <returns>The state, or null where the slower search has to decide.</returns>
    private HomogeneousState? SearchFromSupercriticalStates(
        double pressure, Property property, double value, double? lowest, double highest)
    {
        if (fluid.IsBlend)
        {
            return null; // See SearchByDensity.
        }

        HomogeneousState? thin = StartAt(ThinTemperature * _limits.CriticalTemperature, pressure, lowest, highest);
        HomogeneousState? start = thin is not null && value < thin[property]
            ? StartAt(DenseTemperature * _limits.CriticalTemperature, pressure, lowest, highest)
            : thin;
        return start is not null
            && JointSearch.Find(_equation, start, pressure, property, value) is { } state
            && IsWarmEnough(state.Temperature, pressure, lowest)
            && state.Temperature <= highest
            && fluid.Densities.IsOrdinaryAboveCriticalPressure(state)
            && Confirms(state, pressure, property, value) ? state : null;
    }

    /// <summary>A state from which a joint search can start, or null outside of the range.</summary>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa. It must be higher than that at which the fluid boils at this temperature.</param>
    /// <param name="lowest">See <see cref="Search"/>.</param>
    /// <param name="highest">See <see cref="Search"/>.</param>
    private HomogeneousState? StartAt(double temperature, double pressure, double? lowest, double highest)
    {
        if (!IsWarmEnough(temperature, pressure, lowest) || temperature > highest)
        {
            return null;
        }

        EquationAtTemperature isotherm = _equation.AtTemperature(temperature);
        return fluid.Densities.TrySolve(isotherm, pressure, SupercriticalPhaseAt(temperature)) is { } density
            ? isotherm.StateAt(density)
            : null;
    }

    private bool Confirms(HomogeneousState state, double pressure, Property property, double value) =>
        _check.Confirms(state, new KnownProperty(Property.Pressure, pressure), new KnownProperty(property, value));

    /// <summary>
    /// Whether a state can be the liquid or the gas of the pressure at which another state is saturated. At constant pressure a
    /// fluid expands when it is heated, so a liquid is denser than when it boils, and a gas is thinner than when it condenses.
    /// Cold water, whose density has a maximum, is left to the other method.
    /// </summary>
    /// <remarks>
    /// The sign of the curvature excludes a density on the wrong branch of an isotherm. Above the critical temperature there is only
    /// one branch, and there the pressure of a very hot gas rises faster than its density.
    /// </remarks>
    private bool BelongsTo(Phase phase, HomogeneousState state, HomogeneousState saturated)
    {
        // Pressures below the critical one compress no liquid much. Denser solutions are without a meaning.
        const double Compression = 1.01;
        double curvature = state.SecondDensityDerivativeOf(Property.Pressure);
        return phase == Phase.Liquid
            ? state.Density >= saturated.Density
                && state.Density <= Compression * fluid.ColdestLiquidDensity
                && curvature >= 0
            : state.Density <= saturated.Density && (curvature <= 0 || state.Temperature > _limits.CriticalTemperature);
    }

    /// <summary>
    /// Finds a fluid of about the critical density. Critical point and curves of a blend are fitted numbers, and its equation does
    /// not agree with them exactly. That of SES36, for example, still tells a dense from a thin fluid a little above the critical
    /// pressure. Then the density jumps at one temperature, and the search by temperature cannot reach the densities in between.
    /// But the temperature is a continuous function of the density.
    /// </summary>
    /// <param name="pressure">In Pa.</param>
    /// <param name="property">Molar enthalpy, entropy or internal energy.</param>
    /// <param name="value">Its value.</param>
    /// <returns>
    /// The state, or null if there is none, or if the fluid would be unstable or boil. A pure fluid is only searched like this above
    /// its critical pressure, where it cannot boil.
    /// </returns>
    private FlashResult? SearchByDensity(double pressure, Property property, double value)
    {
        // Farther away from the critical density no blend has such jumps.
        const double Range = 1.5;
        RootResult root = BracketedRoot.Brent(
            density => StateAt(density)[property] - value, _limits.CriticalDensity / Range, _limits.CriticalDensity * Range);
        return root.Found && StateAt(root.Root) is { IsStable: true } state && (!fluid.IsBlend || _check.IsUniform(state))
            ? fluid.SinglePhase(state, pressure)
            : null;

        HomogeneousState StateAt(double density)
        {
            RootResult temperature = RootNearGuess.Newton(
                temperature =>
                {
                    HomogeneousState state = _equation.At(temperature, density);
                    return (state.Pressure / pressure - 1, state.GradientOf(Property.Pressure).X / pressure);
                },
                _limits.CriticalTemperature,
                RoundingOfPressure);
            return _equation.At(temperature.Found ? temperature.Root : double.NaN, density);
        }
    }

    private Phase SupercriticalPhaseAt(double temperature) =>
        temperature > _limits.CriticalTemperature ? Phase.Supercritical : Phase.SupercriticalLiquid;

    private static OutOfRangeException OutOfRange(
        double pressure, Property property, double value, RootPosition position, double limit)
    {
        (string size, string side) = position == RootPosition.BelowRange ? ("small", "below") : ("large", "above");
        return new OutOfRangeException(
            $"The value {value} of {property} at {pressure} Pa is too {size}. It belongs to a temperature {side} {limit} K, "
            + $"the limit of the equation of state.");
    }
}
