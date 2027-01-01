using CoolPropSharp.Data;

namespace CoolPropSharp.PureFluids;

/// <summary>The properties that belong to a fluid and not to a state.</summary>
internal sealed class FluidConstants(FluidData data, FluidLimits limits)
{
    /// <exception cref="PropertyNotAvailableException">The value is not known for this fluid.</exception>
    public double this[Property property] => Find(property) ?? throw new PropertyNotAvailableException(
        property.IsConstantOfFluid()
            ? $"The constant {property} is not known for {data.Identity.Name}."
            : $"The property {property} is not a constant. It depends on the state.");

    private double? Find(Property property)
    {
        EquationOfStateData equation = data.EquationOfState;
        double molarMass = equation.MolarMass;
        return property switch
        {
            Property.MolarMass => molarMass,
            Property.GasConstant => equation.GasConstant,
            Property.AcentricFactor => equation.AcentricFactor,

            Property.CriticalTemperature => limits.CriticalTemperature,
            Property.CriticalPressure => limits.CriticalPressure,
            Property.CriticalMolarDensity => limits.CriticalDensity,
            Property.CriticalMassDensity => limits.CriticalDensity * molarMass,

            Property.ReducingTemperature => equation.Reducing.Temperature,
            Property.ReducingPressure => equation.Reducing.Pressure,
            Property.ReducingMolarDensity => equation.Reducing.MolarDensity,
            Property.ReducingMassDensity => equation.Reducing.MolarDensity * molarMass,

            Property.TriplePointTemperature or Property.MinimumTemperature => equation.TripleTemperature,
            Property.TriplePointPressure or Property.MinimumPressure => equation.TriplePressure,
            Property.MaximumTemperature => equation.MaximumTemperature,
            Property.MaximumPressure => equation.MaximumPressure,

            Property.EnthalpyOfFormation => data.FormationEnthalpy?.Value,
            Property.GlobalWarmingPotential20 => data.Environment?.WarmingPotential20,
            Property.GlobalWarmingPotential100 => data.Environment?.WarmingPotential100,
            Property.GlobalWarmingPotential500 => data.Environment?.WarmingPotential500,
            Property.OzoneDepletionPotential => data.Environment?.OzoneDepletionPotential,
            _ => data.Environment?.HazardClass(property),
        };
    }
}
