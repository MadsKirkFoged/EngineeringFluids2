using CoolPropSharp.Helmholtz;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.PureFluids.Flashes;

/// <summary>
/// Finds the state for an enthalpy and an entropy.
/// </summary>
/// <remarks>
/// The searches are tried one after the other. The first two are fast and find nearly all states:
/// <list type="number">
/// <item><see cref="SaturationSearch"/> compares a pure fluid with its saturation curve.</item>
/// <item><see cref="UniformSearch"/> finds a single phase from typical states. The original does not check for blends whether such a
/// fluid boils, and returns negative pressures: see 03-17.1 in docs/DIFFERENCES.md.</item>
/// <item><see cref="SearchDensity"/> works in the same way for liquid, gas and boiling fluid.</item>
/// <item><see cref="SearchMixture"/> finds a boiling blend, mostly with the fast <see cref="BlendMixtureSearch"/>, so for a blend it
/// comes before the search by density. Otherwise it follows the saturation curve from its beginning to its end, which takes some
/// milliseconds.</item>
/// <item><see cref="FindUnstable"/> is only asked if nothing else was found.</item>
/// </list>
/// </remarks>
internal sealed class EnthalpyEntropyFlash(PureFluidEquations fluid, DensityEnergyFlash atDensity)
{
    /// <summary>In mol/m³. Much thinner than any real gas.</summary>
    private const double LowestDensity = 1e-30;

    /// <summary>
    /// Largest error of the enthalpy at the end of the search, as a fraction of its typical size. It is strict because
    /// the slope of a boiling fluid relies on the saturation curve, whose fit is poor at extremely low pressures. There
    /// the last step gains little.
    /// </summary>
    private const double Accuracy = 1e-12;

    private readonly ResultCheck _check = new(fluid);
    private readonly UniformSearch _uniform = new(fluid);
    private readonly SaturationSearch _saturation = new(fluid);
    private readonly BlendMixtureSearch _mixtures = new(fluid);

    /// <param name="enthalpy">In J/mol.</param>
    /// <param name="entropy">In J/(mol·K).</param>
    /// <exception cref="OutOfRangeException">No search found a state.</exception>
    public FlashResult Solve(double enthalpy, double entropy)
    {
        FlashResult? Try(Func<double, double, FlashResult?> search) => ResultCheck.OrNull(() => search(enthalpy, entropy));

        FlashResult? found = fluid.IsBlend
            ? Try(_uniform.FindFromTypicalStates) ?? Try(SearchMixture) ?? Try(SearchDensity)
            : Try(_saturation.Find) ?? Try(_uniform.FindFromTypicalStates) ?? Try(SearchDensity);
        if (!fluid.IsBlend && (found is null || IsUnstable(found)))
        {
            // Next to the critical point, a boiling fluid can have the same values as an unstable one.
            found = Try(SearchMixture) ?? found;
        }

        return found ?? Try(FindUnstable) ?? throw NoSuchState(enthalpy, entropy);
    }

    private bool IsUnstable(FlashResult result) => result.Boiling is null && !fluid.UniformStateOf(result).IsStable;

