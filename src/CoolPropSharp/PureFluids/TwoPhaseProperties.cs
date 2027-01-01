using CoolPropSharp.Helmholtz;

namespace CoolPropSharp.PureFluids;

/// <summary>
/// The properties of a mixture of liquid and vapour. They follow from the amounts of the two phases.
/// </summary>
/// <remarks>
/// <para>
/// Volume, enthalpy, entropy, internal, Gibbs and Helmholtz energy add up: y = (1 - Q)·y' + Q·y'', where ' marks the
/// liquid, '' the vapour and Q the vapour quality.
/// </para>
/// <para>
/// The independent variables for derivatives are pressure and quality. The phases stay saturated when the pressure
/// changes, so their properties change along the saturation curve.
/// </para>
/// </remarks>
internal sealed class TwoPhaseProperties
{
    private readonly EquationOfState _equation;

    // These are calculated when they are needed for the first time. Pressure, temperature and density do not need them.
    private EquationAtTemperature? _isotherm;
    private HomogeneousState? _liquid;
    private HomogeneousState? _vapour;
    private UniformEnergies? _liquidEnergies;
    private UniformEnergies? _vapourEnergies;

    /// <param name="equation">The equation of state.</param>
    /// <param name="phases">The phases.</param>
    /// <param name="quality">Amount of vapour divided by total amount.</param>
    /// <param name="isotherm">The equation at the temperature of a phase, if it was calculated already.</param>
    public TwoPhaseProperties(
        EquationOfState equation, SaturatedPhases phases, double quality, EquationAtTemperature? isotherm = null)
    {
        _equation = equation;
        _isotherm = isotherm;
        Phases = phases;
        Quality = quality;
    }

    /// <summary>The same phases with another quality.</summary>
    public TwoPhaseProperties(TwoPhaseProperties other, double quality)
    {
        _equation = other._equation;
        _isotherm = other._isotherm;
        _liquid = other._liquid;
        _vapour = other._vapour;
        _liquidEnergies = other._liquidEnergies;
        _vapourEnergies = other._vapourEnergies;
        Phases = other.Phases;
        Quality = quality;
    }

    /// <summary>Temperature, pressure and density of both phases.</summary>
    public SaturatedPhases Phases { get; }

    /// <summary>In kg/mol.</summary>
    public double MolarMass => _equation.MolarMass;

    /// <summary>Amount of vapour divided by total amount.</summary>
    public double Quality { get; }

    /// <summary>The saturated liquid.</summary>
    public HomogeneousState Liquid => _liquid ??= StateOf(Phases.Liquid);

    /// <summary>The saturated vapour.</summary>
    public HomogeneousState Vapour => _vapour ??= StateOf(Phases.Vapour);

    /// <summary>
    /// Enthalpy, entropy and the other energies of the saturated liquid. Who needs nothing else of it should ask this one, because
    /// the whole state takes more than twice as long.
    /// </summary>
    public UniformEnergies LiquidEnergies => _liquidEnergies ??= EnergiesOf(Phases.Liquid, _liquid);

    /// <summary>The same for the saturated vapour.</summary>
    public UniformEnergies VapourEnergies => _vapourEnergies ??= EnergiesOf(Phases.Vapour, _vapour);

    /// <summary>
    /// False at the critical point, where both phases are the same. So they are for some blends a little below it, see
    /// UniformDensity in BlendSaturation. All differences between them would then consist of rounding errors.
    /// </summary>
    public bool HasDistinctPhases => AreDistinct(Phases.Liquid.Density, Phases.Vapour.Density);

    /// <summary>
    /// Slope of the saturation curve, dT/dp in K/Pa.
    /// </summary>
    /// <remarks>
    /// For a blend this is an approximation, because the equation of Clapeyron needs phases of the same temperature
    /// and composition. The original uses it for blends as well. The error is up to 14 %: see section 4 of
    /// docs/DIFFERENCES.md.
    /// </remarks>
    public double SlopeOfTemperature => SlopeAt(Between(Phases.Liquid.Temperature, Phases.Vapour.Temperature));

    /// <summary>
    /// Slope of the vapour pressure of a pure fluid, dp/dT in Pa/K. From the equation of Clapeyron, dp/dT = ds/dv.
    /// </summary>
    public double SlopeOfPressure =>
        (VapourEnergies.Entropy - LiquidEnergies.Entropy) / (1 / Phases.Vapour.Density - 1 / Phases.Liquid.Density);

    /// <summary>Enthalpy of the vapour minus that of the liquid, in J/mol.</summary>
    public double HeatOfVaporisation => VapourEnergies.Enthalpy - LiquidEnergies.Enthalpy;

    /// <summary>Density of the whole fluid in mol/m³.</summary>
    public double Density => 1 / Between(1 / Phases.Liquid.Density, 1 / Phases.Vapour.Density);

