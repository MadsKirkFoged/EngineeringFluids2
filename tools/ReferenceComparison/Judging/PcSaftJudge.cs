using System.Globalization;
using CoolPropSharp;
using ReferenceComparison.Libraries;
using ReferenceComparison.Suites;

namespace ReferenceComparison.Judging;

/// <summary>
/// Compares the answers about PC-SAFT. A difference is only excused when our state is right according to the equation
/// of the original itself.
/// </summary>
/// <remarks>
/// The Helmholtz energy and the pressure of the original are right at every temperature, density and composition. All
/// other properties are derivatives of this energy, which <see cref="PcSaftPhase"/> calculates as finite differences.
/// So the judge needs neither the derivatives of the original, of which several are wrong, nor any derivative of ours.
/// </remarks>
internal static class PcSaftJudge
{
    /// <summary>Output for the fugacity coefficient of a component. The index of the component follows.</summary>
    public const string FugacityCoefficient = "fugacity_coefficient_";

    /// <summary>In J/(mol K), as both libraries use it here.</summary>
    public const double GasConstant = 8.31446261815324;

    /// <summary>Allowed relative difference between two correct sums of a few hundred terms.</summary>
    private const double DirectEvaluation = 1e-10;

    /// <summary>The searches of the original stop when a relative error of about 1e-8 is left.</summary>
    private const double Search = 1e-7;

    /// <summary>Finite differences confirm a value to about this relative error.</summary>
    private const double Confirmation = 1e-6;

    /// <summary>The number of this phase in the output "Phase".</summary>
    private static readonly double s_supercritical = Phases.NumberOf("supercritical");

    /// <summary>The first rule that applies counts, so the more specific ones come first.</summary>
    private static readonly Rule[] s_rules =
    [
        new("09-P4", "Mistyped molar masses",
            d => d.IsCausedByMolarMass),
        new("03-14.1", "A single phase has a vapour quality",
            d => d.Output == "Q" && d.IsSameState && !d.OurState!.IsMixture),
        new("03-12.1", "The other phase is returned, although the imposed one exists",
            d => d.OriginalHasOtherPhase),
        new("09-B5", "Enthalpy and entropy with bonds between different molecules",
            d => d.IsEnergy && d.IsSameState && d.BondingComponents > 1 && !d.HasWater),
        new("09-B6", "Enthalpy and entropy ignore that parameters of water depend on temperature",
            d => d.IsEnergy && d.IsSameState && d.HasWater),
        new("09-P7", "A uniform phase is called supercritical, although there are liquid and vapour at this temperature",
            d => d.Output == "Phase" && d.IsPure && d.Original.Value == s_supercritical && d.IsSameState && d.CanBoil),
        new("09-P7", "A phase of a mixture has a wrong name, because its bubble point is wrong or not found",
            d => d.Output == "Phase" && !d.IsPure && d.IsSameState
                && (d.Original.Value == s_supercritical || d.OriginalCallsThinGasLiquid)),
        new("09-P3", "Residual properties and Z of liquid and vapour together",
            d => d.IsResidual && d.IsSameState && d.OurState!.IsMixture),
        new("09-B2", "Gas instead of liquid water from temperature and pressure",
            d => d.IsFree && d.IsPure && d.HasWater && d.Original.IsValue),
        new("09-B3", "A uniform state is not found, because the estimate of the boiling pressure fails",
            d => d.IsFree && !d.Original.IsValue && !d.OurState!.IsMixture
                && d.Original.Message.Contains("an estimate for the VLE pressure could not be found")),
        new("09-P8", "A gas that contains ions, against the assumption of the original itself that ions do not evaporate",
            d => d.OriginalEvaporatesIons),
        new("09-P1", "Wrong or missed phases of a mixture from temperature and pressure",
            d => d.IsFree && !d.IsPure && d.Original.IsValue),
        new("09-P2", "Pressure and quality of liquid and vapour together from the density",
            d => d.Inputs.HasDensity && d.Original.IsValue && d.OurState!.IsMixture),
        new("09-B8", "Wrong permittivity of water when the temperature is not known",
            d => d.Inputs.Are("P", "Q") && d.HasIons && d.Original.IsValue),
        new("10-7.8", "Liquid and vapour that are not in equilibrium",
            d => d.Inputs.HasQuality && (d.OriginalQualityIsWrong || d.OriginalPressureJumps)),
        new("09-P9", "The mass quality of the state is not the given one",
            d => d.Inputs.Has("Qmass") && d.OriginalMassQualityIsWrong),
        new("09-P5", "Liquid and vapour are not found although they exist",
            d => !d.Original.IsValue && d.OurState!.IsMixture),
        new("09-P5", "A uniform state is not found from the density, because the search for its boiling point fails",
            d => d.Inputs.HasDensity && !d.Original.IsValue && !d.OurState!.IsMixture
                && d.Original.Message.Contains("solution could not be found for TQ flash")),
    ];

