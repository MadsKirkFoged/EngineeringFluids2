using ReferenceComparison.Libraries;

namespace ReferenceComparison.Judging;

/// <summary>A state in the variables of the equation of state, where no search is needed.</summary>
/// <param name="Temperature">In K.</param>
/// <param name="MolarDensity">In mol/m3.</param>
internal sealed record FluidPoint(double Temperature, double MolarDensity)
{
    /// <summary>
    /// Two solvers have found the same state when they agree this well. Otherwise there are two solutions.
    /// </summary>
    private const double SameTemperature = 1e-6;

    /// <summary>Looser than for temperature, because near the critical point the density is very sensitive.</summary>
    private const double SameDensity = 1e-4;

    /// <summary>
    /// In Pa. In a liquid the pressure is a small difference between terms that are each about as large as rho R T.
    /// </summary>
    public double SizeOfTermsInPressure => MolarDensity * 8.314 * Temperature;

    public bool IsSameAs(FluidPoint other) =>
        Math.Abs(Temperature / other.Temperature - 1) <= SameTemperature
        && Math.Abs(MolarDensity / other.MolarDensity - 1) <= SameDensity;

    /// <summary>The state to which a library was led by a question, or null when it refuses.</summary>
    public static FluidPoint? FoundBy(ILibrary library, Question question)
    {
        Answer temperature = library.Ask(question.For("T"));
        Answer density = library.Ask(question.For("Dmolar"));
        return temperature.IsValue && density.IsValue ? new FluidPoint(temperature.Value, density.Value) : null;
    }
}

/// <summary>Measures how well a state fits to the values that were asked for.</summary>
internal sealed class StateCheck(Tolerances tolerances)
{
    /// <summary>
    /// How far the properties of a state are from the values that were asked for, relative to their size. Smaller is
    /// better.
    /// </summary>
    /// <param name="library">Supplies the equations.</param>
    /// <param name="question">The inputs that were asked for.</param>
    /// <param name="atState">The same question in variables that need no search.</param>
    /// <param name="state">The state itself.</param>
    public double Mismatch(ILibrary library, Question question, Question atState, FluidPoint state)
    {
        Inputs wanted = question.Inputs;
        return Math.Max(MismatchOf(wanted.Name1, wanted.Value1), MismatchOf(wanted.Name2, wanted.Value2));

        double MismatchOf(string name, double value)
        {
            Answer found = library.Ask(atState.For(name));
            return found.IsValue
                ? Math.Abs(found.Value - value) / Math.Max(Math.Abs(value), SizeOfRounding(name))
                : double.PositiveInfinity;
        }

        double SizeOfRounding(string name) => name == "P"
            ? state.SizeOfTermsInPressure
            : tolerances.For(question.For(name)).NaturalSize;
    }
}
