using ReferenceComparison.Libraries;
using ReferenceComparison.Sampling;

namespace ReferenceComparison.Judging;

/// <summary>A disagreement, with the possibility to ask the original for more.</summary>
/// <param name="Fluid">The fluid that was asked about.</param>
/// <param name="Question">The question whose answers differ.</param>
/// <param name="Original">The answer of the original.</param>
/// <param name="Ours">Our answer.</param>
/// <param name="OriginalLibrary">Answers more questions.</param>
/// <param name="OurLibrary">Answers more questions about our result.</param>
/// <param name="KnownValue">The right answer, where the inputs were taken from a known state.</param>
internal sealed record Evidence(
    FluidUnderTest Fluid,
    Question Question,
    Answer Original,
    Answer Ours,
    ILibrary OriginalLibrary,
    ILibrary OurLibrary,
    double? KnownValue = null)
{
    public Inputs Inputs => Question.Inputs;

    public bool OnlyWeAnswer => Ours.IsValue && !Original.IsValue;

    public bool OnlyOriginalAnswers => Original.IsValue && !Ours.IsValue;

    /// <summary>The same evidence for another output.</summary>
    public Evidence For(string output) => this with { Question = Question.For(output) };

    /// <summary>Another property of the original at the same inputs, or null when it refuses.</summary>
    public double? Ask(string output) => OriginalLibrary.Ask(Question.For(output)).ValueOrNull;

    /// <summary>Another property that we calculate for the same inputs, or null when we refuse.</summary>
    public double? AskUs(string output) => OurLibrary.Ask(Question.For(output)).ValueOrNull;

    /// <summary>The same output of the original at other inputs, or null when it refuses.</summary>
    public double? AskAt(Inputs inputs) => OriginalLibrary.Ask(Question.At(inputs)).ValueOrNull;

    /// <summary>The same output that we calculate at other inputs, or null when we refuse.</summary>
    public double? AskUsAt(Inputs inputs) => OurLibrary.Ask(Question.At(inputs)).ValueOrNull;
}
