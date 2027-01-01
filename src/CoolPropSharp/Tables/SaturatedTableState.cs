using CoolPropSharp.Tables.Grids;

namespace CoolPropSharp;

/// <summary>
/// A fluid that boils or condenses, with properties that are interpolated in the table of saturated liquid and vapour.
/// </summary>
/// <remarks>
/// For a mixture of liquid and vapour, properties such as enthalpy and volume are those of both together. Heat capacities,
/// speed of sound, viscosity and thermal conductivity only exist for a vapour quality of 0 or 1.
/// </remarks>
public sealed class SaturatedTableState : GridTableState
{
    private readonly SaturationTable _saturation;
    private readonly double _quality;

    internal SaturatedTableState(GridTableModel model, SaturatedCondition condition)
        : base(model)
    {
        _saturation = model.Tables.Saturation;
        _quality = condition.Quality;
        Temperature = condition.Temperature;
        Pressure = condition.Pressure;
        MolarDensity = _saturation.Value(Property.MolarDensity, Pressure, _quality);
    }

    /// <inheritdoc/>
    public override double Temperature { get; }

    /// <inheritdoc/>
    public override double Pressure { get; }

    /// <inheritdoc/>
    public override double MolarDensity { get; }

    /// <inheritdoc/>
    public override double? VapourQuality => _quality;

    /// <inheritdoc/>
    public override Phase Phase => Phase.TwoPhase;

    /// <summary>The saturated liquid at the same pressure.</summary>
    public SaturatedTableState Liquid => WithQuality(0);

    /// <summary>The saturated vapour at the same pressure.</summary>
    public SaturatedTableState Vapour => WithQuality(1);

    /// <summary>
    /// Returns a partial derivative of the density of a mixture of liquid and vapour. See <see cref="TwoPhaseDerivative"/>.
    /// </summary>
    /// <exception cref="PropertyNotAvailableException">
    /// The vapour quality is 0 or 1. There, the derivative jumps, and <see cref="TwoPhaseDerivative"/> gives only one of the
    /// values.
    /// </exception>
    /// <inheritdoc/>
    public override double PartialDerivative(Property of, Property withRespectTo, Property heldConstant) =>
        _quality is > 0 and < 1
            ? TwoPhaseDerivative(of, withRespectTo, heldConstant)
            : throw new PropertyNotAvailableException(
                $"Partial derivatives jump at the saturation curve, and the tables do not contain those of the single phase. "
                + $"{nameof(TwoPhaseDerivative)} gives those of the mixture of liquid and vapour.");

    /// <summary>
    /// Returns the derivative of density with respect to enthalpy at constant pressure, or with respect to pressure at constant
    /// enthalpy, of a mixture of liquid and vapour. Dynamic simulations need these two.
    /// </summary>
    /// <param name="of">The density.</param>
    /// <param name="withRespectTo">Enthalpy or pressure.</param>
    /// <param name="heldConstant">The other one.</param>
    /// <exception cref="PropertyNotAvailableException">It is another derivative.</exception>
    public double TwoPhaseDerivative(Property of, Property withRespectTo, Property heldConstant)
    {
        (Property density, double densityFactor) = MolarBasis.Of(of, Model.MolarMass);
        (Property varied, double variedFactor) = MolarBasis.Of(withRespectTo, Model.MolarMass);
        (Property constant, _) = MolarBasis.Of(heldConstant, Model.MolarMass);
        double derivative = (density, varied, constant) switch
        {
            (Property.MolarDensity, Property.MolarEnthalpy, Property.Pressure) => DensityPerEnthalpy(),
            (Property.MolarDensity, Property.Pressure, Property.MolarEnthalpy) => DensityPerPressure(),
            _ => throw new PropertyNotAvailableException(
                $"For a mixture of liquid and vapour, tables only give the derivatives of density with respect to enthalpy and "
                + $"pressure, not that of {of} with respect to {withRespectTo} at constant {heldConstant}."),
        };
        return derivative * densityFactor / variedFactor;
    }

    /// <summary>
    /// Returns a density that changes smoothly where the liquid starts to boil. It is calculated without tables, because it needs
    /// derivatives that they do not contain.
    /// </summary>
    /// <remarks>The original has a kink at the end: see 09-T3 in docs/DIFFERENCES.md.</remarks>
    /// <inheritdoc cref="PureFluidState.SplinedDensity"/>
    public SplinedDensity SplinedDensity(double endQuality) => Model.Source is PureFluidModel source
        ? source.StateAt(Property.Pressure, Pressure, Property.MolarQuality, _quality).SplinedDensity(endQuality)
        : throw new PropertyNotAvailableException(
            $"The splined density is only available for tables of a {nameof(PureFluidModel)}.");

