using CoolPropSharp.PureFluids.Equilibrium;

namespace CoolPropSharp.PureFluids;

/// <summary>Properties of a pure fluid, or of a blend that is treated as one, that belong to its saturation curve.</summary>
internal static class SaturationCurveProperties
{
    /// <summary>Returns a heat of vaporisation, the slope of the vapour pressure or the heat capacity along the curve.</summary>
    /// <param name="property">The property, per mole or per kilogram.</param>
    /// <param name="curve">The saturation curve of the fluid.</param>
    /// <param name="boiling">Liquid and vapour of the state.</param>
    /// <exception cref="PropertyNotAvailableException">The property does not exist in this state.</exception>
    public static double ValueOf(Property property, SaturationCurve curve, TwoPhaseProperties boiling)
    {
        (Property molar, double factor) = MolarBasis.Of(property, boiling.MolarMass);
        return factor * (molar switch
        {
            Property.SaturationPressureSlope => curve.PressureSlopeOf(boiling),
            Property.MolarHeatOfVaporisation => curve.HeatOfVaporisationAtPressure(boiling),
            Property.MolarHeatOfVaporisationAtConstantTemperature => curve.HeatOfVaporisationAtTemperature(boiling),
            Property.MolarSaturationHeatCapacity => boiling.Quality switch
            {
                0 => boiling.Liquid.HeatCapacityAlong(curve.PressureSlopeOf(boiling)),
                1 => boiling.Vapour.HeatCapacityAlong(curve.PressureSlopeOf(boiling)),
                _ => throw TwoPhaseProperties.NotDefined(property),
            },
            _ => throw new ArgumentException($"{property} is no property of the saturation curve.", nameof(property)),
        });
    }
}
