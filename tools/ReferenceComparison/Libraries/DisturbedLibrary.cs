using ReferenceComparison.Sampling;
using ReferenceComparison.Suites;

namespace ReferenceComparison.Libraries;

/// <summary>
/// The original with errors added on purpose, one of every kind the comparison has to find. It takes the place of our
/// library in the self-test.
/// </summary>
/// <param name="original">Where the answers come from.</param>
/// <param name="ours">
/// The same for tables. So many states of the original are wrong there that errors on top of them would show nothing.
/// </param>
internal sealed class DisturbedLibrary(ILibrary original, ILibrary ours) : ILibrary
{
    /// <summary>
    /// Errors of tables are larger than those of equations, so the errors on purpose have to be larger too. The shares that must
    /// be found refer to states for which the original has our answer. Many of these states are chosen on the saturation curve
    /// or beside it. There the heat capacity jumps, a slightly different density may be the right one, and a vapour may as well
    /// be called boiling.
    /// </summary>
    private static readonly Disturbance[] s_ofTables =
    [
        // Beside the saturation curve, small grids have errors of 0.4 % themselves. That is as much as a tenth of a column.
        new("the search in a grid ends a tenth of a column beside the right place",
            q => IsGrid(q) && q.Inputs.Are("P", "Umolar"),
            (q, original) => AnswerBeside(q, original, factorOfTemperature: 1 + 0.1 / ColumnsPerTemperature, factorOfPressure: 1),
            SmallestShareFound: 0.8),

        // The heat capacities of a thin gas do not depend on the pressure, so they are the same in all rows.
        new("the search in a grid ends in the neighbouring row",
            q => IsGrid(q) && q.Inputs.Are("Smolar", "T") && q.Output is not ("Cpmolar" or "Cpmass" or "Cvmolar" or "Cvmass"),
            (q, original) => AnswerBeside(q, original, factorOfTemperature: 1, factorOfPressure: FactorOfNextRow),
            SmallestShareFound: 0.8),

        new("the density from a grid is wrong in the 5th digit",
            q => IsGrid(q) && q.Output == "Dmolar",
            (q, original) => Scale(original.Ask(q), 1 + 1e-4)),

        new("a derivative from a grid is wrong by 0.2 %",
            q => IsGrid(q) && q.Output == "Cpmolar",
            (q, original) => Scale(original.Ask(q), 1 + 2e-3),
            SmallestShareFound: 0.7),

        new("the density per kilogram from a grid is wrong by 1 %",
            q => IsGrid(q) && q.Output == "Dmass",
            (q, original) => Scale(original.Ask(q), 1.01)),

        new("a derivative per kilogram from a grid is wrong by 10 %",
            q => IsGrid(q) && q.Output == "Cpmass",
            (q, original) => Scale(original.Ask(q), 1.1)),

        new("a grid is searched for a density that is wrong by 1 %",
            q => IsGrid(q) && q.Inputs.Are("Dmolar", "P") && q.Output == "Hmolar",
            (q, original) => original.Ask(q.At(q.Inputs with { Value1 = 1.01 * q.Inputs.Value1 })),
            SmallestShareFound: 0.7),

        new("the density from a surface is wrong by 1 %",
            q => IsSurface(q) && q.Output == "Dmolar",
            (q, original) => Scale(original.Ask(q), 1.01)),

        new("the entropy from a surface is wrong by 1 J/(mol K)",
            q => IsSurface(q) && q.Output == "Smolar",
            (q, original) => original.Ask(q) is { IsValue: true } entropy ? Answer.Of(entropy.Value + 1) : original.Ask(q)),

        new("the phase from a table is confused",
            q => TableFluid.IsTable(q.Fluid) && q.Output == "Phase",
            (q, original) => original.Ask(q) is { IsValue: true } phase ? Answer.Of(phase.Value + 1) : original.Ask(q),
            SmallestShareFound: 0.75),

        new("a property is missing in a table",
            q => TableFluid.IsTable(q.Fluid) && q.Output == "Smass",
            (_, _) => Answer.Refused("not implemented")),

        new("a table has a viscosity where there is none",
            q => TableFluid.IsTable(q.Fluid) && q.Output == "viscosity",
            (q, original) => original.Ask(q) is { IsValue: true } value ? value : Answer.Of(1e-3),
            SmallestShareFound: 0.8),

        new("a table has NaN instead of an error",
            q => TableFluid.IsTable(q.Fluid) && q.Output == "Prandtl",
            (q, original) => original.Ask(q) is { IsValue: true } value ? value : Answer.Of(double.NaN)),
    ];

