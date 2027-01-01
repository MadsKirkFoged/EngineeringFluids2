using CoolPropSharp.Helmholtz;
using CoolPropSharp.Numerics;
using CoolPropSharp.PureFluids.Equilibrium;

namespace CoolPropSharp.PureFluids.Flashes;

/// <summary>Finds the state for a temperature and density, enthalpy, entropy or internal energy.</summary>
internal sealed class TemperatureFlash(PureFluidEquations fluid)
{
    /// <summary>
    /// From this fraction of the critical temperature on, the saturated densities are not exact enough to tell a liquid or gas from
    /// a boiling fluid. They should differ by 0.4 % here, but closer to the critical point the curves of some fluids are wrong by
    /// 0.01 %, or have a single density for both phases.
    /// </summary>
    private const double AlmostCritical = 1 - 1e-6;

    /// <summary>
    /// The same for a blend. Its curves do not fit exactly to its equation of state. So in the last part there are fluids that do
    /// not boil according to the curves, but are neither a liquid nor a gas.
    /// </summary>
    private const double AlmostCriticalBlend = 1 - 1e-3;

    /// <summary>Largest error of the property in a result, as a fraction of its typical size.</summary>
    private const double LargestError = 1e-6;

    private readonly EquationOfState _equation = fluid.Equation;
    private readonly FluidLimits _limits = fluid.Limits;
    private readonly ResultCheck _check = new(fluid);
    private readonly IsothermSearch _search = new(fluid);

    /// <param name="temperature">In K.</param>
    /// <param name="density">In mol/m³.</param>
    /// <param name="imposedPhase">The phase if it is known; it is not checked then.</param>
    public FlashResult SolveWithDensity(double temperature, double density, Phase? imposedPhase = null)
    {
        ThrowIfImpossible(imposedPhase, temperature);
        if (imposedPhase == Phase.TwoPhase)
        {
            return ImposedTwoPhaseWithDensity(temperature, density);
        }

        if (imposedPhase is null && temperature < _limits.CriticalTemperature)
        {
            if (!fluid.Saturation.Covers(temperature))
            {
                return BelowSaturationCurve(_equation.AtTemperature(temperature), density);
            }

            SaturatedPhases phases = fluid.Saturation.AtTemperature(temperature);
            if (density < phases.Liquid.Density && density > phases.Vapour.Density
                && BoilingWithDensity(phases, temperature, density) is { } mixture)
            {
                // The state is not changed by the search for the quality of a blend, so the density remains exact.
                return mixture with { Density = density };
            }

            // Both phases have this temperature, so a blend has the equation at this temperature already.
            return SinglePhase(phases.Liquid.Isotherm ?? _equation.AtTemperature(temperature), density, imposedPhase);
        }

        return SinglePhase(_equation.AtTemperature(temperature), density, imposedPhase);
    }

    // A lambda that uses the parameters of its method costs an allocation in every call, even if it is never reached. So these
    // have methods of their own: most fluids do not boil.
    private FlashResult? BoilingWithDensity(SaturatedPhases ofTemperature, double temperature, double density) => fluid.IsBlend
        ? BoilingBlendWithDensity(temperature, density)
        : FlashResult.TwoPhase(_equation, ofTemperature, ofTemperature.QualityAtDensity(density));

    private FlashResult? BoilingBlendWithDensity(double temperature, double density) =>
        fluid.Saturation.TwoPhaseAtTemperature(temperature, phases => phases.QualityAtDensity(density));

    private FlashResult ImposedTwoPhaseWithDensity(double temperature, double density) =>
        ImposedTwoPhase(temperature, phases => phases.QualityAtDensity(density));