    /// <summary>Returns a property of the whole fluid.</summary>
    /// <exception cref="PropertyNotAvailableException">
    /// The property does not belong to the fluid as a whole.
    /// </exception>
    public double this[Property property]
    {
        get
        {
            (Property molar, double factor) = MolarBasis.Of(property, _equation.MolarMass);
            return factor * (molar switch
            {
                Property.Temperature => Between(Phases.Liquid.Temperature, Phases.Vapour.Temperature),
                Property.Pressure => Between(Phases.Liquid.Pressure, Phases.Vapour.Pressure),
                Property.MolarQuality or Property.MassQuality => Quality,
                Property.MolarDensity => Density,
                _ when AddsUp(molar) => Between(LiquidEnergies[molar], VapourEnergies[molar]),
                _ => throw NotDefined(property),
            });
        }
    }

    /// <summary>Whether liquid and vapour contribute to a molar property in proportion to their amounts.</summary>
    public static bool AddsUp(Property molar) => molar
        is Property.MolarEnthalpy
        or Property.MolarEntropy
        or Property.MolarInternalEnergy
        or Property.MolarGibbsEnergy
        or Property.MolarHelmholtzEnergy;

    /// <summary>
    /// Whether a molar property describes how a single phase reacts to a change. Liquid and vapour together react in another way,
    /// because some liquid evaporates or some vapour condenses.
    /// </summary>
    public static bool NeedsSinglePhase(Property molar) => molar
        is Property.MolarIsochoricHeatCapacity
        or Property.MolarIsobaricHeatCapacity
        or Property.ResidualMolarIsochoricHeatCapacity
        or Property.ResidualMolarIsobaricHeatCapacity
        or Property.HeatCapacityRatio
        or Property.SpeedOfSound
        or Property.IsothermalCompressibility
        or Property.IsentropicCompressibility
        or Property.IsothermalBulkModulus
        or Property.IsentropicBulkModulus
        or Property.IsobaricExpansionCoefficient
        or Property.IsentropicExpansionCoefficient
        or Property.JouleThomsonCoefficient
        or Property.MolarIsothermalThrottlingCoefficient
        or Property.InternalPressure
        or Property.FundamentalDerivativeOfGasDynamics
        or Property.PhaseIdentificationParameter;

    /// <summary>The error for a property that makes no sense for liquid and vapour together.</summary>
    public static PropertyNotAvailableException NotDefined(Property property) => NotDefined(property.ToString());

    /// <inheritdoc cref="NotDefined(Property)"/>
    public static PropertyNotAvailableException NotDefined(string property) => new(
        $"The property {property} is not defined for a mixture of liquid and vapour. "
        + $"Ask for the saturated liquid (quality 0) or the saturated vapour (quality 1) instead.");

    /// <summary>
    /// Returns (d of / d withRespectTo) at constant heldConstant, while liquid and vapour stay in equilibrium.
    /// </summary>
    /// <exception cref="PropertyNotAvailableException">The derivative does not exist.</exception>
    public double PartialDerivative(Property of, Property withRespectTo, Property heldConstant)
    {
        double derivative = Gradient.Derivative(GradientOf(of), GradientOf(withRespectTo), GradientOf(heldConstant));
        return double.IsFinite(derivative)
            ? derivative
            : throw new PropertyNotAvailableException(
                $"The derivative of {of} with respect to {withRespectTo} at constant {heldConstant} does not exist for "
                + $"a mixture of liquid and vapour. Pressure and temperature, for example, cannot be varied "
                + $"independently.");
    }

    /// <summary>
    /// Like <see cref="PartialDerivative"/>, but NaN if the derivative does not exist. Next to the critical point liquid and vapour
    /// can be equal because of rounding. A search that gets NaN for a slope takes the middle of its interval.
    /// </summary>
    public double SlopeForSearch(Property of, Property withRespectTo, Property heldConstant)
    {
        try
        {
            return PartialDerivative(of, withRespectTo, heldConstant);
        }
        catch (PropertyNotAvailableException)
        {
            return double.NaN;
        }
    }

    /// <summary>Returns the derivatives of a property with respect to pressure and quality.</summary>
    public Gradient GradientOf(Property property)
    {
        (Property molar, double factor) = MolarBasis.Of(property, _equation.MolarMass);
        return factor * MolarGradientOf(molar);
    }

    /// <summary>
    /// Returns the change of a property of one saturated phase with pressure, dy/dp along the saturation curve.
    /// </summary>
    public double AlongSaturation(HomogeneousState phase, Property property)
    {
        if (property == Property.Pressure)
        {
            return 1; // The general formula subtracts nearly equal numbers for a cold liquid.
        }

        Gradient y = phase.GradientOf(property);
        Gradient p = phase.GradientOf(Property.Pressure);
        double temperatureSlope = SlopeAt(phase.Temperature);

        // Along the curve dp = p_T·dT + p_rho·drho, which gives the change of density.
        double densitySlope = (1 - p.X * temperatureSlope) / p.Y;
        return y.X * temperatureSlope + y.Y * densitySlope;
    }

