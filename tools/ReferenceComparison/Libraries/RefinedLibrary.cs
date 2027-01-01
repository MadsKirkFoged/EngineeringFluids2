namespace ReferenceComparison.Libraries;

/// <summary>
/// The original with a more exact solver: it improves the state found by the original until that matches the inputs
/// as well as double precision allows. Our library may do the same, and the comparison must not count that as an error.
/// </summary>
internal sealed class RefinedLibrary(ILibrary original) : ILibrary
{
    /// <summary>Newton's method doubles the number of right digits, and the original starts with 8 or more.</summary>
    private const int Improvements = 3;

    public Answer Ask(Question question)
    {
        Answer unrefined = original.Ask(question);
        return unrefined.IsValue && CanBeImproved(question) && Refine(question) is { } state
            ? original.Ask(question.At(state))
            : unrefined;
    }

    private bool CanBeImproved(Question question)
    {
        // Interpolated values are what they are. A better state would only show how inexact the tables are.
        if (TableFluid.IsTable(question.Fluid))
        {
            return false;
        }

        double? Get(string output) => original.Ask(question.For(output)).ValueOrNull;

        // Going back from density to pressure loses many digits in a liquid. This output divides by the pressure.
        bool isSpoiledByPressure =
            question.Output == "isentropic_expansion_coefficient" && question.Inputs.Has("P");

        // With this phase the original returns wrong states, see 03-12.4. Newton's method needs a good start.
        bool mayBeWrong = question.Inputs.ImposedPhase == "twophase";

        // The critical point is returned exactly as tabulated, not searched for.
        bool isCriticalPoint = Get("Phase") is Phases.CriticalPoint;

        return !question.Inputs.Are("T", "Dmolar")
            && !question.Inputs.Has(question.Output)
            && question.Output is not ("Phase" or "Q")
            && !mayBeWrong
            && Get("Q") is -1
            && !isSpoiledByPressure
            && !isCriticalPoint;
    }

    private Inputs? Refine(Question question)
    {
        double? temperature = original.Ask(question.For("T")).ValueOrNull;
        double? density = original.Ask(question.For("Dmolar")).ValueOrNull;
        for (int i = 0; i < Improvements; i++)
        {
            if (temperature is not { } currentTemperature || density is not { } currentDensity)
            {
                return null;
            }

            (temperature, density) = Improve(question, currentTemperature, currentDensity);
        }

        return temperature is { } t && density is { } d
            ? DirectInputs.For(original, question, t, d)
            : null;
    }

    /// <summary>One step of Newton's method for two equations: both properties have to match the inputs.</summary>
    private (double? Temperature, double? Density) Improve(Question question, double temperature, double density)
    {
        Inputs wanted = question.Inputs;
        Question here = question.At(DirectInputs.For(original, question, temperature, density));

        double? Get(string output) => original.Ask(here.For(output)).ValueOrNull;

        double? error1 = Get(wanted.Name1) - wanted.Value1;
        double? error2 = Get(wanted.Name2) - wanted.Value2;
        double? slope1T = Get($"d({wanted.Name1})/d(T)|Dmolar");
        double? slope1D = Get($"d({wanted.Name1})/d(Dmolar)|T");
        double? slope2T = Get($"d({wanted.Name2})/d(T)|Dmolar");
        double? slope2D = Get($"d({wanted.Name2})/d(Dmolar)|T");

        double? determinant = slope1T * slope2D - slope1D * slope2T;
        return (
            temperature - (error1 * slope2D - slope1D * error2) / determinant,
            density - (slope1T * error2 - error1 * slope2T) / determinant);
    }
}