    /// <param name="temperature">In K.</param>
    /// <param name="property">Molar enthalpy, entropy or internal energy.</param>
    /// <param name="value">Its value.</param>
    /// <param name="imposedPhase">The phase if it is known; it is not checked then.</param>
    public FlashResult SolveWithEnergy(
        double temperature, Property property, double value, Phase? imposedPhase = null)
    {
        ThrowIfImpossible(imposedPhase, temperature);
        if (imposedPhase == Phase.TwoPhase)
        {
            return ImposedTwoPhase(temperature, phases => fluid.QualityOf(phases, property, value));
        }

        EquationAtTemperature isotherm = _equation.AtTemperature(temperature);
        double almostCritical = (fluid.IsBlend ? AlmostCriticalBlend : AlmostCritical) * _limits.CriticalTemperature;
        return temperature switch
        {
            _ when temperature >= _limits.CriticalTemperature =>
                SinglePhase(isotherm, DensityOfSupercriticalFluid(isotherm, property, value), imposedPhase),
            _ when temperature >= almostCritical && imposedPhase is null => SolveAlmostCritical(isotherm, property, value),
            _ => SolveBelowCritical(isotherm, property, value, imposedPhase),
        };
    }

    /// <summary>
    /// A pure fluid that does not boil is searched like a supercritical one. Otherwise a tiny error of the saturated density would
    /// lead to the second solution of the enthalpy, a liquid under an extreme pressure. A blend is only searched like that if
    /// nothing else was found, because its curves do not fit exactly to its equation.
    /// </summary>
    private FlashResult SolveAlmostCritical(EquationAtTemperature isotherm, Property property, double value)
    {
        FlashResult? result = ResultCheck.OrNull(
            () => SolveBelowCritical(isotherm, property, value, imposedPhase: null));
        if (result is not null && (fluid.IsBlend || result.Boiling is not null))
        {
            return result;
        }

        double density = DensityOfSupercriticalFluid(isotherm, property, value);
        return !fluid.IsBlend || isotherm.StateAt(density).IsStable
            ? SinglePhase(isotherm, density, imposedPhase: null)
            : throw new OutOfRangeException(
                $"At {isotherm.Temperature} K only an unstable fluid has the value {value} of {property}.");
    }

    private FlashResult SolveBelowCritical(
        EquationAtTemperature isotherm, Property property, double value, Phase? imposedPhase)
    {
        double temperature = isotherm.Temperature;
        double QualityIn(SaturatedPhases phases) => fluid.QualityOf(phases, property, value);

        SaturatedPhases phases = NearestSaturation(temperature);
        var saturated = new TwoPhaseProperties(_equation, phases, quality: 0, isotherm);
        double quality = fluid.QualityOf(saturated, property, value);
        return (imposedPhase, quality) switch
        {
            (Phase.Liquid or Phase.SupercriticalLiquid, _) or (null, < 0) => SinglePhase(
                isotherm, DensityOfLiquid(isotherm, property, value, saturated.Liquid), imposedPhase),
            (Phase.Gas, _) or (null, > 1) => SinglePhase(
                isotherm,
                DensityOfGas(isotherm, property, value, saturated.Vapour, isImposed: imposedPhase is not null),
                imposedPhase),

            // Liquid and vapour of a blend have different temperatures. And if the saturation curve does not reach the wanted
            // temperature, these phases have another one, so no mixture of them is the answer. The curve refuses it then.
            _ when fluid.IsBlend || phases.Liquid.Temperature != temperature =>
                fluid.Saturation.TwoPhaseAtTemperature(temperature, QualityIn)
                    ?? UniformBlend(isotherm, property, value, saturated),
            _ => FlashResult.TwoPhase(new TwoPhaseProperties(saturated, quality)),
        };
    }

    /// <summary>
    /// Next to the critical point some blends neither boil nor are denser than the boiling liquid, see
    /// <see cref="BlendSaturation.TwoPhaseAtTemperature"/>. On the way from the saturated vapour to the boiling liquid the energies
    /// fall steadily.
    /// </summary>
    private FlashResult UniformBlend(
        EquationAtTemperature isotherm, Property property, double value, TwoPhaseProperties saturated)
    {
        RootResult result = IsothermSearch.Bracketed(
            isotherm, property, value, saturated.Vapour.Density, saturated.Liquid.Density);
        return SinglePhase(isotherm, Require(result, isotherm.Temperature, property, value), imposedPhase: null);
    }

    private FlashResult SinglePhase(EquationAtTemperature isotherm, double density, Phase? imposedPhase)
    {
        HomogeneousState state = isotherm.StateAt(density);
        return fluid.SinglePhase(state, state.Pressure, imposedPhase);
    }

