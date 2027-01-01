using CoolPropSharp.Data;
using CoolPropSharp.Helmholtz;
using CoolPropSharp.Numerics;
using CoolPropSharp.PureFluids.Equilibrium;
using CoolPropSharp.Saturation;

namespace CoolPropSharp.PureFluids;

/// <summary>
/// Everything the flash calculations need to know about one fluid: its equation of state, saturation curve, melting
/// line and limits, ready to be evaluated.
/// </summary>
internal sealed class PureFluidEquations
{
    /// <summary>
    /// In K. Within it a temperature counts as critical when saturation is calculated without superancillary functions.
    /// </summary>
    private const double WideCriticalMargin = 1e-6;

    /// <summary>In K. Used when the wide margin is switched off.</summary>
    private const double NarrowCriticalMargin = 1e-12;

    /// <param name="data">The coefficients of the fluid.</param>
    /// <param name="options">How to calculate.</param>
    public PureFluidEquations(FluidData data, PureFluidOptions options)
    {
        EquationOfStateData equation = data.EquationOfState;
        Equation = EquationOfState.Create(equation);
        Ancillaries = SaturationAncillaries.Create(data.SaturationCurves);
        IsBlend = equation.IsPseudoPure;

        SuperancillaryCurves? curves = options.UseSuperancillaries && equation.Superancillary is { } superancillary
            ? SaturationFactory.CreateSuperancillary(superancillary, Equation)
            : null;
        Limits = FluidLimits.Create(data, curves, Ancillaries.BubblePressure);

        TwoTransitions? transitions = equation.ResidualTerms is [ReadyTermData { HasTwoTransitions: true }]
            ? new TwoTransitions(Equation, Limits)
            : null;
        var cubic = new SoaveRedlichKwong(
            equation.GasConstant,
            equation.Reducing.Temperature,
            equation.Reducing.Pressure,
            equation.AcentricFactor);
        Densities = new DensitySolver(Equation.ReducingDensity, Limits, Ancillaries, cubic, transitions);

        double criticalMargin = options.TreatNearlyCriticalAsCritical ? WideCriticalMargin : NarrowCriticalMargin;
        Saturation = (curves, IsBlend) switch
        {
            (not null, _) => new FittedSaturation(Equation, Limits, curves, options.CheckLimits),
            (null, true) => new BlendSaturation(
                Equation, Limits, Ancillaries, Densities, criticalMargin, options.CheckLimits),
            (null, false) => new IteratedSaturation(
                Equation,
                Limits,
                Ancillaries,
                options.UseCriticalSplines ? equation.CriticalSplines : null,
                criticalMargin,
                transitions),
        };

        Estimate = curves is null ? null : new BoilingEstimate(curves);
        HasExactCriticalPoint = curves is not null;
        MeltingLine = data.MeltingLine is null ? null : SaturationFactory.CreateMeltingLine(data.MeltingLine);
        Phases = new PhaseFinder(
            Limits,
            Saturation,
            MeltingLine,
            isFitted: curves is not null,
            IsBlend,
            options.CheckLimits);
        ChecksLimits = options.CheckLimits;
        AcentricFactor = equation.AcentricFactor;
        ColdestLiquidDensity = equation.ColdestSaturatedLiquid.MolarDensity;
    }

    /// <summary>The equation of state for a uniform fluid.</summary>
    public EquationOfState Equation { get; }

    /// <summary>Critical point and range.</summary>
    public FluidLimits Limits { get; }

    /// <summary>Approximate saturation curves.</summary>
    public SaturationAncillaries Ancillaries { get; }

    /// <summary>Liquid and vapour in equilibrium.</summary>
    public SaturationCurve Saturation { get; }

    /// <summary>Starting values for boiling fluids, or null when there are no superancillary functions.</summary>
    public BoilingEstimate? Estimate { get; }

    /// <summary>Solid and liquid in equilibrium, or null when the fluid has no equation for it.</summary>
    public MeltingLine? MeltingLine { get; }

    /// <summary>Densities for a temperature and a pressure.</summary>
    public DensitySolver Densities { get; }

    /// <summary>Tells the phase and refuses solids.</summary>
    public PhaseFinder Phases { get; }

    /// <summary>True for a blend, such as air, that is treated as one fluid.</summary>
    public bool IsBlend { get; }

    /// <summary>
    /// Whether <see cref="Limits"/> has the critical point of the equation of state itself. Without superancillary functions it is
    /// the published one, which can be 0.5 % away.
    /// </summary>
    public bool HasExactCriticalPoint { get; }

    /// <summary>Whether states outside of the range of the equation are refused.</summary>
    public bool ChecksLimits { get; }

    /// <summary>Acentric factor.</summary>
    public double AcentricFactor { get; }

    /// <summary>Density in mol/m³ of the saturated liquid at the triple point.</summary>
    public double ColdestLiquidDensity { get; }

