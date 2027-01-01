namespace ReferenceComparison.Judging;

/// <summary>
/// Saturation at a given pressure or density, where the fitted curves of the original do not rise steadily with
/// temperature. The vapour pressure of propylene glycol, for example, falls between 213 and 217 K.
/// </summary>
internal static class UnsteadySaturation
{
    /// <summary>Relative. An ordinary solution fits a million times better.</summary>
    private const double LargestMismatch = 1e-6;

    private const int Bisections = 100;

    /// <summary>
    /// Whether the temperature that the original found has another pressure or density on its own curve.
    /// </summary>
    public static bool IsTemperatureWrong(Evidence evidence)
    {
        if (evidence.Fluid.IsPseudoPure || !evidence.Original.IsValue || evidence.Ask("T") is not { } temperature
            || Given(evidence.Inputs) is not var (name, value, quality))
        {
            return false;
        }

        double? found = evidence.For(name).AskAt(new Inputs("T", temperature, "Q", quality));
        return Math.Abs(found / value - 1 ?? 0) > LargestMismatch;
    }

    /// <summary>
    /// The same state from temperature and quality, for which the original needs no search. The temperature is found by
    /// bisection between the wrong one and the critical one.
    /// </summary>
    public static Question FromTemperature(Evidence evidence)
    {
        (string name, double value, double quality) = Given(evidence.Inputs)!.Value;
        double? DifferenceAt(double temperature) =>
            evidence.For(name).AskAt(new Inputs("T", temperature, "Q", quality)) - value;

        double low = evidence.Ask("T") ?? evidence.Fluid.MinimumTemperature;
        double high = evidence.Fluid.CriticalTemperature;
        double? atLow = DifferenceAt(low);
        for (int i = 0; i < Bisections; i++)
        {
            double middle = (low + high) / 2;
            (low, high) = DifferenceAt(middle) * atLow > 0 ? (middle, high) : (low, middle);
        }

        return evidence.Question.At(new Inputs("T", (low + high) / 2, "Q", quality));
    }

    /// <summary>
    /// The pressure or density and the quality, or null for other inputs. For a pure fluid there is no difference
    /// between the two kinds of quality.
    /// </summary>
    private static (string Name, double Value, double Quality)? Given(Inputs inputs)
    {
        string? name = new[] { "P", "Dmolar", "Dmass" }.FirstOrDefault(inputs.Has);
        string? quality = new[] { "Q", "Qmass" }.FirstOrDefault(inputs.Has);
        return name is null || quality is null ? null : (name, inputs.ValueOf(name), inputs.ValueOf(quality));
    }
}