    /// <summary>
    /// The saturated phases at a temperature, or at the lowest temperature of the saturation curve when it does not
    /// reach so far. They tell liquid and gas apart and give a first guess for the density.
    /// </summary>
    private SaturatedPhases NearestSaturation(double temperature) => fluid.Saturation.AtTemperature(
        fluid.Saturation.Covers(temperature)
            ? temperature
            : Math.Max(temperature, _limits.LowestBoilingTemperature));

    /// <summary>
    /// The phases that only exist above the critical temperature cannot be imposed below it.
    /// </summary>
    private void ThrowIfImpossible(Phase? imposedPhase, double temperature)
    {
        bool isPossible = imposedPhase
            is null or Phase.Liquid or Phase.SupercriticalLiquid or Phase.Gas or Phase.TwoPhase;
        if (!isPossible && temperature < _limits.CriticalTemperature)
        {
            throw new UnsupportedInputException(
                $"The phase {imposedPhase} cannot be imposed at {temperature} K, below the critical temperature of "
                + $"{_limits.CriticalTemperature} K.");
        }
    }

    private FlashResult ImposedTwoPhase(double temperature, Func<SaturatedPhases, double> qualityIn)
    {
        double quality = qualityIn(fluid.Saturation.AtTemperature(temperature));
        FlashResult? mixture = quality is >= 0 and <= 1
            ? fluid.Saturation.TwoPhaseAtTemperature(temperature, qualityIn)
            : null;
        return mixture ?? throw new OutOfRangeException(
            $"The phase was imposed as two-phase, but at {temperature} K no mixture of liquid and vapour has the "
            + $"given property. Saturated liquid and vapour of this temperature would need the vapour quality {quality}.");
    }

    /// <summary>
    /// Far below the triple point there is no saturation curve, but a liquid under high pressure and a very thin gas
    /// exist. Without checks the equation of state is evaluated in any case, as in the original.
    /// </summary>
    private FlashResult BelowSaturationCurve(EquationAtTemperature isotherm, double density)
    {
        double pressure = isotherm.StateAt(density).Pressure;
        bool isLiquid = density > _limits.CriticalDensity && pressure > 0;
        bool isGas = density < _limits.CriticalDensity && pressure is > 0 && pressure <= _limits.TriplePressure;
        return isLiquid || isGas || !fluid.ChecksLimits
            ? fluid.SinglePhase(isotherm.StateAt(density), pressure)
            : throw new OutOfRangeException(
                $"There is neither liquid nor gas at {isotherm.Temperature} K and {density} mol/m³. The temperature is below "
                + $"that of the triple point, {_limits.TripleTemperature} K.");
    }

    /// <summary>
    /// The wanted density is close to that of the saturated liquid. Enthalpy and internal energy have a minimum on the
    /// way to high pressures, so there can be a second solution. Like in the original, the start decides which one is found.
    /// </summary>
    private double DensityOfLiquid(
        EquationAtTemperature isotherm, Property property, double value, HomogeneousState saturatedLiquid)
    {
        double saturated = saturatedLiquid.Density;
        double dense = Math.Max(fluid.ColdestLiquidDensity, 1.001 * saturated);
        bool IsRight(double density) => IsLiquid(isotherm, density, saturated, dense);

        RootResult result = FindNearSaturation(isotherm, property, value, saturatedLiquid, dense, IsRight);
        if (result.Found && !IsRight(result.Root))
        {
            // The fluid is unstable there. A denser liquid may have the same enthalpy or internal energy.
            RootResult denser = _search.NextSolution(isotherm, property, value, IsothermSearch.SmallStep * result.Root, dense);
            result = denser.Found ? denser : result;
        }

        if (!result.Found || !HasOrdinaryPressure(isotherm, result.Root))
        {
            // The internal energy of cold water hardly changes at first when it is compressed. So the search may jump over
            // the ordinary liquid, or go the wrong way and end at a stretched one with a negative pressure.
            RootResult compressed = _search.NextSolution(isotherm, property, value, saturated, _limits.SearchDensity);
            bool isBetter = compressed.Found && IsRight(compressed.Root)
                && HasOrdinaryPressure(isotherm, compressed.Root);
            result = isBetter ? compressed : result;
        }

        double density = Require(result, isotherm.Temperature, property, value);

        // An imposed liquid may have no solution.
        return IsRight(density)
            ? density
            : throw new OutOfRangeException($"There is no liquid at {isotherm.Temperature} K with {property} = {value}.");
    }

