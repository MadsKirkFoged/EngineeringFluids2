using ReferenceComparison.Libraries;

namespace ReferenceComparison.Judging;

/// <summary>
/// A question about tables, with the possibility to ask for more: the original, our library, and the equations that the
/// tables were calculated with.
/// </summary>
/// <param name="Table">The fluid.</param>
/// <param name="Question">The question.</param>
/// <param name="OriginalLibrary">Answers more questions.</param>
/// <param name="OurLibrary">Answers more questions about our result.</param>
internal sealed record TableEvidence(
    TableFluid Table, Question Question, ILibrary OriginalLibrary, ILibrary OurLibrary)
{
    public Inputs Inputs => Question.Inputs;

    /// <summary>A property from the tables of the original at the same inputs, or null when it refuses.</summary>
    public double? Original(string output) => OriginalLibrary.Ask(Question.For(output)).ValueOrNull;

    /// <summary>A property from our tables at the same inputs, or null when we refuse.</summary>
    public double? Ours(string output) => OurLibrary.Ask(Question.For(output)).ValueOrNull;

    /// <summary>
    /// The right value: that of the equations, calculated by the original without any table. Null when it refuses.
    /// </summary>
    public double? Right(string output) =>
        OriginalLibrary.Ask(new Question(Table.WithoutTables, output, Inputs)).ValueOrNull;

    /// <summary>The value of our own equations, for states that the original refuses.</summary>
    public double? RightFromUs(string output) =>
        OurLibrary.Ask(new Question(Table.WithoutTables, output, Inputs)).ValueOrNull;

    /// <summary>The right value, or that of our own equations where the original refuses. Other suites check our equations.</summary>
    public double? Reference(string output) => Right(output) ?? RightFromUs(output);

    public TableEvidence At(Inputs inputs) => this with { Question = Question.At(inputs) };

    /// <summary>
    /// The same question for the temperature and density that we have found, with the name of our phase. Null if we have none.
    /// </summary>
    public TableEvidence? OurState() => Ours("T") is { } temperature && Ours("Dmolar") is { } density
        ? At(new Inputs("T", temperature, "Dmolar", density, Phases.NameOf(Ours("Phase"))))
        : null;

    /// <summary>The same question with a slightly different input.</summary>
    /// <param name="inputNumber">1 for the first input, 2 for the second one.</param>
    /// <param name="step">The change relative to its value.</param>
    public TableEvidence Beside(int inputNumber, double step) => At(inputNumber == 1
        ? Inputs with { Value1 = (1 + step) * Inputs.Value1 }
        : Inputs with { Value2 = (1 + step) * Inputs.Value2 });

    /// <summary>The relative difference of two values, or NaN if one of them is missing.</summary>
    public double Difference(string output, double? reference, double? value) =>
        new Tolerance(1, TableTolerance.NaturalSizeOf(output, this)).Severity(reference ?? double.NaN, value ?? double.NaN);

    /// <summary>Whether there are two values and their relative difference is not larger than allowed.</summary>
    public static bool IsClose(double? value, double? expected, double relative) =>
        value is { } a && expected is { } b && Math.Abs(a - b) <= relative * Math.Abs(b);

    /// <summary>How far an answer is from the right one, or NaN if one of them is missing.</summary>
    public double ErrorOf(Answer answer) =>
        Difference(Question.Output, Right(Question.Output), answer.ValueOrNull);
}
