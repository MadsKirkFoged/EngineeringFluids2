using ReferenceComparison.Libraries;

namespace ReferenceComparison.Judging;

/// <summary>
/// Viscosity and conductivity of dilute gases that the original takes from a corresponding state of a reference fluid.
/// The two conditions for that state say the same in a dilute gas. So many states fulfil them within the tolerance, or
/// none does.
/// </summary>
internal static class DiluteTransport
{
    /// <summary>As a part of the critical density.</summary>
    private const double HighestDensity = 0.1;

    /// <summary>Relative. How much the result may depend on which of the many states was found.</summary>
    private const double LargestScatter = 1e-5;

    /// <summary>Relative changes of the density that hardly change a dilute gas.</summary>
    private static readonly double[] s_shifts =
        [1e-7, -1e-7, 1e-6, -1e-6, 3e-6, -3e-6, 1e-5, -1e-5, 3e-5, -3e-5, 1e-4, -1e-4];

    /// <summary>Whether the original found no corresponding state.</summary>
    public static bool IsRefused(Evidence evidence) =>
        evidence.OnlyWeAnswer && IsDilute(evidence) && IsFailureOfSearch(evidence.Original);

    /// <summary>
    /// Whether both libraries found one, but not the same. The proof lies right beside the state: either the original
    /// finds none there, or its answers jump from one side of ours to the other.
    /// </summary>
    public static bool IsArbitrary(Evidence evidence)
    {
        if (!evidence.Original.IsValue || !evidence.Ours.IsValue || !IsDilute(evidence))
        {
            return false;
        }

        double temperature = evidence.Ask("T") ?? double.NaN;
        double density = evidence.Ask("Dmolar") ?? double.NaN;
        Answer[] beside = [.. s_shifts.Select(shift => evidence.OriginalLibrary.Ask(evidence.Question.At(
            new Inputs("T", temperature, "Dmolar", density * (1 + shift), "gas"))))];
        double[] values = [.. beside.Where(answer => answer.IsValue).Select(answer => answer.Value)];

        double ourValue = evidence.Ours.Value;
        bool isOursBetween = values.Any(value => value <= ourValue) && values.Any(value => value >= ourValue);
        bool isClose = Math.Abs(ourValue / evidence.Original.Value - 1) <= LargestScatter;
        return isOursBetween || (isClose && beside.Any(IsFailureOfSearch));
    }

    private static bool IsDilute(Evidence evidence) =>
        OutputKinds.IsTransport(evidence.Question.Output)
        && evidence.Ask("Dmolar") < HighestDensity * evidence.Fluid.CriticalMolarDensity;

    private static bool IsFailureOfSearch(Answer answer) =>
        !answer.IsValue
        && (answer.Message.Contains("Not able to get a solution", StringComparison.Ordinal)
            || answer.Message.Contains("conformal_state_solver took too many iterations", StringComparison.Ordinal));
}
