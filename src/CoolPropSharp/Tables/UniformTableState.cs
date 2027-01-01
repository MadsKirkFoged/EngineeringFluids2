using CoolPropSharp.Helmholtz;
using CoolPropSharp.Tables.Grids;

namespace CoolPropSharp;

/// <summary>A fluid with one phase, with properties that are interpolated in tables.</summary>
public sealed class UniformTableState : GridTableState
{
    private readonly UniformCondition _condition;

    internal UniformTableState(GridTableModel model, UniformCondition condition)
        : base(model)
    {
        _condition = condition;
        Temperature = condition.Table.Value(Property.Temperature, condition.Point);
        if (!(Temperature > 0))
        {
            throw new SolutionNotFoundException(
                $"The table gives the temperature {Temperature} K, so its points are too far apart here. Use a finer grid.");
        }

        MolarDensity = condition.Table.Value(Property.MolarDensity, condition.Point);
        Phase = model.Tables.Limits.PhaseOf(Temperature, Pressure, MolarDensity);
    }

    /// <inheritdoc/>
    public override double Temperature { get; }

    /// <inheritdoc/>
    public override double Pressure => _condition.Point.Y;

    /// <inheritdoc/>
    public override double MolarDensity { get; }

    /// <inheritdoc/>
    public override double? VapourQuality => null;

    /// <inheritdoc/>
    public override Phase Phase { get; }

    /// <summary>
    /// Returns a partial derivative of temperature, pressure, density, enthalpy, entropy or internal energy with respect to
    /// another one of them. It is the derivative of the interpolated values.
    /// </summary>
    /// <inheritdoc/>
    public override double PartialDerivative(Property of, Property withRespectTo, Property heldConstant)
    {
        double derivative = Gradient.Derivative(SlopesOf(of), SlopesOf(withRespectTo), SlopesOf(heldConstant));
        return double.IsFinite(derivative)
            ? derivative
            : throw new PropertyNotAvailableException(
                $"There is no derivative of {of} with respect to {withRespectTo} at constant {heldConstant}.");
    }

    private protected override double ValueOfMolar(Property property)
    {
        const Property T = Property.Temperature;
        const Property P = Property.Pressure;
        const Property Rho = Property.MolarDensity;
        switch (property)
        {
            case Property.MolarEnthalpy or Property.MolarEntropy or Property.MolarInternalEnergy:
                return _condition.Table.Value(property, _condition.Point);
            case Property.Viscosity or Property.ThermalConductivity:
                return _condition.Table.Transport(property, _condition.Point, _condition.Side);

            case Property.MolarIsobaricHeatCapacity:
                return Positive(property, PartialDerivative(Property.MolarEnthalpy, T, P));
            case Property.MolarIsochoricHeatCapacity:
                return Positive(property, PartialDerivative(Property.MolarInternalEnergy, T, Rho));
            case Property.SpeedOfSound:
                double heatCapacityRatio = ValueOfMolar(Property.MolarIsobaricHeatCapacity)
                    / ValueOfMolar(Property.MolarIsochoricHeatCapacity);
                double square = heatCapacityRatio * PartialDerivative(P, Rho, T) / Model.MolarMass;
                return Math.Sqrt(Positive(property, square));

            case Property.IsothermalCompressibility:
                return Positive(property, PartialDerivative(Rho, P, T) / MolarDensity);
            case Property.IsobaricExpansionCoefficient:
                // It may be negative, like that of cold water. But it has no meaning if the temperature falls when heat is added.
                Positive(property, PartialDerivative(Property.MolarEnthalpy, T, P));
                return -PartialDerivative(Rho, T, P) / MolarDensity;
            case Property.IsentropicExpansionCoefficient:
                return Positive(property, PartialDerivative(P, Rho, Property.MolarEntropy) * MolarDensity / Pressure);

            case Property.SurfaceTension:
                throw new PropertyNotAvailableException(
                    $"The surface tension belongs to the surface between liquid and vapour, but the fluid is {Phase}.");
            default:
                throw NotInTables(property);
        }
    }

    /// <summary>
    /// Refuses values that no fluid has. They appear where the interpolated values are too rough for a derivative, mostly next
    /// to the critical point.
    /// </summary>
    private static double Positive(Property property, double value) => value > 0
        ? value
        : throw new PropertyNotAvailableException(
            $"The points of the table are too far apart for {property} here. Use a finer grid or the equations themselves.");

    private Gradient SlopesOf(Property property)
    {
        (Property molar, double factor) = MolarBasis.Of(property, Model.MolarMass);
        return molar == Property.Pressure || UniformTable.Contains(molar)
            ? factor * _condition.Table.Slopes(molar, _condition.Point)
            : throw new PropertyNotAvailableException($"The tables contain no derivatives of {property}.");
    }
}