    /// <summary>
    /// Finds a density between that of the saturated liquid and a dense one. The start assumes that the property is a straight line
    /// between both. The result need not be the right one: it is the last of three attempts, or the first that is right.
    /// </summary>
    private RootResult FindNearSaturation(
        EquationAtTemperature isotherm,
        Property property,
        double value,
        HomogeneousState saturatedLiquid,
        double dense,
        Func<double, bool> isRight)
    {
        double saturated = saturatedLiquid.Density;
        HomogeneousState nearlySaturated = NearlySaturatedLiquid(isotherm, saturatedLiquid);
        double valueAtDense = isotherm.StateAt(dense)[property];
        double fraction = (value - valueAtDense) / (nearlySaturated[property] - valueAtDense);
        double start = dense + fraction * (nearlySaturated.Density - dense);
        double DifferenceAt(double density) => isotherm.StateAt(density)[property] - value;

        RootResult result = _search.Halley(isotherm, property, value, start);
        if (!result.Found || !isRight(result.Root))
        {
            result = RootNearGuess.Secant(DifferenceAt, start, firstStep: 1e-4 * start, fluid.ToleranceOf(property));
        }

        if (!result.Found || !isRight(result.Root))
        {
            // Close to the critical point the curve bends too much for these methods.
            double end = IsothermSearch.EndOfBracket(DifferenceAt, saturated, saturated, dense, IsothermSearch.SmallStep);
            result = IsothermSearch.Bracketed(isotherm, property, value, saturated, end);
        }

        return result;
    }

    /// <summary>
    /// Returns the liquid from which a start is estimated. It decides which one of two compressed liquids with the same enthalpy is
    /// found. The original takes the fitted density for a blend, so its choice is only repeated with the same one.
    /// </summary>
    private HomogeneousState NearlySaturatedLiquid(EquationAtTemperature isotherm, HomogeneousState saturatedLiquid) =>
        fluid.IsBlend
            ? isotherm.StateAt(fluid.Densities.SaturatedLiquidDensity(isotherm.Temperature))
            : saturatedLiquid;

    /// <summary>Whether the pressure is positive and within the range of the equation.</summary>
    private bool HasOrdinaryPressure(EquationAtTemperature isotherm, double density)
    {
        double pressure = isotherm.StateAt(density).Pressure;
        return pressure > 0 && pressure <= _limits.MaximumPressure;
    }

    /// <summary>
    /// Whether a density belongs to a liquid. A search may also lead to a gas, or to densities for which the equation
    /// is not made. The latter are checked above the density of an ordinary cold liquid only.
    /// </summary>
    private bool IsLiquid(EquationAtTemperature isotherm, double density, double saturated, double ordinary)
    {
        HomogeneousState state = isotherm.StateAt(density);
        bool isMeaningful = density <= ordinary
            || (state.IsochoricHeatCapacity > 0 && state.Pressure <= _limits.SearchPressure);
        return isMeaningful && fluid.Densities.IsReachedByExpansion(isotherm, density, saturated);
    }

