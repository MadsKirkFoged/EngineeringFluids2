using CoolPropSharp;
using ReferenceComparison.Libraries;
using ReferenceComparison.Suites;

namespace ReferenceComparison.Judging;

/// <summary>Two different answers to one question, with the states behind them.</summary>
internal sealed class PcSaftDifference
{
    private const double SameState = 1e-6;

    private readonly Question _question;
    private readonly Answer _ours;
    private readonly PcSaftComponent[] _components;
    private readonly Lazy<PcSaftPhases?> _boiling;

    public PcSaftDifference(Question question, Answer original, Answer ours)
    {
        _question = question;
        Original = original;
        _ours = ours;
        _components = PcSaftSuite.ComponentsOf(question.Fluid);
        OurState = PcSaftPhases.OfOurs(question);
        OriginalState = original.IsValue ? OriginalPcSaft.StateOf(question) : null;
        _boiling = new(() => OurState is { } state ? BoilingAt(state.Temperature) : null);
    }

    public Inputs Inputs => _question.Inputs;

    public string Output => _question.Output;

    public Answer Original { get; }

    public PcSaftPhases? OurState { get; }

    /// <summary>Null when the original has no answer.</summary>
    public OriginalPcSaftState? OriginalState { get; }

    public bool IsPure => _components.Length == 1;

    /// <summary>Whether a pure substance has a boiling point at the temperature that we found.</summary>
    public bool CanBoil => _boiling.Value is not null;

    public bool HasWater => _components.Any(PcSaftSuite.IsWater);

    public bool HasIons => _components.Any(component => component.Charge != 0);

    /// <summary>
    /// Whether the original has a wrong molar mass of a component, and this is the only reason of the difference: its density
    /// has exactly this error, or it agrees with us when the same state is described with moles.
    /// </summary>
    public bool IsCausedByMolarMass
    {
        get
        {
            Inputs? inMoles = Inputs.Has("Dmass") ? InputsWith("Dmolar", Inputs.ValueOf("Dmass") / MolarMass(OurMasses))
                : Inputs.Has("Qmass") && OurState is { IsMixture: true } state ? InputsWith("Q", state.Quality)
                : null;
            Tolerance tolerance = PcSaftJudge.ToleranceFor(_question);
            if (!MistypedMasses.AreCorrected(_components) || (Output != "Dmass" && inMoles is null))
            {
                return false;
            }

            double right = Output == "Dmass" ? _ours.Value * MolarMass(OriginalMasses) / MolarMass(OurMasses) : _ours.Value;
            Answer theirs = inMoles is null ? Original : new OriginalLibrary().Ask(_question.At(inMoles));
            return theirs.IsValue && tolerance.Severity(right, theirs.Value) <= 1;
        }
    }

    private IEnumerable<double> OurMasses => _components.Select(component => component.MolarMass);

    private IEnumerable<double> OriginalMasses => _components.Select(
        component => OriginalCoolProp.Props1SI($"PCSAFT::{component.Name}", "molar_mass"));

    private double MolarMass(IEnumerable<double> masses) =>
        PcSaftSuite.FractionsOf(_question.Fluid).Zip(masses, (x, mass) => x * mass).Sum();

    /// <summary>The same condition, but with another measure for the density or the quality in kg.</summary>
    private Inputs InputsWith(string name, double value) => Inputs.Name1 is "Dmass" or "Qmass"
        ? Inputs with { Name1 = name, Value1 = value }
        : Inputs with { Name2 = name, Value2 = value };

    /// <summary>Whether the original returned another phase than the one that was imposed.</summary>
    public bool OriginalHasOtherPhase => Inputs.ImposedPhase is { } phase && !Inputs.HasDensity
        && OriginalState?.Phase?.IsBeyondUnstableRegion(phase) == true;

    public bool OriginalCallsThinGasLiquid => Original.Value == Phases.Liquid
        && OriginalState is { IsMixture: false, Phase.PackedShare: < 0.03 };

    public int BondingComponents => _components.Count(component => component.Association is not null);

    /// <summary>Whether the output follows from the derivative of the Helmholtz energy with temperature.</summary>
    public bool IsEnergy => Output is "Hmolar_residual" or "Smolar_residual";

    public bool IsResidual => IsEnergy || Output is "Gmolar_residual" or "alphar" or "Z";

    /// <summary>Whether the number and kind of the phases had to be found.</summary>
    public bool IsFree => Inputs.Are("T", "P") && Inputs.ImposedPhase is null;

    /// <summary>Whether both libraries found the same state, so only the output can be wrong.</summary>
    public bool IsSameState => DistanceOfStates <= SameState;

    /// <summary>
    /// Whether the original evaporates ions: they are in a gas, or the vapour is more than all other molecules
    /// together. Its own calculation of liquid and vapour assumes that ions stay in the liquid.
    /// </summary>
    public bool OriginalEvaporatesIons => HasIons && OriginalState is { } state
        && (state is { IsMixture: false, Phase.IsDense: false } || state.Quality > ShareOfMolecules);

