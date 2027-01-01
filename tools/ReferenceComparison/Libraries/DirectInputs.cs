namespace ReferenceComparison.Libraries;

/// <summary>
/// Describes a state that is already known by temperature and density, the variables of the equations of state. The
/// original then evaluates its equations directly, without searching for anything.
/// </summary>
internal static class DirectInputs
{
    private const string AnyMixture = "twophase";

    /// <param name="original">The original library.</param>
    /// <param name="question">The question that led to the state; its answer tells the phase.</param>
    /// <param name="temperature">Temperature of the state in K.</param>
    /// <param name="molarDensity">Density of the state in mol/m3.</param>
    public static Inputs For(ILibrary original, Question question, double temperature, double molarDensity)
    {
        // Close to saturation the original would otherwise take the density for one of a two-phase mixture, because
        // its fitted saturation densities differ slightly from the equation of state.
        // For most inputs it ignores a phase that was imposed wrongly. So "twophase" may have led to a single phase,
        // and it finds a real mixture without help.
        string? phase = question.Inputs.ImposedPhase is null or AnyMixture
            ? PhaseName(original.Ask(question.For("Phase")))
            : question.Inputs.ImposedPhase;
        return new Inputs("T", temperature, "Dmolar", molarDensity, phase);
    }

    /// <summary>The name for imposing a phase, or null when it is neither liquid nor gas.</summary>
    public static string? PhaseName(Answer phase) => phase.ValueOrNull switch
    {
        Phases.Liquid => "liquid",
        Phases.Gas => "gas",
        _ => null,
    };
}
