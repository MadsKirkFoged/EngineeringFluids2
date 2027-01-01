namespace ReferenceComparison.Judging;

/// <summary>
/// The viscosity of helium between 100 and 110 K, where the report has an average of two equations for the dilute gas: see 04-16.7
/// in docs/DIFFERENCES.md. The original takes the second equation alone. Both are written here once more, independently of our library.
/// </summary>
internal static class HeliumViscosity
{
    public static readonly DefectRule WithoutAverage = new(
        "04-16.7", "The viscosity of helium jumps at 100 K instead of changing from one equation to the other", IsConcerned)
    {
        RepairedValue = RightValue,
    };

    private const double EndOfFirstEquation = 100; // K
    private const double StartOfSecondEquation = 110; // K

    public static bool IsConcerned(Question question, double? temperature) =>
        question.Fluid == "Helium"
        && OutputKinds.IsTransport(question.Output)
        && temperature is > EndOfFirstEquation and < StartOfSecondEquation;

    /// <summary>What has to be added to the viscosity of the original, in Pa·s. It does not depend on the density.</summary>
    public static double Correction(double temperature)
    {
        const double PascalSecondsPerMicropoise = 1e-7;
        double shareOfFirstEquation = (StartOfSecondEquation - temperature) / (StartOfSecondEquation - EndOfFirstEquation);
        return shareOfFirstEquation * (Steward(temperature) - MaitlandAndSmith(temperature)) * PascalSecondsPerMicropoise;
    }

    private static bool IsConcerned(Evidence e) => IsConcerned(e.Question, TemperatureOf(e));

    private static double? TemperatureOf(Evidence e) => e.Ask("T") ?? e.AskUs("T");

    /// <summary>
    /// Returns the value of the original with the right viscosity. If it does not find the state from these inputs, it is the value
    /// of the state that the inputs were taken from. The conductivity does not depend on the viscosity at these temperatures.
    /// </summary>
    private static double? RightValue(Evidence e)
    {
        double? value = e.Original.ValueOrNull ?? e.KnownValue;
        double? correction = Correction(TemperatureOf(e) ?? double.NaN);
        return e.Question.Output switch
        {
            "viscosity" or "VISCOSITY" or "V" => value + correction,
            "Prandtl" or "PRANDTL" => value * (1 + correction / e.Ask("viscosity")), // It is proportional to the viscosity.
            _ => value,
        };
    }

    /// <summary>The first equation, for the cold gas, in µP.</summary>
    private static double Steward(double temperature)
    {
        double x = Math.Log(temperature);
        return Math.Exp(-0.135311743 / x + 1.00347841 + 1.20654649 * x - 0.149564551 * x * x + 0.012520841 * x * x * x);
    }

    /// <summary>The second equation, for the warm gas, in µP.</summary>
    private static double MaitlandAndSmith(double temperature) => 196 * Math.Pow(temperature, 0.71938)
        * Math.Exp(12.451 / temperature - 295.67 / (temperature * temperature) - 4.1249);
}