    /// <summary>
    /// Returns the derivative of temperature, pressure, density, enthalpy, entropy or internal energy along the saturation curve.
    /// </summary>
    /// <inheritdoc/>
    public override double SaturationDerivative(Property of, Property withRespectTo)
    {
        const double RoundingError = 1e-6;
        if (_quality is > RoundingError and < 1 - RoundingError)
        {
            throw new PropertyNotAvailableException(
                $"A derivative along the saturation curve needs a vapour quality of 0 or 1, not {_quality}.");
        }

        (Property molar, double factor) = MolarBasis.Of(of, Model.MolarMass);
        double at = withRespectTo switch
        {
            Property.Temperature => Temperature,
            Property.Pressure => Pressure,
            _ => throw new PropertyNotAvailableException(
                $"Along the saturation curve, a derivative is taken with respect to pressure or temperature, not "
                + $"{withRespectTo}."),
        };
        SaturatedPhaseTable phase = _quality < 0.5 ? _saturation.Liquid : _saturation.Vapour;
        return molar == Property.Pressure || UniformTable.Contains(molar)
            ? factor * phase.Slope(molar, withRespectTo, at)
            : throw NotInTables(of);
    }

    private protected override double ValueOfMolar(Property property)
    {
        switch (property)
        {
            case Property.MolarEnthalpy or Property.MolarEntropy or Property.MolarInternalEnergy:
                return _saturation.Value(property, Pressure, _quality);

            case Property.MolarIsobaricHeatCapacity
                or Property.MolarIsochoricHeatCapacity
                or Property.SpeedOfSound
                or Property.Viscosity
                or Property.ThermalConductivity:
                return ValueOfOnePhase(property);

            // Close to the critical point the table is too coarse for this difference. That of a blend would even become negative.
            case Property.MolarHeatOfVaporisation:
                return Model.Source.StateAt(Property.Pressure, Pressure, Property.MolarQuality, _quality)[property];

            case Property.SurfaceTension: // It depends on the temperature alone. A blend has no state between 0 and 1.
                return Model.Source.StateAt(
                    Property.Temperature, Temperature, Property.MolarQuality, 0)[Property.SurfaceTension];

            default:
                throw NotInTables(property);
        }
    }

    /// <summary>
    /// A mixture of liquid and vapour does not have these properties. The original adds up those of the two phases for heat
    /// capacities and the speed of sound: see 05-B10 in docs/DIFFERENCES.md.
    /// </summary>
    private double ValueOfOnePhase(Property property)
    {
        const double RoundingError = 1e-9;
        return _quality switch
        {
            <= RoundingError => _saturation.Liquid.At(Pressure, property),
            >= 1 - RoundingError => _saturation.Vapour.At(Pressure, property),
            _ => throw PureFluids.TwoPhaseProperties.NotDefined(property),
        };
    }

    private SaturatedTableState WithQuality(double quality) => new(
        Model,
        new SaturatedCondition(_saturation.Value(Property.Temperature, Pressure, quality), Pressure, quality));

    /// <summary>From the volume and enthalpy of the two phases, which add up according to their amounts.</summary>
    private double DensityPerEnthalpy() => -MolarDensity * MolarDensity * VolumeOfBoiling / EnthalpyOfBoiling;

    private double DensityPerPressure()
    {
        double volumeSlopeOfLiquid = VolumeSlope(_saturation.Liquid);
        double volumeSlopeOfVapour = VolumeSlope(_saturation.Vapour);
        double enthalpySlope = Between(EnthalpySlope(_saturation.Liquid), EnthalpySlope(_saturation.Vapour));

        // At constant enthalpy, some liquid evaporates or some vapour condenses.
        double qualitySlope = -enthalpySlope / EnthalpyOfBoiling;
        double volumeSlope = Between(volumeSlopeOfLiquid, volumeSlopeOfVapour) + qualitySlope * VolumeOfBoiling;
        return -MolarDensity * MolarDensity * volumeSlope;

        double Between(double ofLiquid, double ofVapour) => ofLiquid + _quality * (ofVapour - ofLiquid);
    }

    private double VolumeOfBoiling => 1 / _saturation.Vapour.At(Pressure, Property.MolarDensity)
        - 1 / _saturation.Liquid.At(Pressure, Property.MolarDensity);

    private double EnthalpyOfBoiling => _saturation.Vapour.At(Pressure, Property.MolarEnthalpy)
        - _saturation.Liquid.At(Pressure, Property.MolarEnthalpy);

    /// <summary>Derivative of the molar volume with respect to pressure along the saturation curve.</summary>
    private double VolumeSlope(SaturatedPhaseTable phase)
    {
        double density = phase.At(Pressure, Property.MolarDensity);
        return -phase.Slope(Property.MolarDensity, Property.Pressure, Pressure) / (density * density);
    }

    private double EnthalpySlope(SaturatedPhaseTable phase) =>
        phase.Slope(Property.MolarEnthalpy, Property.Pressure, Pressure);
}