    /// <summary>Returns the result for a uniform fluid whose phase follows from its condition.</summary>
    public FlashResult SinglePhase(double temperature, double pressure, double density) =>
        new(temperature, pressure, density, Limits.PhaseOf(temperature, pressure, density));

    /// <summary>The same for a state that was calculated already.</summary>
    /// <param name="state">The state.</param>
    /// <param name="pressure">In Pa. The given one is more exact than that of the state.</param>
    /// <param name="phase">The phase, if it was imposed.</param>
    public FlashResult SinglePhase(HomogeneousState state, double pressure, Phase? phase = null) =>
        new(
            state.Temperature,
            pressure,
            state.Density,
            phase ?? Limits.PhaseOf(state.Temperature, pressure, state.Density))
        {
            Uniform = state,
        };

    /// <summary>Returns the state of a single phase, which the search may have calculated already.</summary>
    public HomogeneousState UniformStateOf(FlashResult result) =>
        result.Uniform ?? Equation.At(result.Temperature, result.Density);

    /// <summary>Returns enthalpy, entropy or internal energy of a result.</summary>
    public double ValueIn(FlashResult result, Property property) =>
        result.Boiling is { } boiling ? boiling[property] : UniformStateOf(result)[property];

    /// <summary>
    /// The vapour quality at which a mixture has the given enthalpy, entropy or internal energy. It is negative for a
    /// compressed liquid and larger than 1 for a superheated gas.
    /// </summary>
    /// <remarks>
    /// Close to the critical point the equations of some blends have a single density for liquid and vapour. Then there
    /// is no quality. The fluid changes from liquid to gas without boiling, and the result is infinite.
    /// A liquid whose quality is only rounding has the quality 0.
    /// </remarks>
    public double QualityOf(SaturatedPhases phases, Property property, double value) =>
        QualityOf(new TwoPhaseProperties(Equation, phases, quality: 0), property, value);

    /// <inheritdoc cref="QualityOf(SaturatedPhases, Property, double)"/>
    public double QualityOf(TwoPhaseProperties phases, Property property, double value)
    {
        double liquid = phases.LiquidEnergies[property];
        double vapour = phases.VapourEnergies[property];
        double tolerance = ToleranceOf(property);
        if (Math.Abs(vapour - liquid) > tolerance)
        {
            // Far below the triple point the vapour of some equations has an absurd energy, of which even a tiny part counts.
            const double NegligibleExcess = 1e-10;
            double excess = value - liquid;
            double quality = excess / (vapour - liquid);
            bool isRounding = quality > 0
                && (Math.Abs(excess) < RoundingOf(property, liquid)
                    || (Math.Abs(excess) < NegligibleExcess * SizeOf(property) && IsNegligible(quality, phases)));
            return isRounding ? 0 : quality;
        }

        return value < liquid - tolerance ? double.NegativeInfinity : double.PositiveInfinity;
    }

    /// <summary>
    /// Whether a quality is hardly more than rounding and changes the density very little. The energies of cold R22 are small
    /// differences of large terms. At 120 K they are wrong by some thousand units of the last digit, which looks like a quality of
    /// up to 4e-13. Where the vapour is so thin that such a quality makes a real difference to the density, it is kept.
    /// </summary>
    private static bool IsNegligible(double quality, TwoPhaseProperties phases)
    {
        const double SmallestQuality = 1e-12;
        const double SmallestChangeOfDensity = 5e-6;
        return quality < SmallestQuality
            && quality * phases.Phases.Liquid.Density < SmallestChangeOfDensity * phases.Phases.Vapour.Density;
    }

    /// <summary>
    /// How much the calculated enthalpy, entropy or internal energy of a saturated liquid may be wrong by rounding. At very low
    /// pressures even this little would change the density of the liquid noticeably if it was taken for vapour, because the
    /// vapour is so thin.
    /// </summary>
    private double RoundingOf(Property property, double value)
    {
        // An energy is the sum of many terms, and each addition may change the last digit. In 200 000 saturated liquids the errors
        // that mattered were below 16 units of it, and seldom above 30 with an iterated saturation curve.
        const double LastDigits = 32 * DoublePrecision.MachineEpsilon;
        return LastDigits * Math.Max(Math.Abs(value), SizeOf(property));
    }

    /// <summary>
    /// A typical size of a caloric property, in its own unit. Its value cannot be used, because it depends on the
    /// choice of the zero point.
    /// </summary>
    public double SizeOf(Property property) => property == Property.MolarEntropy
        ? Equation.GasConstant
        : Equation.GasConstant * Limits.CriticalTemperature;

    /// <summary>
    /// A difference in a caloric property that is negligible before the last step of a search, in the unit of the
    /// property.
    /// </summary>
    public double ToleranceOf(Property property) => 1e-9 * SizeOf(property);
}
