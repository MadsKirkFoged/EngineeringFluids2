using CoolPropSharp.Helmholtz;

namespace CoolPropSharp.PureFluids.Flashes;

/// <summary>Decides whether the state that a search ended with is the wanted one.</summary>
/// <remarks>
/// A search that follows slopes from a start may end anywhere: at a density between liquid and vapour, in an unstable fluid, or at
/// the start itself if the slopes vanish there, as they do at the critical point. A thorough search can end at a jump. If the state
/// of a fast search does not pass, the next search has to decide. If that of the last one does not pass, the input is refused.
/// </remarks>
internal sealed class ResultCheck(PureFluidEquations fluid)
{
    /// <summary>
    /// Largest error of a result: of a pressure as a fraction, of an energy as a fraction of its typical size. A search that
    /// converged is much closer.
    /// </summary>
    private const double LargestError = 1e-8;

    /// <summary>
    /// Accuracy of a calculated pressure, as a fraction of rho·R·T. In a cold liquid, whose pressure is the small difference of
    /// large terms, this can be more than <see cref="LargestError"/> times the pressure. It hardly changes the density.
    /// </summary>
    private const double RoundingOfPressure = 1e-12;

    /// <summary>
    /// How far the pressure of a liquid whose temperature was searched may be from the right one, as a fraction of rho·R·T. A
    /// liquid that was found from two energies may be this far below the pressure of the boiling liquid. A change of the enthalpy
    /// by dh changes the pressure by rho·dh, so the rounding of the enthalpy counts. For R22 at 118 K it made a difference of 3e-11.
    /// </summary>
    private const double UncertaintyOfPressure = 1e-10;

    /// <summary>
    /// A density this close to that of a saturated phase, as a fraction, counts as saturated in spite of rounding.
    /// </summary>
    public const double SaturationMargin = 1e-7;

    /// <summary>
    /// Runs a search that others can follow. If one of its helpers fails, for example because the saturation curve has no solution
    /// at a temperature on the way, the search has no result either, and the next one is asked.
    /// </summary>
    public static T? OrNull<T>(Func<T?> search)
        where T : class
    {
        try
        {
            return search();
        }
        catch (FluidPropertyException)
        {
            return null;
        }
    }

    /// <summary>Whether a state has both wanted properties and is a stable fluid that does not boil.</summary>
    public bool Confirms(HomogeneousState state, KnownProperty first, KnownProperty second) =>
        Has(state, first) && Has(state, second) && state.IsStable && IsUniform(state);

    /// <summary>Whether the enthalpy, entropy or internal energy of a result is the wanted one.</summary>
    public bool Has(FlashResult result, KnownProperty energy) =>
        Math.Abs(fluid.ValueIn(result, energy.Property) - energy.Value) <= LargestError * fluid.SizeOf(energy.Property);

    /// <summary>
    /// Whether a fluid has a pressure in Pa, if its temperature was calculated from pressure and density. In a cold liquid the last
    /// digits of the temperature count: for R22 at 116 K and R123 at 166 K they change the pressure by more than
    /// <see cref="RoundingOfPressure"/>.
    /// </summary>
    public bool HasPressure(HomogeneousState state, double pressure) =>
        Math.Abs(state.Pressure - pressure) <= LargestError * pressure + UncertaintyOfPressure * ThermalPressureOf(state);

    /// <summary>
    /// Whether a fluid does not boil at its own temperature. A saturated liquid or vapour counts as uniform.
    /// </summary>
    public bool IsUniform(HomogeneousState state)
    {
        FluidLimits limits = fluid.Limits;
        if (state.Temperature >= Math.Min(limits.CriticalTemperature, limits.HighestSaturationTemperature))
        {
            return true;
        }

        if (state.Temperature < limits.LowestBoilingTemperature)
        {
            return state.Density > fluid.ColdestLiquidDensity * (1 - SaturationMargin)
                && state.Temperature >= fluid.Phases.LowestLiquidTemperature();
        }

        SaturatedPhases phases = fluid.Saturation.AtTemperature(state.Temperature);
        return state.Density < phases.Vapour.Density * (1 + SaturationMargin)
            || (fluid.IsBlend ? IsLiquidBlend(state, phases.Liquid) : IsLiquid(state, phases.Liquid));
    }

    /// <summary>
    /// Whether a liquid that counts as uniform only does so because of <see cref="UncertaintyOfPressure"/>. A mixture with very
    /// little vapour can have the same energies, and then it is the stable state.
    /// </summary>
    public bool MayBoil(FlashResult liquid)
    {
        bool isLiquid = liquid.Density > fluid.Limits.CriticalDensity
            && liquid.Temperature < fluid.Limits.CriticalTemperature
            && liquid.Temperature >= fluid.Limits.LowestBoilingTemperature;
        return isLiquid
            && (liquid.Boiling is not null
                || liquid.Pressure < fluid.Saturation.AtTemperature(liquid.Temperature).Liquid.Pressure);
    }

    /// <summary>
    /// Whether a pure liquid has a lower pressure than the boiling liquid of its temperature, or than that of the triple point if
    /// it is even colder. It can even be negative. Such a liquid is not stable.
    /// </summary>
    public bool IsStretched(HomogeneousState state)
    {
        FluidLimits limits = fluid.Limits;
        if (state.Density < limits.CriticalDensity || state.Temperature >= limits.HighestSaturationTemperature)
        {
            return false;
        }

        double temperature = Math.Max(state.Temperature, limits.LowestBoilingTemperature);
        double boilingPressure = fluid.Saturation.AtTemperature(temperature).Liquid.Pressure;
        return state.Pressure < boilingPressure - UncertaintyOfPressure * ThermalPressureOf(state);
    }

    /// <summary>
    /// A liquid whose pressure is below that of the boiling liquid is superheated, and a mixture with some vapour is the stable
    /// state. Its density is no help, because it hardly depends on the pressure.
    /// </summary>
    private bool IsLiquid(HomogeneousState state, PhasePoint saturated) =>
        state.Density > saturated.Density * (1 - SaturationMargin)
        && state.Pressure >= saturated.Pressure - UncertaintyOfPressure * ThermalPressureOf(state);

    /// <summary>
    /// The bubble curve of a blend does not fit exactly to its equation of state, so only the densities are compared. Next to the
    /// critical point it is higher than the end of the dew curve. A liquid in between has no vapour that could be in equilibrium
    /// with it, so it does not boil, see <see cref="PhaseFinder.CanBoilAt"/>.
    /// </summary>
    private bool IsLiquidBlend(HomogeneousState state, PhasePoint saturated) =>
        state.Density > saturated.Density * (1 - SaturationMargin)
        || (state.Pressure > fluid.Limits.HighestSaturationPressure
            && state.Density > DensitySolver.LowestLiquid * saturated.Density);

    private bool Has(HomogeneousState state, KnownProperty wanted)
    {
        double largestError = wanted.Property switch
        {
            Property.Temperature => 0,
            Property.Pressure => LargestError * wanted.Value + RoundingOfPressure * ThermalPressureOf(state),
            _ => LargestError * fluid.SizeOf(wanted.Property),
        };
        return Math.Abs(state[wanted.Property] - wanted.Value) <= largestError;
    }

    /// <summary>rho·R·T, the pressure of an ideal gas.</summary>
    private double ThermalPressureOf(HomogeneousState state) =>
        state.Density * fluid.Equation.GasConstant * state.Temperature;
}
