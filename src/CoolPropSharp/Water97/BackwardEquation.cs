using CoolPropSharp.Data.Reading;

namespace CoolPropSharp.Water97;

/// <summary>
/// An equation that gives a property directly from two others which the equations of the regions can only give in the
/// opposite direction: z = z*·[sum of n·(x/x* + a)^I·(±(y/y* + b))^J]^c.
/// </summary>
internal sealed class BackwardEquation
{
    // The publications count in MPa, kJ/kg and kJ/(kg·K). This class converts the reference values to SI units.
    private const double Pascal = 1e6;
    private const double Joule = 1e3;
    private const double Kelvin = 1;

    public required double ResultScale { get; init; }
    public required double FirstScale { get; init; }
    public required double FirstShift { get; init; }
    public required double SecondScale { get; init; }
    public required double SecondShift { get; init; }

    /// <summary>-1 in the few equations whose second factor is (constant - y) instead of (y - constant).</summary>
    public required double SecondSign { get; init; }

    /// <summary>The exponents of the first factor are multiples of 1/4 in one table and integers elsewhere.</summary>
    public required double StepOfI { get; init; }

    public required int Exponent { get; init; }
    public required PowerSum Sum { get; init; }

    /// <summary>Reads the equations T(p, h) of all subregions, or T(p, s) when the second variable is "s*".</summary>
    public static Dictionary<string, BackwardEquation> ReadTemperatures(string file, string second) =>
        WaterCoefficients.ReadNamed(file, "equations", node => Read(node, ("T*", Kelvin), ("p*", Pascal), second));

    /// <summary>Reads the equations T(h, s).</summary>
    public static Dictionary<string, BackwardEquation> ReadTemperaturesFromEnthalpyAndEntropy() =>
        WaterCoefficients.ReadNamed(
            "temperature-from-enthalpy-and-entropy",
            "equations",
            node => Read(node, ("T*", Kelvin), ("h*", Joule), "s*"));

    /// <summary>Reads the equations p(h, s) of all subregions.</summary>
    public static Dictionary<string, BackwardEquation> ReadPressures() =>
        WaterCoefficients.ReadNamed(
            "pressure-from-enthalpy-and-entropy",
            "equations",
            node => Read(node, ("p*", Pascal), ("h*", Joule), "s*"));

    /// <summary>Returns the result in SI units. The arguments are in SI units, too.</summary>
    public double At(double first, double second)
    {
        double x = first / FirstScale + FirstShift;
        double y = SecondSign * (second / SecondScale + SecondShift);
        double sum = Sum.At(StepOfI == 1 ? x : Math.Pow(x, StepOfI), y);
        return ResultScale * IntegerPower.Of(sum, Exponent);
    }

    private static BackwardEquation Read(
        DataNode node, (string Name, double Unit) result, (string Name, double Unit) first, string second) => new()
        {
            ResultScale = node.Number(result.Name) * result.Unit,
            FirstScale = node.Number(first.Name) * first.Unit,
            FirstShift = node.Number("a"),
            SecondScale = node.Number(second) * Joule,
            SecondShift = node.Number("b"),
            SecondSign = node.OptionalNumber("sign") ?? 1,
            StepOfI = node.OptionalNumber("step of I") ?? 1,
            Exponent = (int)(node.OptionalNumber("c") ?? 1),
            Sum = PowerSum.Read(node, "terms", node.OptionalNumber("step of I") ?? 1),
        };
}