    /// <summary>
    /// Finds the density by the enthalpy, and for each density the temperature by the entropy. Returns null if there is no solution,
    /// or if the search ended at a jump of the enthalpy.
    /// </summary>
    /// <remarks>
    /// When a fluid is compressed without exchange of heat, its enthalpy rises steadily: dh = dp / rho at constant entropy.
    /// </remarks>
    private FlashResult? SearchDensity(double enthalpy, double entropy)
    {
        double lastTemperature = fluid.Limits.CriticalTemperature;
        (RisingRoot Temperature, FlashResult? Result) StateAt(double logarithm)
        {
            // Neighbouring densities have similar temperatures, so the last one is a good start for the next search.
            var found = atDensity.Search(Math.Exp(logarithm), Property.MolarEntropy, entropy, lastTemperature);
            lastTemperature = found.Temperature.X;
            return found;
        }

        // The distance to the wanted enthalpy as a function of ln(rho), and its slope.
        (double Value, double Slope) Difference(double logarithm)
        {
            (RisingRoot temperature, FlashResult? state) = StateAt(logarithm);

            if (state is null)
            {
                // Compression heats the fluid. If it is too cold to have this entropy, the density is too low.
                return (temperature.Position == RootPosition.BelowRange ? double.NegativeInfinity : double.PositiveInfinity, 0);
            }

            return (ValueIn(state, Property.MolarEnthalpy) - enthalpy, SlopeOfEnthalpy(state));
        }

        if (Bracket(Difference) is not var (lower, upper))
        {
            return null;
        }

        RisingRoot root = RisingFunction.FindRoot(
            Difference, lower, upper, start: lower, Accuracy * fluid.SizeOf(Property.MolarEnthalpy));
        FlashResult? found = StateAt(root.X).Result;
        return _uniform.AcceptableOrNull(
            UniformStateNear(found ?? ColdestLiquid, enthalpy, entropy) ?? found, enthalpy, entropy);
    }

    /// <summary>
    /// Finds a fluid that does not boil, but is unstable according to its equation of state. Temperature with density or pressure
    /// leads to such fluids as well. Returns null if there is none.
    /// </summary>
    /// <remarks>
    /// There are two kinds. Next to the critical point of a blend, its curves and its equation do not agree exactly, and the pressure
    /// may fall a little when the fluid is compressed. And the equation of Xiang and Deiters gives cold helium a negative heat
    /// capacity at ordinary pressures. Under extreme pressures other equations do so, too, but there they have no meaning.
    /// </remarks>
    private FlashResult? FindUnstable(double enthalpy, double entropy)
    {
        bool MayExist(HomogeneousState state) =>
            (fluid.IsBlend ? state.IsochoricHeatCapacity > 0 : state.GradientOf(Property.Pressure).Y > 0)
            && state.Pressure > 0
            && state.Pressure <= fluid.Limits.MaximumPressure
            && _check.IsUniform(state);

        (double, double) criticalPoint = (fluid.Limits.CriticalTemperature, fluid.Limits.CriticalDensity);
        return _uniform.TypicalStates
            .Prepend(criticalPoint)
            .Select(start => _uniform.Solve(start, enthalpy, entropy))
            .Select(state => state is not null && MayExist(state) ? fluid.SinglePhase(state, state.Pressure) : null)
            .FirstOrDefault(result => _uniform.AcceptableOrNull(result, enthalpy, entropy) is not null);
    }

    /// <summary>
    /// Finds a mixture of liquid and vapour. For a blend the fast search is tried first. Returns null if there is no mixture. A single
    /// phase next to it is preferred.
    /// </summary>
    private FlashResult? SearchMixture(double enthalpy, double entropy)
    {
        FlashResult? quick = fluid.IsBlend ? ResultCheck.OrNull(() => _mixtures.FindByEntropy(enthalpy, entropy)) : null;
        FlashResult? found = _uniform.AcceptableOrNull(quick, enthalpy, entropy) ?? FollowSaturationCurve(enthalpy, entropy);
        return found is null
            ? null
            : _uniform.AcceptableOrNull(UniformStateNear(found, enthalpy, entropy), enthalpy, entropy) ?? found;
    }

