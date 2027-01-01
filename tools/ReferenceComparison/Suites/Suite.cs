using ReferenceComparison.Judging;
using ReferenceComparison.Libraries;
using ReferenceComparison.Sampling;

namespace ReferenceComparison.Suites;

/// <summary>A group of questions with a common theme.</summary>
/// <param name="Name">Name used on the command line and in the report.</param>
/// <param name="Description">One line for the help text.</param>
/// <param name="Cases">Produces the questions for one fluid.</param>
internal sealed record Suite(string Name, string Description, Func<SuiteContext, IEnumerable<Case>> Cases)
{
    public static readonly Suite[] All =
    [
        new("constants", "critical point, limits, molar mass and all other constants", ConstantsSuite.Cases),
        new("states", "all properties of the equation of state at states all over the range", StatesSuite.Cases),
        new("pairs", "every input pair, as a round trip from a known state", PairsSuite.Cases),
        new("derivatives",
            "partial derivatives of first and second order, and along saturation", DerivativesSuite.Cases),
        new("transport", "viscosity, conductivity, Prandtl number and surface tension", TransportSuite.Cases),
        new("interface", "all names, and calls at and beyond the limits of what is allowed", InterfaceSuite.Cases),
        new("phases", "every input pair with every phase that can be imposed", PhasesSuite.Cases),
        new("settings", "limits, superancillaries, critical region and reference states", SettingsSuite.Cases),
        new("low-level", "fugacity, two-phase and splined derivatives, ancillary curves", LowLevelSuite.Cases),
        new("liquids", "incompressible liquids: everything about them", IncompressibleSuite.Cases)
        {
            Covers = FluidCatalog.IsLiquid,
        },
        new("water", "IF97::Water and BOLLENGIER::Water: everything about them", WaterFormulationsSuite.Cases)
        {
            Covers = FluidCatalog.IsWater, Judge = WaterFormulationsJudge.Examine,
        },
        new("humid-air", "HAPropsSI: all properties, and the state from every input pair", HumidAirSuite.Cases)
        {
            Covers = FluidCatalog.IsHumidAir, Judge = HumidAirJudge.Examine,
        },
        new("mixtures",
            "mixtures of one phase: all pairs, all predefined mixtures, GERG-2004 and GERG-2008", MixtureSuite.Cases)
        {
            Judge = MixtureSuite.Examine,
        },
        new("mixture-equilibrium",
            "mixtures of one or two phases: from T and p, with a quality, and other pairs", MixtureEquilibriumSuite.Cases)
        {
            Judge = MixtureEquilibriumSuite.Examine,
        },
        new("cubics", "SRK and PR: everything about pure fluids", CubicSuite.Cases)
        {
            Covers = CubicSuite.Covers, Judge = CubicJudge.Examine,
        },
        new("pc-saft", "PCSAFT: all outputs from every input pair, pure, mixed and with salts", PcSaftSuite.Cases)
        {
            Covers = PcSaftSuite.Covers, Judge = PcSaftJudge.Examine,
        },
        new(TablesSuite.Name, "BICUBIC, TTSE and SVDSBTL: all properties from every input pair", TablesSuite.Cases)
        {
            // Twelve parts of a run over all fluids had from 3.9 % to 4.9 % on 29 December 2026.
            Judge = TablesJudge.Examine, LargestShareUnchecked = 0.055,
        },
    ];

    /// <summary>Tells from the name of a fluid whether the suite has questions about it.</summary>
    public Func<string, bool> Covers { get; init; } = FluidCatalog.IsOrdinary;

    /// <summary>
    /// Compares the answers of the original and of our library to one question, where the general judge cannot because
    /// it expects an equation of state in temperature and density. Null for the general judge.
    /// </summary>
    public Func<Case, ILibrary, ILibrary, Finding>? Judge { get; init; }

    /// <summary>
    /// How many of our values may be impossible to check, relative to all comparisons. The number comes from runs without errors. If
    /// there are clearly more, an error of ours hides among them, and the run counts as failed.
    /// </summary>
    public double LargestShareUnchecked { get; init; } = 1;

    /// <summary>
    /// So many comparisons are needed for a meaningful share. With tables, that is about eight fluids. A single difficult one, such as
    /// hydrogen or propylene glycol, has more unchecked values than the average.
    /// </summary>
    public const int FewestForShare = 100_000;
}

/// <summary>What a suite needs to choose its questions.</summary>
/// <param name="Fluid">The fluid to ask about.</param>
/// <param name="Original">Supplies the starting states, so both libraries always get exactly the same inputs.</param>
/// <param name="Rounds">How often each region of the phase diagram is sampled.</param>
/// <param name="Seed">Another seed leads to other states.</param>
/// <param name="Skipped">Receives everything that could not be asked.</param>
internal sealed record SuiteContext(
    FluidUnderTest Fluid, ILibrary Original, int Rounds, string Seed, SkippedCases Skipped)
{
    public StateSampler SamplerFor(string purpose) => new(Fluid, Original, Skipped, purpose, Seed);

    /// <summary>Numbers to choose conditions with. They depend on the fluid and the seed.</summary>
    public EvenSpread SpreadFor(string purpose) => new($"{Seed}{purpose} {Fluid.Name}");

    /// <summary>A property in the original, or null when it refuses.</summary>
    public double? Ask(string output, Inputs inputs) =>
        Original.Ask(new Question(Fluid.Name, output, inputs)).ValueOrNull;

    public Case Case(string topic, string output, Inputs inputs, double? knownValue = null) =>
        new(topic, new Question(Fluid.Name, output, inputs), knownValue);
}

/// <summary>A question together with what is known about it beforehand.</summary>
/// <param name="Topic">Region of the phase diagram or theme, for the report.</param>
/// <param name="Question">The question for both libraries.</param>
/// <param name="KnownValue">
/// The right answer, where the inputs were calculated from a known state. It does not replace the comparison with the
/// original, but it tells who is right when the two disagree.
/// </param>
internal sealed record Case(string Topic, Question Question, double? KnownValue = null);
