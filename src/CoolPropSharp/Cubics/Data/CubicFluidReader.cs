using System.Collections.Immutable;
using CoolPropSharp.Data.Reading;

namespace CoolPropSharp.Cubics;

/// <summary>Reads fluids for cubic equations from JSON, in the format of <c>all_cubic_fluids.json</c>.</summary>
internal static class CubicFluidReader
{
    /// <summary>All fluids of the file.</summary>
    /// <param name="json">One fluid or a list.</param>
    /// <param name="source">Name of the file for error messages.</param>
    /// <exception cref="InvalidFluidDataException">Something is missing or impossible.</exception>
    public static ImmutableArray<CubicFluid> ReadAll(string json, string source) =>
        [.. DataNode.ParseAll(json, source).Select(Read)];

    private static CubicFluid Read(DataNode fluid)
    {
        CubicFluid result = ReadWithoutIdealGas(fluid);
        return result with
        {
            Aliases = fluid.Has("aliases") ? fluid.Texts("aliases") : [],
            CasNumber = fluid.OptionalText("CAS"),
            IdealGas = ReadIdealGas(fluid),
        };
    }

    /// <summary>
    /// Reads the constants of the equation. The files of UNIFAC components have them under the same names.
    /// </summary>
    /// <remarks>The limits only detect wrong units. They are those of the original.</remarks>
    public static CubicFluid ReadWithoutIdealGas(DataNode fluid) => new()
    {
        Name = fluid.Text("name"),
        CriticalTemperature = NumberUpTo(fluid, "Tc", 20_000),
        CriticalPressure = NumberUpTo(fluid, "pc", 500e6),
        MolarMass = NumberUpTo(fluid, "molemass", 1),
        AcentricFactor = fluid.Number("acentric") is >= -10 and <= 10 and var acentric
            ? acentric
            : throw fluid.Error("\"acentric\" must be between -10 and 10"),
        Attraction = fluid.IsObject("alpha") ? ReadAttraction(fluid.Child("alpha")) : new SoaveAttraction(),
    };

    /// <summary>Reads the ideal gas, or returns null when the file does not have it.</summary>
    /// <remarks>
    /// An empty list has no heat capacity either. A critical density of zero means, as in the original, that it is not known.
    /// </remarks>
    public static CubicIdealGas? ReadIdealGas(DataNode fluid)
    {
        if (!fluid.Has("alpha0"))
        {
            return null;
        }

        ImmutableArray<DataNode> terms = fluid.Children("alpha0");
        if (terms.IsEmpty)
        {
            return null;
        }

        double? criticalDensity = fluid.OptionalNumber("rhomolarc") is > 0 and var known ? known : null;
        return new CubicIdealGas(HelmholtzTermReader.ReadIdealGasTerms(terms), fluid.Number("Tc"), criticalDensity);
    }

    private static double NumberUpTo(DataNode fluid, string name, double largest)
    {
        double value = fluid.Number(name);
        return value > 0 && value <= largest
            ? value
            : throw fluid.Error($"\"{name}\" must be positive and not larger than {largest}, but is {value}");
    }

    private static CubicAttraction ReadAttraction(DataNode alpha)
    {
        string type = alpha.Text("type");
        if (type == "default")
        {
            return new SoaveAttraction();
        }

        if (alpha.Numbers("c") is not [var first, var second, var third])
        {
            throw alpha.Error("\"c\" must have three numbers");
        }

        return type switch
        {
            "Twu" => new TwuAttraction(first, second, third),
            "Mathias-Copeman" or "MathiasCopeman" => new MathiasCopemanAttraction(first, second, third),
            _ => throw alpha.Error($"\"{type}\" is not a known type of alpha function"),
        };
    }
}