    /// <summary>
    /// Follows the saturation curve from its beginning to its end. Everywhere on it the entropy gives the quality, and the enthalpy
    /// then shows whether the place is right. Returns null if there is no mixture.
    /// </summary>
    private FlashResult? FollowSaturationCurve(double enthalpy, double entropy)
    {
        double QualityOf(SaturatedPhases phases) => fluid.QualityOf(phases, Property.MolarEntropy, entropy);

        // Beside the solution the quality may be below 0 or above 1. With such a quality the enthalpy still changes evenly along the
        // curve. With a limited one it would jump next to the critical point of a blend, and the jumps would hide the solution.
        // It is infinite where liquid and vapour are the same. There every quality leads to the same enthalpy.
        double Difference(SaturatedPhases phases)
        {
            double quality = QualityOf(phases);
            var mixture = new TwoPhaseProperties(fluid.Equation, phases, double.IsFinite(quality) ? quality : 0);
            return mixture[Property.MolarEnthalpy] - enthalpy;
        }

        return fluid.Saturation
            .FindMixtures(Difference)
            .Select(phases => FlashResult.TwoPhase(fluid.Equation, phases, QualityOf(phases)))
            .FirstOrDefault(mixture => _uniform.AcceptableOrNull(mixture, enthalpy, entropy) is not null);
    }

    private FlashResult ColdestLiquid => fluid.SinglePhase(
        fluid.Limits.TripleTemperature, fluid.Limits.TriplePressure, fluid.ColdestLiquidDensity);

    /// <summary>
    /// Looks for a single phase with the given values, starting from an approximate result. Returns null if the fluid
    /// boils.
    /// </summary>
    /// <remarks>
    /// It is needed in two cases. In a cold liquid, a few bubbles change the density much more than enthalpy and
    /// entropy, whose rounding errors alone can make the difference between a pure liquid and a foam. And bubble and
    /// dew curves of a blend do not fit exactly to its equation of state, so a compressed liquid can have the same
    /// enthalpy and entropy as a liquid with a few bubbles. Then the single phase is preferred, as in the original.
    /// </remarks>
    private FlashResult? UniformStateNear(FlashResult found, double enthalpy, double entropy)
    {
        if (found.Boiling is not { } boiling)
        {
            return _uniform.FindNear((found.Temperature, found.Density), enthalpy, entropy);
        }

        if (!fluid.IsBlend && boiling.Quality is > SaturationSearch.AlmostUniform and < 1 - SaturationSearch.AlmostUniform)
        {
            return null;
        }

        PhasePoint phase = boiling.Quality < 0.5 ? boiling.Phases.Liquid : boiling.Phases.Vapour;
        return _uniform.FindNear((phase.Temperature, phase.Density), enthalpy, entropy);
    }

    /// <summary>
    /// Walks from the critical density in the direction of the solution. This never visits densities much higher than
    /// needed, where the equation of state may have no meaning. Returns null at the end of the way.
    /// </summary>
    private (double Lower, double Upper)? Bracket(Func<double, (double Value, double Slope)> difference)
    {
        double start = Math.Log(fluid.Limits.CriticalDensity);
        bool goesUp = difference(start).Value < 0;
        double step = goesUp ? 0.1 : -1;
        double end = Math.Log(goesUp ? fluid.Limits.SearchDensity : LowestDensity);

        for (double x = start; goesUp ? x < end : x > end; x += step)
        {
            // A cubic equation has no pressure beyond the highest density.
            double next = goesUp ? Math.Min(x + step, end) : x + step;
            if (difference(next).Value < 0 != goesUp)
            {
                return goesUp ? (x, next) : (next, x);
            }
        }

        return null;
    }

    private OutOfRangeException NoSuchState(double enthalpy, double entropy) => new(
        $"No stable state of the fluid was found that has an enthalpy of {enthalpy} J/mol "
        + $"together with an entropy of {entropy} J/(mol·K). The search ends at {_uniform.HighestTemperature:G6} K.");

    private double ValueIn(FlashResult state, Property property) => fluid.ValueIn(state, property);

    /// <summary>dh / d ln(rho) at constant entropy.</summary>
    private double SlopeOfEnthalpy(FlashResult state)
    {
        const Property H = Property.MolarEnthalpy;
        const Property Rho = Property.MolarDensity;
        const Property S = Property.MolarEntropy;
        return state.Density * (state.Boiling is { } boiling
            ? boiling.SlopeForSearch(H, Rho, S)
            : fluid.UniformStateOf(state).PartialDerivative(H, Rho, S));
    }
}