    /// <summary>Returns dT/dp in K/Pa along the saturation curve.</summary>
    public static double TemperatureSlope(EquationOfState equation, SaturatedPhases phases) => TemperatureSlope(
        phases.Liquid.Temperature,
        equation.At(phases.Liquid.Temperature, phases.Liquid.Density),
        equation.At(phases.Vapour.Temperature, phases.Vapour.Density));

    private double SlopeAt(double temperature) => TemperatureSlope(temperature, Liquid, Vapour);

    /// <summary>The equation of Clapeyron.</summary>
    private static double TemperatureSlope(double temperature, HomogeneousState liquid, HomogeneousState vapour)
    {
        return AreDistinct(liquid.Density, vapour.Density)
            ? temperature * (1 / vapour.Density - 1 / liquid.Density) / (vapour.Enthalpy - liquid.Enthalpy)
            : throw new PropertyNotAvailableException(
                $"There are no derivatives along the saturation curve at {temperature} K, because liquid and vapour "
                + $"are the same there.");
    }

    /// <summary>
    /// Whether two densities of liquid and vapour differ by more than their rounding errors. These are large next to the critical
    /// point, because the pressure hardly depends on the density there: a relative error of 1e-15 in the pressure changes the
    /// density by about its square root, 3e-8.
    /// </summary>
    public static bool AreDistinct(double liquidDensity, double vapourDensity)
    {
        const double SmallestDifference = 1e-7;
        return Math.Abs(liquidDensity / vapourDensity - 1) > SmallestDifference;
    }

    /// <summary>Liquid and vapour of a pure fluid have the same temperature, so they share what depends on it.</summary>
    private EquationAtTemperature IsothermOf(PhasePoint phase)
    {
        EquationAtTemperature? isotherm = phase.Isotherm ?? _isotherm;
        if (isotherm is null || isotherm.Temperature != phase.Temperature)
        {
            isotherm = _equation.AtTemperature(phase.Temperature);
            _isotherm = isotherm;
        }

        return isotherm;
    }

    private HomogeneousState StateOf(PhasePoint phase) => IsothermOf(phase).StateAt(phase.Density);

    private UniformEnergies EnergiesOf(PhasePoint phase, HomogeneousState? state) =>
        state?.Energies ?? IsothermOf(phase).EnergiesAt(phase.Density);

    private Gradient MolarGradientOf(Property property)
    {
        switch (property)
        {
            case Property.Pressure:
                return new Gradient(1, 0);
            case Property.Temperature:
                return new Gradient(SlopeOfTemperature, Phases.Vapour.Temperature - Phases.Liquid.Temperature);
            case Property.MolarQuality or Property.MassQuality:
                return new Gradient(0, 1);
            case Property.MolarDensity:
                // From rho = 1 / v, where the volume v adds up.
                return new Gradient(
                    Density * Density * Between(
                        AlongSaturation(Liquid, Property.MolarDensity) / (Liquid.Density * Liquid.Density),
                        AlongSaturation(Vapour, Property.MolarDensity) / (Vapour.Density * Vapour.Density)),
                    -Density * Density * (1 / Vapour.Density - 1 / Liquid.Density));
            case Property.Tau:
                // From tau = T_reducing / T.
                double temperature = this[Property.Temperature];
                return -_equation.ReducingTemperature / (temperature * temperature)
                    * MolarGradientOf(Property.Temperature);
            case Property.Delta:
                return 1 / _equation.ReducingDensity * MolarGradientOf(Property.MolarDensity);
            case Property.MolarHelmholtzEnergy:
                // From a = u - T·s in each phase, together with T·ds = du + p·dv.
                return new Gradient(
                    Between(HelmholtzSlope(Liquid), HelmholtzSlope(Vapour)),
                    Vapour.HelmholtzEnergy - Liquid.HelmholtzEnergy);
            case var molar when AddsUp(molar):
                return new Gradient(
                    Between(AlongSaturation(Liquid, molar), AlongSaturation(Vapour, molar)),
                    Vapour[molar] - Liquid[molar]);
            default:
                throw new PropertyNotAvailableException(
                    $"There are no derivatives of {property} for a mixture of liquid and vapour.");
        }
    }

    private double HelmholtzSlope(HomogeneousState phase) =>
        -phase.Entropy * SlopeAt(phase.Temperature)
        + phase.Pressure / (phase.Density * phase.Density) * AlongSaturation(phase, Property.MolarDensity);

    /// <summary>The value for the whole fluid, when liquid and vapour contribute according to their amounts.</summary>
    public double Between(double ofLiquid, double ofVapour) =>
        Quality == 1 ? ofVapour : ofLiquid + Quality * (ofVapour - ofLiquid);
}
