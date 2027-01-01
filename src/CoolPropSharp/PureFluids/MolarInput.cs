namespace CoolPropSharp.PureFluids;

/// <summary>Converts a known property of a state to the molar units of the equations.</summary>
internal static class MolarInput
{
    /// <exception cref="OutOfRangeException">No state can have this value.</exception>
    public static KnownProperty Create(Property property, double value, double molarMass)
    {
        // Both qualities are the same, because liquid and vapour of a pure fluid have the same molar mass.
        (Property molar, double factor) = property == Property.MassQuality
            ? (Property.MolarQuality, 1)
            : MolarBasis.Of(property, molarMass);

        bool isPossible = molar switch
        {
            Property.Temperature or Property.Pressure or Property.MolarDensity => value > 0 && double.IsFinite(value),
            Property.MolarQuality => value is >= 0 and <= 1,
            _ => double.IsFinite(value),
        };
        return isPossible
            ? new KnownProperty(molar, value / factor)
            : throw new OutOfRangeException(InvariantText.Of($"The value {value} is not possible for {property}. ") + molar switch
            {
                Property.MolarQuality => "It must be from 0 to 1.",
                Property.Temperature or Property.Pressure or Property.MolarDensity => "It must be positive and finite.",
                _ => "It must be a finite number.",
            });
    }
}
