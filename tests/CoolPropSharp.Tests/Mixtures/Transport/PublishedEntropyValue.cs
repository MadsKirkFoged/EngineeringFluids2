using System.Collections.Immutable;
using System.Globalization;
using CoolPropSharp.Data;
using CoolPropSharp.Mixtures.Transport;

namespace CoolPropSharp.Tests.Mixtures.Transport;

/// <summary>One line of a table of this folder: a value with the density and the entropy that the authors used for it.</summary>
/// <param name="Names">Names of the components in the publication.</param>
/// <param name="MolarMasses">In kg/mol.</param>
/// <param name="Composition">The mole fractions.</param>
/// <param name="Temperature">In K.</param>
/// <param name="Density">In kg/m³, as it is printed.</param>
/// <param name="Entropy">Residual entropy in J/(mol·K), as it is printed.</param>
/// <param name="Printed">The calculated value, as it is printed.</param>
public sealed record PublishedEntropyValue(
    string[] Names,
    double[] MolarMasses,
    Composition Composition,
    double Temperature,
    string Density,
    string Entropy,
    string Printed)
{
    private const double GasConstant = 8.31446261815324;

    /// <summary>Reads a table of this folder.</summary>
    public static IEnumerable<object[]> ReadTable(string fileName) => File
        .ReadLines(Path.Combine(AppContext.BaseDirectory, "Mixtures", "Transport", fileName))
        .Where(line => line.Length > 0 && line[0] != '#')
        .Select(line => new object[] { Parse(line) });

    /// <summary>
    /// Calculates the value and how much it can change because the inputs are rounded, together with the rounding of the printed value.
    /// </summary>
    /// <param name="unit">The unit of the printed value.</param>
    /// <param name="valueOf">Calculates from the method, the temperature, the molar density and the reduced entropy.</param>
    internal (double Value, double Tolerance) Calculate(
        double unit, Func<EntropyScaling, double, double, double, double> valueOf)
    {
        EntropyScaling scaling = CreateScaling();
        double molarMass = Composition.Average(i => MolarMasses[i]);
        double At(double density, double entropy) =>
            valueOf(scaling, Temperature, density / molarMass, -entropy / GasConstant) / unit;

        double value = At(Number(Density), Number(Entropy));
        double tolerance = Rounding(Printed)
            + Math.Abs(At(Number(Density) + Rounding(Density), Number(Entropy)) - value)
            + Math.Abs(At(Number(Density), Number(Entropy) - Rounding(Entropy)) - value);
        return (value, tolerance);
    }

    /// <summary>The printed value as a number.</summary>
    public double Expected => Number(Printed);

    /// <summary>The name of the test in a list.</summary>
    public override string ToString() => $"{string.Join('+', Names)} at {Temperature} K";

    /// <summary>
    /// The method only needs names and molar masses here. Some fluids of the tables are not in the library, so another one lends the
    /// rest of its data.
    /// </summary>
    private EntropyScaling CreateScaling()
    {
        FluidData lender = FluidLibrary.Shipped.Find("Methane");
        return new EntropyScaling([.. Names.Select((name, i) => new EntropyScalingFluid(lender with
        {
            Identity = lender.Identity with { Name = name, RefpropName = name },
            EquationOfState = lender.EquationOfState with { MolarMass = MolarMasses[i] },
        })
        {
            // The viscosity cancels out in the conductivity of a single gas, but some fluids have no parameters for it.
            OwnDiluteViscosity = EntropyScalingTables.Viscosity.Names.Contains(name) ? null : _ => 1e-5,
        })]);
    }

    /// <summary>Reads one line of a table.</summary>
    public static PublishedEntropyValue Parse(string line)
    {
        string[] columns = line.Split(' ');
        string[] names = columns[0].Split('+');
        double first = Number(columns[2]);
        return new PublishedEntropyValue(
            names,
            [.. columns[1].Split('+').Select(mass => Number(mass) / 1000)],
            names.Length == 1 ? new Composition(1.0) : new Composition(first, 1 - first),
            Number(columns[3]),
            columns[4],
            columns[5],
            columns[6]);
    }

    private static double Number(string text) => double.Parse(text, CultureInfo.InvariantCulture);

    /// <summary>Half a unit of the last printed digit.</summary>
    private static double Rounding(string text)
    {
        int point = text.IndexOf('.', StringComparison.Ordinal);
        return 0.5 * Math.Pow(10, point < 0 ? 0 : point + 1 - text.Length);
    }
}
