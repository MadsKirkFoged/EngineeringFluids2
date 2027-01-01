using System.Text.RegularExpressions;

namespace ReferenceComparison.Judging;

/// <summary>Proven errors of the original in its model of incompressible liquids.</summary>
internal static partial class IncompressibleDefects
{
    private const double ReferenceTemperature = 293.15;

    public static readonly DefectRule[] All =
    [
        new("Ends of a liquid", "The end of a range is refused if its temperature has a rounding error, and the start of the vapour pressure always",
            e => e.OnlyWeAnswer && ValueInsideOfRange(e) is not null)
        {
            RepairedValue = ValueInsideOfRange,
        },
        new("07-A10.1", "The freezing point of ExampleSecCool is not a number", IsFreezingPointOfExample)
        {
            RefusalIsRight = true,
        },
        new("07-A10.4", "Derivatives at constant enthalpy or entropy are zero, and others are missing", e =>
            ConstantOf(e.Question.Output) is { } constant
            && (e.OnlyWeAnswer || constant is "Hmass" or "Smass"))
        {
            RepairedValue = DerivativeFromDifferences,
        },
        new("07-A10.7", "A viscosity or conductivity is negative", e =>
            e.OnlyOriginalAnswers && e.Question.Output is "conductivity" or "viscosity" or "Prandtl" && e.Original.Value <= 0)
        {
            RefusalIsRight = true,
        },
        new("07-A10.6", "Entropy has a wrong zero when the reference state lies outside of the data", IsWrongZero)
        {
            HasSeveralSolutions = true,
            RefusalIsRight = true,
        },
        new("07-A10.2", "States are not found when the curve of the property bends back", IsMissedState)
        {
            HasSeveralSolutions = true,
            RepairedValue = e => IsEntropy(e.Question.Output) && HasWrongZero(e)
                ? null
                : ValueAtOurTemperature(e, e.Question.Output),
        },
    ];

    [GeneratedRegex(@"^d\((?<of>\w+)\)/d\((?<by>\w+)\)\|(?<constant>\w+)$")]
    private static partial Regex Derivative();

    private static string? ConstantOf(string output) =>
        Derivative().Match(output) is { Success: true } match ? match.Groups["constant"].Value : null;

    /// <summary>What the original answers a billionth of a kelvin warmer or colder, or null if it refuses this too.</summary>
    private static double? ValueInsideOfRange(Evidence e)
    {
        const double Rounding = 1e-9; // K
        if (!e.Inputs.Has("T"))
        {
            return null;
        }

        double? At(double temperature) => e.AskAt(e.Inputs.Name1 == "T"
            ? e.Inputs with { Value1 = temperature }
            : e.Inputs with { Value2 = temperature });
        double temperature = e.Inputs.ValueOf("T");
        return At(temperature + Rounding) ?? At(temperature - Rounding);
    }

    /// <summary>
    /// We know the freezing point, and refuse what the original calculates below it. At a pressure near zero the
    /// original does find a freezing point, but a wrong one, because it uses the pressure as concentration.
    /// </summary>
    private static bool IsFreezingPointOfExample(Evidence e)
    {
        if (!e.Question.Fluid.Contains("::ExampleSecCool", StringComparison.Ordinal))
        {
            return false;
        }

        return e.OnlyOriginalAnswers
            ? e.Ask("T") < e.AskUs("T_freeze")
            : e.OnlyWeAnswer
                && (e.Question.Output == "T_freeze" || (e.Inputs.Are("T", "P") && e.Inputs.ValueOf("P") < 1));
    }