    private static readonly RefusalReasons s_refusalReasons = new(
        OtherPhase: new KnownDefect("03-12.1", "The other phase is returned instead of the imposed one"),
        IonsEvaporate: new KnownDefect("09-P8", "Ions evaporate, where we refuse"),
        Unstable: new KnownDefect("09-P1", "A phase that is not stable and would separate, where we refuse"),
        WrongPressure: new KnownDefect("09-P2", "A pressure that does not belong to the vapour quality, where we refuse"),
        NoEquilibrium: new KnownDefect("10-7.8", "Liquid and vapour that are not in equilibrium, where we refuse"));

    public static Finding Examine(Case @case, ILibrary original, ILibrary ours)
    {
        Question question = @case.Question;
        (Answer originalAnswer, Answer ourAnswer) = question.Output.StartsWith(FugacityCoefficient, StringComparison.Ordinal)
            ? (OriginalPcSaft.FugacityCoefficient(question), OurFugacityCoefficient(question))
            : (original.Ask(question), ours.Ask(question));

        Finding finding = Finding.Compare(@case, originalAnswer, ourAnswer, ToleranceFor);
        if (!finding.MayHaveExcuse)
        {
            return finding;
        }

        var difference = new PcSaftDifference(question, originalAnswer, ourAnswer);
        if (!ourAnswer.IsValue)
        {
            return difference.ReasonToRefuse(s_refusalReasons) is { } reason
                ? finding.ExplainedBy(reason, "the answer of the original is wrong")
                : finding;
        }

        if (difference.WhyWeMayBeWrong(Confirmation) is { } doubt)
        {
            return finding with { Note = doubt };
        }

        KnownDefect? defect = s_rules.FirstOrDefault(rule => rule.Explains(difference))?.Defect;
        return defect is not null ? finding.ExplainedBy(defect, "our value is right")
            : difference.OurStateIsMoreExact ? finding with { Verdict = Verdict.OriginalLessExact }
            : finding with { Note = "ours is right" };
    }

    public static PcSaftModel ModelOf(string name) => PcSaftModel.Create(
        [.. PcSaftSuite.ComponentsOf(name).Select(component => component.Name)],
        new Composition(PcSaftSuite.FractionsOf(name)));

    public static MixtureState? StateOf(PcSaftModel model, Inputs inputs)
    {
        try
        {
            return model.StateAt(
                PropertyOf(inputs.Name1), inputs.Value1, PropertyOf(inputs.Name2), inputs.Value2,
                inputs.ImposedPhase switch { null => null, "liquid" => Phase.Liquid, _ => Phase.Gas });
        }
        catch (FluidPropertyException)
        {
            return null;
        }
    }

    /// <summary>Energies are measured against R T, because the residual ones go through zero.</summary>
    internal static Tolerance ToleranceFor(Question question)
    {
        double natural = question.Output switch
        {
            "Hmolar_residual" or "Gmolar_residual" => 2500,
            "Smolar_residual" => GasConstant,
            "alphar" or "Q" => 1,
            _ => 0,
        };
        return question.Output == "Phase" ? Tolerance.Exact
            : new Tolerance(question.Inputs.HasDensity && question.Inputs.ImposedPhase is not null
                ? DirectEvaluation
                : Search, natural);
    }

    private static Answer OurFugacityCoefficient(Question question)
    {
        try
        {
            return StateOf(ModelOf(question.Fluid), question.Inputs) is { } state
                ? Answer.Of(state.FugacityCoefficientOf(IndexIn(question.Output)))
                : Answer.Refused("no such state");
        }
        catch (PropertyNotAvailableException refusal)
        {
            // At a negative pressure there is no fugacity.
            return Answer.Refused(refusal.Message);
        }
    }

    internal static int IndexIn(string output) =>
        int.Parse(output[FugacityCoefficient.Length..], CultureInfo.InvariantCulture);

    private static Property PropertyOf(string name) => name switch
    {
        "T" => Property.Temperature,
        "P" => Property.Pressure,
        "Q" => Property.MolarQuality,
        "Qmass" => Property.MassQuality,
        "Dmolar" => Property.MolarDensity,
        "Dmass" => Property.MassDensity,
        _ => throw new ArgumentException($"PC-SAFT cannot start from '{name}'.", nameof(name)),
    };

    /// <summary>Tells when a difference is caused by a defect. It is only asked after our value was confirmed.</summary>
    private sealed class Rule(string reference, string title, Func<PcSaftDifference, bool> explains)
    {
        public KnownDefect Defect { get; } = new(reference, title);

        public Func<PcSaftDifference, bool> Explains { get; } = explains;
    }
}
