using System.Globalization;

namespace CoolPropSharp.Tests.Transport;

/// <summary>One line of a table with values of a transport property.</summary>
/// <param name="Fluid">Name of the fluid.</param>
/// <param name="Temperature">Temperature in K.</param>
/// <param name="Input">The second input.</param>
/// <param name="InputValue">Value of the second input in SI units.</param>
/// <param name="Expected">Expected value, in the unit that the head of the table names.</param>
/// <param name="Tolerance">Accepted relative difference.</param>
public sealed record CheckValue(
    string Fluid, double Temperature, Property Input, double InputValue, double Expected, double Tolerance)
{
    /// <summary>Reads a table of this folder.</summary>
    public static IEnumerable<CheckValue> ReadTable(string fileName) => File
        .ReadLines(Path.Combine(AppContext.BaseDirectory, "Transport", fileName))
        .Where(line => line.Length > 0 && line[0] != '#')
        .Select(Parse);

    /// <summary>Returns the state that the line describes.</summary>
    /// <remarks>
    /// A correlation is a function of temperature and density. Some publications give check values at states where the
    /// equation of state used here has liquid and vapour. There the phase of the publication is imposed.
    /// </remarks>
    /// <param name="options">The models to use, or null for the default.</param>
    public PureFluidState CreateState(PureFluidOptions? options = null)
    {
        PureFluidModel fluid = CoolPropSharp.Fluid.LoadPure(Fluid, options);
        PureFluidState state = fluid.StateAt(Property.Temperature, Temperature, Input, InputValue);
        if (state.VapourQuality is not (> 0 and < 1))
        {
            return state;
        }

        bool isLiquid = state.MolarDensity > fluid.Constant(Property.CriticalMolarDensity);
        return fluid.StateAt(
            Property.Temperature, Temperature, Input, InputValue, isLiquid ? Phase.Liquid : Phase.Gas);
    }

    /// <summary>The name of the test in a list.</summary>
    public override string ToString() => $"{Fluid} at {Temperature} K, {Input} = {InputValue}";

    private static CheckValue Parse(string line)
    {
        string[] columns = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        double Number(int column) => double.Parse(columns[column], CultureInfo.InvariantCulture);
        Property input = columns[2] switch
        {
            "Dmass" => Property.MassDensity,
            "Dmolar" => Property.MolarDensity,
            "P" => Property.Pressure,
            "Q" => Property.MolarQuality,
            _ => throw new FormatException($"Unknown input {columns[2]}."),
        };
        return new CheckValue(columns[0], Number(1), input, Number(3), Number(4), Number(5));
    }
}