    /// <summary>The columns of a small grid between absolute zero and any temperature near the critical one, about.</summary>
    private const double ColumnsPerTemperature = 25;

    /// <summary>The pressures in the rows of a small grid grow by about this factor.</summary>
    private const double FactorOfNextRow = 1.2;

    private static readonly Disturbance[] s_ofEquations =
    [
        new("the volume of humid air is wrong in the 7th digit",
            q => FluidCatalog.IsHumidAir(q.Fluid) && (q.Output == "V" || q.Inputs.Has("V")),
            (q, original) => q.Output == "V" ? Scale(original.Ask(q), 1 + 1e-7) : original.Ask(q)),

        new("the heat capacity of an incompressible liquid is wrong in the 8th digit",
            q => q.Output == "Cpmass" && FluidCatalog.IsLiquid(q.Fluid),
            (q, original) => Scale(original.Ask(q), 1 + 1e-8)),

        // Around the critical point the original knows it only to 7 digits.
        new("the heat capacity of IF97 water is wrong in the 6th digit",
            q => q.Output == "Cpmass" && q.Fluid == WaterFormulationsSuite.Industrial,
            (q, original) => Scale(original.Ask(q), 1 + 1e-6)),

        new("a property is wrong in the 8th digit",
            q => q.Output == "Cvmolar",
            (q, original) => Scale(original.Ask(q), 1 + 1e-8)),

        new("a constant is wrong in the 9th digit",
            q => q.Output == "acentric",
            (q, original) => Scale(original.Ask(q), 1 + 1e-9)),

        // The cold gases of this suite are extremely thin, down to 1e-4 Pa. One derivative in seven is zero there except for
        // rounding, and an error of it has no meaning.
        new("a second derivative of a cubic equation is wrong in the 7th digit",
            q => IsSecondDerivative(q) && IsCubic(q.Fluid),
            (q, original) => Scale(original.Ask(q), 1 + 1e-7),
            SmallestShareFound: 0.8),

        new("a second derivative is wrong in the 7th digit",
            IsSecondDerivative,
            (q, original) => Scale(original.Ask(q), 1 + 1e-7)),

        new("a mixture boils at a pressure that is wrong in the 5th digit",
            q => IsMixture(q.Fluid) && q.Output == "P" && q.Inputs.HasQuality,
            (q, original) => Scale(original.Ask(q), 1 + 1e-5)),

        new("the enthalpy of liquid and vapour together is wrong by 100 J/mol",
            q => IsMixture(q.Fluid) && q.Output == "Hmolar" && !q.Inputs.HasDensity,
            (q, original) => original.Ask(q) is { IsValue: true } enthalpy ? Answer.Of(enthalpy.Value + 100) : original.Ask(q)),

        new("a mixture is found from an enthalpy that is wrong by 100 J/mol",
            q => IsMixture(q.Fluid) && q.Inputs.Are("Hmolar", "P"),
            (q, original) => original.Ask(q.At(q.Inputs with { Value1 = q.Inputs.Value1 + 100 }))),

        new("the phase is confused",
            q => q.Output == "Phase",
            (q, original) => original.Ask(q) is { IsValue: true } phase ? Answer.Of(phase.Value + 1) : original.Ask(q)),

        new("a property is missing",
            q => q.Output == "isobaric_expansion_coefficient",
            (_, _) => Answer.Refused("not implemented")),

        new("a property is given where it has no meaning",
            q => q.Output == "speed_of_sound" && !FluidCatalog.IsHumidAir(q.Fluid),
            (q, original) => original.Ask(q) is { IsValue: true } value ? value : Answer.Of(1_000)),

        new("a property crashes",
            q => q.Output == "PIP",
            (_, _) => Answer.Broken("threw IndexOutOfRangeException")),

        new("a property is NaN instead of an error",
            q => q.Output == "Prandtl",
            (q, original) => original.Ask(q) is { IsValue: true } value ? value : Answer.Of(double.NaN)),

        // The state is consistent in itself, but it does not match the inputs well. Only the solver is to blame. For mixtures,
        // the solver of the original is hardly better than this.
        new("a solver stops too early",
            q => q.Inputs.Are("Dmolar", "Umolar") && q.Output is "T" or "P" or "Smolar" && !IsMixture(q.Fluid),
            AnswerAtSlightlyWrongTemperature),
    ];