    /// <summary>
    /// Whether the phases of the original are wrong: with its temperature and pressure, its own equation has a stable
    /// state with another vapour quality.
    /// </summary>
    public bool OriginalQualityIsWrong => OriginalState is { IsMixture: true } state && IsQualityWrong(state);

    /// <summary>
    /// Whether the pressure of the original jumps to a many times higher one when a little more of the mixture is vapour. At
    /// constant temperature, a mixture only evaporates further if the pressure falls.
    /// </summary>
    public bool OriginalPressureJumps
    {
        get
        {
            const double LittleMore = 0.01;
            const double Jump = 10;
            return Inputs.Are("T", "Q") && OriginalState is { IsMixture: true } state
                && Inputs.ValueOf("Q") + LittleMore <= 1
                && OriginalPcSaft.StateOf(_question.At(
                    new Inputs("T", state.Temperature, "Q", Inputs.ValueOf("Q") + LittleMore))) is { } next
                && next.Pressure > Jump * state.Pressure;
        }
    }

    /// <summary>
    /// Whether the original itself calculates another pressure from the temperature and the quality that it found for a
    /// density.
    /// </summary>
    public bool OriginalPressureIsWrong => Inputs.HasDensity && OriginalState is { IsMixture: true } state
        && OriginalPcSaft.StateOf(_question.At(new Inputs("T", state.Temperature, "Q", state.Quality))) is { } same
        && Math.Abs(same.Pressure / state.Pressure - 1) > 1e-3;

    /// <summary>
    /// Whether the original itself calculates another mass quality from the temperature and the molar quality that it
    /// found, or whether liquid and vapour with its temperature, pressure and molar quality have another mass quality.
    /// </summary>
    public bool OriginalMassQualityIsWrong
    {
        get
        {
            const double ClearError = 1e-4;
            const double SameQuality = 1e-5;
            if (OriginalState is not { IsMixture: true } state)
            {
                return false;
            }

            return Math.Abs(OriginalPcSaft.MassQualityOf(_question.Fluid, state.Temperature, state.Quality)
                    - Inputs.ValueOf("Qmass") ?? 0) > ClearError
                || (StableStateAt(new Inputs("T", state.Temperature, "P", state.Pressure)) is { IsMixture: true } same
                    && Math.Abs(same.Quality - state.Quality) < SameQuality && same.ErrorAt(Inputs) > ClearError);
        }
    }

    /// <summary>Whether the original found the same state as we did, but its search ended with a larger error.</summary>
    public bool OurStateIsMoreExact
    {
        get
        {
            // Larger errors are a defect with a rule of its own.
            const double LargestErrorOfSearch = 1e-3;
            double distance = DistanceOfStates;
            return distance <= LargestErrorOfSearch
                && (OurState!.ErrorAt(Inputs) < 0.1 * distance || IsOriginalDensityInexact(distance));
        }
    }

    /// <summary>
    /// The fugacities in our error are finite differences, which are too coarse for small differences. The pressure is exact.
    /// So this compares, for the phase that has the composition of the whole mixture, the pressure that belongs to the density
    /// of the original with the one that the original returns. For a gas, both errors have about the same size.
    /// </summary>
    private bool IsOriginalDensityInexact(double distance)
    {
        const double Exact = 1e-9;
        if (OriginalState is not { Phase: { IsDense: false } theirs } original || Inputs.HasDensity)
        {
            return false;
        }

        double error = Math.Abs(theirs.Pressure / original.Pressure - 1);
        double ourError = OurState!.Parts.Max(part => Math.Abs(part.Phase.Pressure - OurState.Pressure)
            / PcSaftPhases.PressureScale(part.Phase));
        return error > 0.5 * distance && ourError < Exact;
    }

    private double ShareOfMolecules =>
        PcSaftSuite.FractionsOf(_question.Fluid).Zip(_components, (x, component) => component.Charge == 0 ? x : 0).Sum();

    /// <summary>The largest relative difference between both states, or infinity if they have different phases.</summary>
    private double DistanceOfStates => OurState is { } ours && OriginalState is { } original
        && ours.IsMixture == original.IsMixture
            ? new[]
            {
                Math.Abs(ours.Temperature / original.Temperature - 1),
                Math.Abs(ours.Density / original.Density - 1),
                ours.IsMixture ? Math.Abs(ours.Quality - original.Quality) : 0,
                ours.IsMixture ? Math.Abs(ours.Pressure / original.Pressure - 1) : 0,
            }.Max()
            : double.PositiveInfinity;

    /// <summary>Returns what speaks against our value according to the equation of the original, or null.</summary>
    /// <param name="tolerance">Allowed relative error.</param>
    public string? WhyWeMayBeWrong(double tolerance)
    {
        if (OurState is not { } ours)
        {
            return "our state is not known";
        }

        if (!(ours.ErrorAt(Inputs) <= tolerance))
        {
            return $"our state has other properties than asked for, or no equilibrium: {ours.ErrorAt(Inputs):G2}";
        }

        double right = Output == "Phase" ? RightPhase(ours) : ours.ValueOf(Output);
        double natural = PcSaftJudge.ToleranceFor(_question).NaturalSize;
        if (!(Math.Abs(_ours.Value - right) <= tolerance * Math.Max(Math.Abs(right), natural)))
        {
            return $"the energy of the original leads to {right:R}";
        }

        return Inputs.ImposedPhase is not null ? null
            : IsLessStableThanOriginal(ours, tolerance) ? "the state of the original is more stable"
            : !Inputs.HasQuality && !ours.IsMixture && Instability.IsProven(_question.Fluid, ours.Parts[0].Phase)
                ? "our state is not stable"
            : null;
    }