    /// <summary>
    /// Whether the entropies of both libraries differ by the same amount at another state. The amount itself cannot be
    /// checked here, because the original refuses its own reference state. Unit tests do that.
    /// </summary>
    private static bool IsWrongZero(Evidence e)
    {
        if (!HasWrongZero(e) || e.Inputs.Has("Smass"))
        {
            return HasWrongZero(e);
        }

        var elsewhere = new Inputs("T", e.Fluid.MaximumTemperature, "P", e.Fluid.MaximumPressure);
        double? OursAt(Inputs inputs) => e.OurLibrary.Ask(e.Question.At(inputs)).ValueOrNull;
        double? difference = e.Original.Value - e.Ours.Value;
        double? otherDifference = e.AskAt(elsewhere) - OursAt(elsewhere);

        // The wrong zero may be as large as 1e11, which leaves few digits for the rest.
        double accepted = 1e-6 + 1e-14 * Math.Abs(e.Original.Value);
        return IsEntropy(e.Question.Output) && Math.Abs(difference - otherDifference ?? double.NaN) <= accepted;
    }

    private static bool HasWrongZero(Evidence e) =>
        e.Fluid.MinimumTemperature > ReferenceTemperature || e.Fluid.MaximumTemperature < ReferenceTemperature;

    private static bool IsEntropy(string output) => output is "Smass" or "S";

    /// <summary>
    /// Whether the original refuses, although its own equations confirm that our state has the given property. If both
    /// find a state, but not the same one, this is no defect: we should return that of the original.
    /// </summary>
    private static bool IsMissedState(Evidence e)
    {
        const double SameValue = 1e-9;
        string? given = new[] { "Dmass", "Hmass", "Smass" }.FirstOrDefault(e.Inputs.Has);
        return e.OnlyWeAnswer && given is not null && e.Inputs.Has("P")
            && ValueAtOurTemperature(e, given) is { } value
            && Math.Abs(value - e.Inputs.ValueOf(given)) <= SameValue * Math.Abs(value);
    }

    private static double? ValueAtOurTemperature(Evidence e, string output) =>
        e.AskUs("T") is { } temperature
            ? e.For(output).AskAt(new Inputs("T", temperature, "P", e.Inputs.ValueOf("P")))
            : null;

    /// <summary>
    /// A derivative from differences of enthalpies and from the slope of the density, both of the original. The entropy
    /// follows from ds = (dh - v dp) / T, so that its wrong zero does no harm.
    /// </summary>
    private static double? DerivativeFromDifferences(Evidence e)
    {
        const double Kelvin = 0.05;
        const double Megapascal = 1e6;
        (double temperature, double pressure) = (e.Inputs.ValueOf("T"), e.Inputs.ValueOf("P"));
        double Enthalpy(double t, double p) => e.For("Hmass").AskAt(new Inputs("T", t, "P", p)) ?? double.NaN;
        double Difference(double distance) =>
            Enthalpy(temperature + distance, pressure) - Enthalpy(temperature - distance, pressure);

        double density = e.Ask("Dmass") ?? double.NaN;
        double heating = (8 * Difference(Kelvin) - Difference(2 * Kelvin)) / (12 * Kelvin);
        double compression =
            (Enthalpy(temperature, pressure + Megapascal) - Enthalpy(temperature, pressure)) / Megapascal;

        (double PerKelvin, double PerPascal) SlopesOf(string property) => property switch
        {
            "T" => (1, 0),
            "P" => (0, 1),
            "Dmass" => (e.Ask("d(Dmass)/d(T)|P") ?? double.NaN, 0),
            "Hmass" => (heating, compression),
            _ => (heating / temperature, (compression - 1 / density) / temperature),
        };

        Match names = Derivative().Match(e.Question.Output);
        (double PerKelvin, double PerPascal) constant = SlopesOf(names.Groups["constant"].Value);
        double ChangeOf((double PerKelvin, double PerPascal) slopes) =>
            slopes.PerKelvin * constant.PerPascal - slopes.PerPascal * constant.PerKelvin;

        double result = ChangeOf(SlopesOf(names.Groups["of"].Value)) / ChangeOf(SlopesOf(names.Groups["by"].Value));
        return double.IsFinite(result) ? result : null;
    }
}