    /// <summary>
    /// A gas that was imposed may be denser than the saturated vapour, as long as it is not unstable.
    /// </summary>
    private double DensityOfGas(
        EquationAtTemperature isotherm, Property property, double value, HomogeneousState saturatedVapour, bool isImposed)
    {
        const double Lowest = 1e-14;
        double saturated = saturatedVapour.Density;

        // Rounding may move a saturated vapour slightly across the border.
        double highest = 1.0001 * saturated;
        bool IsGas(RootResult result) => result.Found
            && (result.Root <= highest
                ? isotherm.StateAt(result.Root).IsStable
                : isImposed && fluid.Densities.IsReachedByCompression(isotherm, result.Root));

        // The entropy of an ideal gas falls by R when its density grows by the factor e.
        bool isEntropy = property == Property.MolarEntropy;
        double start = isEntropy
            ? saturated * Math.Exp((saturatedVapour.Entropy - value) / _equation.GasConstant)
            : saturated / 2;
        RootResult result = _search.Halley(isotherm, property, value, start);
        if (isEntropy && !IsGas(result))
        {
            // Far below the triple point the saturated vapour is that of a higher temperature, and the search from there can end
            // at an unstable fluid. A much thinner gas is a safe start.
            result = _search.Halley(isotherm, property, value, Math.Sqrt(Lowest * saturated));
        }

        if (!IsGas(result))
        {
            // The first solution on the way from an ideal gas to higher densities is the stable one.
            double end = IsothermSearch.EndOfBracket(
                density => isotherm.StateAt(density)[property] - value, Lowest, 2 * Lowest, highest, step: 2);
            result = IsothermSearch.Bracketed(isotherm, property, value, Lowest, end);
        }

        return Require(result, isotherm.Temperature, property, value);
    }

    private double DensityOfSupercriticalFluid(EquationAtTemperature isotherm, Property property, double value)
    {
        if (property == Property.MolarEntropy
            && ResultCheck.OrNull(() => SearchByEntropy(isotherm, value)) is { } found)
        {
            return found.Density;
        }

        double ValueAt(double density) => isotherm.StateAt(density)[property];

        // Entropy falls without limit as the density rises, so a denser state than the critical one may be needed.
        double thin = FluidLimits.NearlyZeroDensity;
        double critical = _limits.CriticalDensity;
        double slope = isotherm.StateAt(critical).GradientOf(property).Y;
        bool isDenser = (value - ValueAt(critical)) * slope > 0;
        double dense = IsothermSearch.EndOfBracket(
            density => ValueAt(density) - value,
            thin,
            critical,
            isDenser ? _limits.SearchDensity : thin,
            isDenser ? IsothermSearch.SmallStep : 1 / IsothermSearch.SmallStep);

        RootResult result = IsothermSearch.Bracketed(isotherm, property, value, thin, dense);
        double density = Require(result, isotherm.Temperature, property, value);

        // Far beyond its range an equation of state returns arbitrary numbers, so any value could be found there.
        double pressure = isotherm.StateAt(density).Pressure;
        return pressure > 0 && pressure <= _limits.SearchPressure
            ? density
            : throw new OutOfRangeException(
                $"At {isotherm.Temperature} K no pressure up to {_limits.SearchPressure} Pa leads to {property} = {value}.");
    }

    /// <summary>
    /// The entropy of a supercritical fluid falls steadily with density, so this short search finds the only solution within the
    /// range of the equation. Beyond it the result is null, because an equation may have others there.
    /// </summary>
    private HomogeneousState? SearchByEntropy(EquationAtTemperature isotherm, double entropy)
    {
        RisingRoot root = RisingFunction.FindRoot(
            logarithm =>
            {
                HomogeneousState state = isotherm.StateAt(Math.Exp(logarithm));
                return (entropy - state.Entropy, -state.Density * state.GradientOf(Property.MolarEntropy).Y);
            },
            Math.Log(FluidLimits.NearlyZeroDensity),
            Math.Log(_limits.DensestLiquid),
            Math.Log(_limits.CriticalDensity),
            fluid.ToleranceOf(Property.MolarEntropy));
        HomogeneousState found = isotherm.StateAt(Math.Exp(root.X));
        return root.Position == RootPosition.InRange
            && HasOrdinaryPressure(isotherm, found.Density)
            && _check.Confirms(
                found,
                new KnownProperty(Property.Temperature, isotherm.Temperature),
                new KnownProperty(Property.MolarEntropy, entropy))
            ? found
            : null;
    }

    /// <summary>
    /// The density that a search has found. At absurd temperatures the property may jump over the wanted value, and the search
    /// ends at such a jump as well.
    /// </summary>
    private double Require(RootResult result, double temperature, Property property, double value)
    {
        double density = result.Require($"a density at {temperature} K with {property} = {value}");
        return Math.Abs(result.Residual) <= LargestError * fluid.SizeOf(property)
            ? density
            : throw new SolutionNotFoundException(
                $"At {temperature} K {property} jumps over {value} at the density {density} mol/m³.");
    }
}
