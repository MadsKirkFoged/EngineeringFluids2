using CoolPropSharp.HumidAir;

namespace CoolPropSharp;

public static partial class CoolProp
{
    /// <summary>
    /// Every name that <see cref="HAPropsSI"/> accepts, including short forms such as "W", in ordinal order.
    /// </summary>
    public static IReadOnlyList<string> HumidAirPropertyNames => HumidAirNames.All;

    /// <summary>
    /// Returns a property of humid air from three others, one of which must be the pressure "P".
    /// <code>
    /// CoolProp.HAPropsSI("W", "T", 298.15, "P", 101_325, "R", 0.5);    // humidity ratio at 25 °C and 50 %
    /// CoolProp.HAPropsSI("D", "T", 298.15, "P", 101_325, "R", 0.5);    // dew point
    /// </code>
    /// </summary>
    /// <param name="output">
    /// The wanted property, for example "H" for the enthalpy per kg of dry air. <see cref="HumidAirProperty"/> explains
    /// the properties, and <see cref="HumidAirPropertyNames"/> lists all names. If it is one of the inputs, that value
    /// is returned without any check.
    /// </param>
    /// <param name="name1">Name of the first known property.</param>
    /// <param name="value1">Its value in SI units.</param>
    /// <param name="name2">Name of the second known property.</param>
    /// <param name="value2">Its value in SI units.</param>
    /// <param name="name3">Name of the third known property.</param>
    /// <param name="value3">Its value in SI units.</param>
    /// <remarks>
    /// Use <see cref="HumidAirState"/> if you need more than one property of a state. This function finds the state
    /// again in every call.
    /// </remarks>
    /// <exception cref="FluidPropertyException">The value cannot be calculated; the message says why.</exception>
    public static double HAPropsSI(
        string output, string name1, double value1, string name2, double value2, string name3, double value3)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(name1);
        ArgumentNullException.ThrowIfNull(name2);
        ArgumentNullException.ThrowIfNull(name3);
        KnownValue[] inputs =
        [
            new(HumidAirNames.Find(name1), value1),
            new(HumidAirNames.Find(name2), value2),
            new(HumidAirNames.Find(name3), value3),
        ];
        HumidAirProperty wanted = HumidAirNames.Find(output);
        if (inputs.Any(input => input.Property == wanted))
        {
            return inputs.First(input => input.Property == wanted).Value;
        }

        KnownValue[] others = [.. inputs.Where(input => input.Property != HumidAirProperty.Pressure)];
        if (others.Length != 2)
        {
            throw new UnsupportedInputException(
                $"Exactly one of the inputs '{name1}', '{name2}' and '{name3}' must be the pressure 'P'.");
        }

        double pressure = inputs.Single(input => input.Property == HumidAirProperty.Pressure).Value;
        return HumidAirState.At(
            pressure,
            others[0].Property, others[0].Value,
            others[1].Property, others[1].Value,
            Configuration.CheckPropertyLimits)[wanted];
    }

    /// <summary>
    /// Like <see cref="HAPropsSI"/>, but returns false instead of throwing when the value cannot be calculated.
    /// </summary>
    /// <param name="output">The wanted property.</param>
    /// <param name="name1">Name of the first known property.</param>
    /// <param name="value1">Its value.</param>
    /// <param name="name2">Name of the second known property.</param>
    /// <param name="value2">Its value.</param>
    /// <param name="name3">Name of the third known property.</param>
    /// <param name="value3">Its value.</param>
    /// <param name="value">The result, or 0 when the function returns false.</param>
    public static bool TryHAPropsSI(
        string output, string name1, double value1, string name2, double value2, string name3, double value3,
        out double value) =>
        TryCalculate(() => HAPropsSI(output, name1, value1, name2, value2, name3, value3), out value);
}