    /// <summary>Returns the defect that makes the answer of the original worthless, or null if it may be right.</summary>
    public KnownDefect? ReasonToRefuse(RefusalReasons reasons) =>
        OriginalState is not { } state ? null
        : Inputs.ImposedPhase is not null ? (OriginalHasOtherPhase ? reasons.OtherPhase : null)
        : OriginalEvaporatesIons ? reasons.IonsEvaporate

        // A liquid with a negative pressure is stretched, and would form vapour.
        : state.Phase is { } single && (single.Pressure < 0 || Instability.IsProven(_question.Fluid, single))
            ? reasons.Unstable
        : OriginalPressureIsWrong ? reasons.WrongPressure
        : OriginalQualityIsWrong ? reasons.NoEquilibrium
        : null;

    /// <summary>
    /// Of two states with the same temperature and pressure, or the same temperature and density, the one with the lower
    /// energy is stable.
    /// </summary>
    private bool IsLessStableThanOriginal(PcSaftPhases ours, double tolerance)
    {
        const double Rounding = 1e-9;
        if (Inputs.HasQuality || OriginalEvaporatesIons || OriginalState is not { IsMixture: false, Phase: { } phase })
        {
            return false;
        }

        PcSaftPhases original = ours with { Parts = [(1, phase)] };
        return original.PotentialAt(Inputs) < ours.PotentialAt(Inputs) - Rounding && original.ErrorAt(Inputs) <= tolerance;
    }

    private bool IsQualityWrong(OriginalPcSaftState original)
    {
        // The phase that has the composition of the whole mixture must have the pressure that is returned.
        const double ErrorOfPressure = 1e-3;
        if (original.Phase is { } phase
            && !(Math.Abs(phase.Pressure - original.Pressure) <= ErrorOfPressure * PcSaftPhases.PressureScale(phase)))
        {
            return true;
        }

        if (original.Phase is { } uniform && Instability.IsProvenWithoutUs(uniform))
        {
            return true;
        }

        // Exactly at a bubble or dew point rounding decides between a mixture and a single phase. But then one of two
        // near pressures belongs to a mixture with nearly the same quality.
        const double NearPressure = 1e-3;
        const double NearQuality = 0.1;
        if (IsPure)
        {
            return BoilingAt(original.Temperature) is { } boiling
                && Math.Abs(boiling.Pressure / original.Pressure - 1) > NearPressure;
        }

        PcSaftPhases? StateAt(double pressure) =>
            StableStateAt(new Inputs("T", original.Temperature, "P", pressure));

        const double ErrorOfSearch = 1e-5;
        if (StateAt(original.Pressure) is { IsMixture: true } mixture)
        {
            return Math.Abs(mixture.Quality - original.Quality) > ErrorOfSearch;
        }

        PcSaftPhases?[] states =
            [StateAt(original.Pressure * (1 - NearPressure)), StateAt(original.Pressure * (1 + NearPressure))];
        return states.All(state => state is not null)
            && !states.Any(state => state!.IsMixture && Math.Abs(state.Quality - original.Quality) <= NearQuality);
    }

    /// <summary>A state from our library, if the equation of the original confirms it.</summary>
    private PcSaftPhases? StableStateAt(Inputs inputs)
    {
        const double SmallError = 1e-6;
        return PcSaftPhases.OfOurs(_question.At(inputs)) is { } state && state.ErrorAt(inputs) <= SmallError
            && (state.IsMixture || !Instability.IsProven(_question.Fluid, state.Parts[0].Phase))
                ? state
                : null;
    }

    private PcSaftPhases? BoilingAt(double temperature) => StableStateAt(new Inputs("T", temperature, "Q", 0));

    /// <summary>
    /// The number of the phase. A pure substance is supercritical where it does not boil. A mixture is called a gas or a
    /// liquid according to its density.
    /// </summary>
    private double RightPhase(PcSaftPhases state) =>
        state.IsMixture ? Phases.TwoPhase
        : !IsPure ? (state.Parts[0].Phase.IsDense ? Phases.Liquid : Phases.Gas)
        : _boiling.Value is not { } boiling ? Phases.NumberOf("supercritical")
        : state.Density >= boiling.Parts[0].Phase.Density ? Phases.Liquid
        : Phases.Gas;
}

/// <summary>Defects of the original for which we refuse an answer on purpose.</summary>
internal sealed record RefusalReasons(
    KnownDefect OtherPhase,
    KnownDefect IonsEvaporate,
    KnownDefect Unstable,
    KnownDefect WrongPressure,
    KnownDefect NoEquilibrium);
