namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>The temperature or the pressure of a mixture, whichever is given. A search varies the other one.</summary>
/// <param name="IsTemperature">Whether the temperature is given.</param>
/// <param name="Value">In K or in Pa.</param>
internal readonly record struct KnownCondition(bool IsTemperature, double Value)
{
    /// <param name="value">In K.</param>
    public static KnownCondition OfTemperature(double value) => new(IsTemperature: true, value);

    /// <param name="value">In Pa.</param>
    public static KnownCondition OfPressure(double value) => new(IsTemperature: false, value);

    /// <param name="property">Temperature or pressure.</param>
    /// <param name="value">In K or in Pa.</param>
    /// <exception cref="ArgumentException">The property is another one.</exception>
    public static KnownCondition Of(Property property, double value) => property switch
    {
        Property.Temperature => OfTemperature(value),
        Property.Pressure => OfPressure(value),
        _ => throw new ArgumentException($"A temperature or a pressure must be given, not {property}."),
    };

    /// <summary>The one of two phases that is not given: their pressure in Pa or their temperature in K.</summary>
    public double OtherOf(PhasePair pair) => IsTemperature ? pair.Pressure : pair.Temperature;

    /// <summary>Temperature in K and pressure in Pa, if the one that is not given has this value.</summary>
    public (double Temperature, double Pressure) With(double other) => IsTemperature ? (Value, other) : (other, Value);
}