    /// <summary>All of them. The first one that concerns a question is used.</summary>
    public static readonly Disturbance[] Disturbances =
    [
        .. s_ofTables,
        .. s_ofEquations.Select(disturbance => disturbance with
        {
            Concerns = question => !TableFluid.IsTable(question.Fluid) && disturbance.Concerns(question),
        }),
    ];

    public Answer Ask(Question question)
    {
        ILibrary undisturbed = TableFluid.IsTable(question.Fluid) ? ours : original;
        return Disturbances.FirstOrDefault(disturbance => disturbance.Concerns(question)) is { } disturbance
            ? disturbance.Reply(question, undisturbed)
            : undisturbed.Ask(question);
    }

    private static bool IsGrid(Question question) =>
        TableFluid.IsTable(question.Fluid) && TableFluid.Parse(question.Fluid).IsGrid;

    private static bool IsSurface(Question question) => TableFluid.IsTable(question.Fluid) && !IsGrid(question);

    private static bool IsSecondDerivative(Question question) =>
        question.Output.StartsWith("d(d(", StringComparison.Ordinal);

    private static bool IsCubic(string fluid) =>
        fluid.StartsWith("SRK::", StringComparison.Ordinal) || fluid.StartsWith("PR::", StringComparison.Ordinal);

    private static bool IsMixture(string fluid) =>
        fluid.Contains('&') || fluid.EndsWith(".mix", StringComparison.OrdinalIgnoreCase);

    private static Answer Scale(Answer answer, double factor) =>
        answer.IsValue ? Answer.Of(answer.Value * factor) : answer;

    /// <summary>The answer for a single phase at another place in the grid. States with both phases are found without a grid.</summary>
    private static Answer AnswerBeside(Question question, ILibrary original, double factorOfTemperature, double factorOfPressure)
    {
        Answer quality = original.Ask(question.For("Q"));
        Answer temperature = original.Ask(question.For("T"));
        Answer pressure = original.Ask(question.For("P"));
        bool isInGrid = quality.ValueOrNull is not (>= 0 and <= 1) && temperature.IsValue && pressure.IsValue;
        return isInGrid
            ? original.Ask(question.At(new Inputs(
                "P", pressure.Value * factorOfPressure, "T", temperature.Value * factorOfTemperature)))
            : original.Ask(question);
    }

    private static Answer AnswerAtSlightlyWrongTemperature(Question question, ILibrary original)
    {
        Answer temperature = original.Ask(question.For("T"));
        if (!temperature.IsValue)
        {
            return temperature;
        }

        double wrongTemperature = temperature.Value * (1 + 1e-7);
        double density = question.Inputs.ValueOf("Dmolar");
        return original.Ask(question.At(new Inputs("T", wrongTemperature, "Dmolar", density)));
    }
}

/// <summary>One deliberate error.</summary>
/// <param name="Description">What is wrong.</param>
/// <param name="Concerns">Which questions are answered wrongly.</param>
/// <param name="Reply">The wrong answer.</param>
/// <param name="SmallestShareFound">
/// Some disturbances are smaller than the scatter of the original, mostly in second derivatives of dilute gases. Nobody can
/// find those, but they have to stay the exception. At least this share must be found.
/// </param>
internal sealed record Disturbance(
    string Description, Func<Question, bool> Concerns, Func<Question, ILibrary, Answer> Reply, double SmallestShareFound = 0.9);
