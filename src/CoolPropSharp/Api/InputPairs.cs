namespace CoolPropSharp.Api;

/// <summary>
/// Knows which two properties together can define a state. The order of the two never matters.
/// </summary>
/// <remarks>
/// <para>
/// Such a pair makes sense in general. A model may still refuse it, because not every model has a
/// calculation for every pair.
/// </para>
/// <para>
/// CoolProp's own <c>PropsSI</c> does not recognise quality with enthalpy, entropy or internal energy, nor enthalpy with
/// internal energy. Here they are recognised.
/// </para>
/// </remarks>
internal static class InputPairs
{
    private enum Quantity
    {
        None,
        Pressure,
        Temperature,
        Quality,
        Density,
        Enthalpy,
        Entropy,
        InternalEnergy,
    }

    private enum Basis
    {
        /// <summary>Goes together with both others.</summary>
        Any,
        Molar,
        Mass,
    }

    /// <summary>
    /// It takes two different quantities. If both of them refer to an amount of the fluid, they must share their basis: both
    /// molar or both per mass.
    /// </summary>
    public static bool CanDefineState(Property first, Property second)
    {
        (Quantity quantity, Basis basis) = Classify(first);
        (Quantity otherQuantity, Basis otherBasis) = Classify(second);
        return quantity != Quantity.None
            && otherQuantity != Quantity.None
            && quantity != otherQuantity
            && (basis == otherBasis || basis == Basis.Any || otherBasis == Basis.Any);
    }

    private static (Quantity Quantity, Basis Basis) Classify(Property property) => property switch
    {
        Property.Pressure => (Quantity.Pressure, Basis.Any),
        Property.Temperature => (Quantity.Temperature, Basis.Any),
        Property.MolarQuality or Property.MassQuality => (Quantity.Quality, Basis.Any),
        Property.MolarDensity => (Quantity.Density, Basis.Molar),
        Property.MassDensity => (Quantity.Density, Basis.Mass),
        Property.MolarEnthalpy => (Quantity.Enthalpy, Basis.Molar),
        Property.MassEnthalpy => (Quantity.Enthalpy, Basis.Mass),
        Property.MolarEntropy => (Quantity.Entropy, Basis.Molar),
        Property.MassEntropy => (Quantity.Entropy, Basis.Mass),
        Property.MolarInternalEnergy => (Quantity.InternalEnergy, Basis.Molar),
        Property.MassInternalEnergy => (Quantity.InternalEnergy, Basis.Mass),
        _ => (Quantity.None, Basis.Any),
    };
}
