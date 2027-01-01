using CoolPropSharp;
using ReferenceComparison.Libraries;
using ReferenceComparison.Suites;

namespace ReferenceComparison.Judging;

/// <summary>
/// Decides what a difference between two answers about a mixture of one phase means. A difference is only excused if the
/// effect of a known error, calculated with the original itself, is exactly the difference.
/// </summary>
internal sealed class MixtureJudge(ILibrary original, ILibrary ours)
{
    /// <summary>The same formula is evaluated in another order, with sums over components that partly cancel.</summary>
    private const double DirectEvaluation = 1e-9;

    /// <summary>The original has three to six correct digits. When they agree better than this, it was lucky.</summary>
    private const double DigitsOfThirdVirialCoefficient = 1e-8;

    /// <summary>The right third virial coefficient is a finite difference, which has fewer digits.</summary>
    private const double FiniteDifferencePrecision = 1e-6;

    private const double GasConstant = 8.31446261815324;

    private static readonly KnownDefect s_thirdVirialCoefficient = new(
        "02-7.3", "The third virial coefficient has only three to six correct digits");

    private static readonly KnownDefect s_impossiblePhase = new(
        "10-1.3", "An imposed phase does not exist or is unstable, but a density is returned");

    private static readonly KnownDefect s_phaseNotFound = new(
        "10-1.3", "The density of an imposed phase is not found although it exists");

    private static readonly KnownDefect s_diluteTransport = new(
        "04-16.5", "Viscosity and conductivity of many dilute gases are refused");

    private static readonly KnownDefect s_componentNotFound = new(
        "03-20", "A pure component is not found, although the original finds it when its phase is imposed");

    private static readonly KnownDefect s_coldWater = new(
        "M16", "The conductivity of water in extreme cold is zero divided by zero, although it tends to zero");

    private static readonly string[] s_failuresForDiluteGas =
    [
        "Conformal state solver failed", "conformal_state_solver took too many iterations", "Not able to get a solution",
    ];

    public Finding Examine(Case @case)
    {
        Question question = @case.Question;
        Answer theirs = original.Ask(question);
        Answer answer = ours.Ask(question);
        Finding finding = Finding.Compare(@case, theirs, answer, ToleranceFor);
        return !finding.MayHaveExcuse ? finding
            : FindDefect(question, theirs, answer) is { } defect ? finding.ExplainedBy(defect, "our value is right")
            : IsScatterOfTransport(question, answer) ? finding with { Verdict = Verdict.OriginalUnsteady }
            : finding;
    }

    /// <summary>
    /// The zero of energies is arbitrary, so their differences are compared with R·T, or with R for entropy. Heat capacities
    /// change their sign where a mixture is unstable.
    /// </summary>
    private static Tolerance ToleranceFor(Question question) => question.Output switch
    {
        "Umolar" or "Hmolar" or "Gmolar" => new(DirectEvaluation, GasConstant * question.Inputs.ValueOf("T")),
        "Smolar" or "Cvmolar" or "Cpmolar" => new(DirectEvaluation, GasConstant),
        "alpha0" => new(DirectEvaluation, 1),
        "Cvirial" => new(DigitsOfThirdVirialCoefficient),
        _ => new(DirectEvaluation),
    };

    private KnownDefect? FindDefect(Question question, Answer theirs, Answer answer)
    {
        if (question.Output == "Dmolar")
        {
            return ExamineImposedPhase(question, theirs, answer);
        }

        if (question.Output is "viscosity" or "conductivity")
        {
            KnownDefect? failure = IsFailureForDiluteGas(theirs) ? s_diluteTransport
                : theirs.Message.Contains("p is not a valid number", StringComparison.Ordinal) ? s_componentNotFound
                : !theirs.IsValue && HasColdWater(question) ? s_coldWater
                : null;
            failure ??= HasHeliumBetweenEquations(question) ? HeliumViscosity.WithoutAverage : null;
            return ToleranceFor(question).Severity(TransportFromComponents(question), answer.Value) <= 1 ? failure : null;
        }

        if (!theirs.IsValue || !answer.IsValue)
        {
            return null;
        }

        if (question.Output == "Cvirial")
        {
            // The coefficient is zero at some temperature. Its ordinary size is that of a squared molar volume.
            double ordinarySize = Math.Pow(ConstantOf(question.Fluid, "rhomolar_reducing"), -2);
            var evidence = new Evidence(null!, question, theirs, answer, original, ours);
            return ThirdVirialCoefficient.RightValue(evidence, evidence.Ask("T")) is { } right
                && new Tolerance(FiniteDifferencePrecision, ordinarySize).Severity(right, answer.Value) <= 1
                    ? s_thirdVirialCoefficient
                    : null;
        }

        return ValueWithWrongIdealPart(question, answer.Value) is { } expected
            && ToleranceFor(question).Severity(expected, theirs.Value) <= 1
                ? IdealPartError.Defect
                : null;
    }

    /// <summary>
    /// The estimate for a mixture from the values of its components. Where the original gives up for one of them, our value for
    /// this pure fluid is used. The suite "transport" compares it.
    /// </summary>
    private double TransportFromComponents(Question question)
    {
        double ValueOf(string component)
        {
            Question pure = question with { Fluid = component };
            Answer theirs = original.Ask(pure);
            return IsFailureForDiluteGas(theirs) ? ours.Ask(pure).Value
                : IsConductivityOfColdWater(pure) ? 0
                : pure.Output == "viscosity" && HeliumViscosity.IsConcerned(pure, pure.Inputs.ValueOf("T"))
                ? theirs.Value + HeliumViscosity.Correction(pure.Inputs.ValueOf("T"))
                : theirs.Value;
        }

        return question.Output == "viscosity"
            ? Math.Exp(ComponentsOf(question.Fluid).Sum(c => c.Fraction * Math.Log(ValueOf(c.Name))))
            : ComponentsOf(question.Fluid).Sum(c => c.Fraction * ValueOf(c.Name));
    }

    private static bool HasHeliumBetweenEquations(Question question) => ComponentsOf(question.Fluid).Any(component =>
        HeliumViscosity.IsConcerned(question with { Fluid = component.Name }, question.Inputs.ValueOf("T")));

    private bool HasColdWater(Question question) => ComponentsOf(question.Fluid)
        .Any(component => IsConductivityOfColdWater(question with { Fluid = component.Name }));

    /// <summary>
    /// Whether the original has no conductivity of pure water at a low temperature, but exactly zero for the same density when
    /// it is a little warmer. The conductivity falls with the temperature, so it is zero here as well.
    /// </summary>
    private bool IsConductivityOfColdWater(Question pure)
    {
        const double WarmerTemperature = 90; // K
        Inputs inputs = pure.Inputs;
        return pure is { Fluid: "Water", Output: "conductivity" }
            && inputs.Name1 == "T" && inputs.Value1 < WarmerTemperature
            && !original.Ask(pure).IsValue
            && original.Ask(pure.At(inputs with { Value1 = WarmerTemperature })).ValueOrNull == 0;
    }

    /// <summary>
    /// In an extremely thin gas, the search of the original for a corresponding state has no sharp solution, see 04-16.5. Its
    /// answers then jump when the temperature changes in the last digits. Ours must lie among them.
    /// </summary>
    private bool IsScatterOfTransport(Question question, Answer answer)
    {
        const int Steps = 10; // on each side
        const double SmallStep = 1e-14;
        const double LargestScatter = 1e-7;
        if (question.Output is not ("viscosity" or "conductivity") || !answer.IsValue)
        {
            return false;
        }

        Inputs inputs = question.Inputs;
        double[] nearby =
        [
            .. Enumerable.Range(-Steps, 2 * Steps + 1)
                .Select(i => inputs with { Value1 = inputs.Value1 * (1 + i * SmallStep) })
                .Select(near => original.Ask(question.At(near)))
                .Where(theirs => theirs.IsValue)
                .Select(theirs => theirs.Value),
        ];
        return nearby.Length > Steps && nearby.Max() / nearby.Min() - 1 < LargestScatter
            && answer.Value > nearby.Min() && answer.Value < nearby.Max();
    }

    private static bool IsFailureForDiluteGas(Answer answer) =>
        !answer.IsValue && s_failuresForDiluteGas.Any(text => answer.Message.Contains(text, StringComparison.Ordinal));

    // ---- 08-5: the ideal part of the components ----

    /// <summary>
    /// What our value becomes with the error of the original. The original takes the ideal part of component i at Tc/T and
    /// rho/rhoc, but its equation is written for Tr/T and rho/rhor. This is the ideal part of the pure fluid at another
    /// temperature, T·Tr/Tc, and another density.
    /// </summary>
    /// <returns>Null where the error has no influence.</returns>
    public double? ValueWithWrongIdealPart(Question question, double value)
    {
        Inputs inputs = question.Inputs;
        if (!inputs.Has("T") || !inputs.Has("Dmolar"))
        {
            return null;
        }

        double t = inputs.ValueOf("T");
        double Shift(string output, Func<double, double, double> scale) => ComponentsOf(question.Fluid).Sum(
            component => ShiftOf(component, output, inputs, scale));

        // The energy divided by T is a function of Tr/T alone, and therefore it is what is mistaken for another one.
        double Energy() => t * Shift("Umolar_idealgas", (energy, temperature) => energy / temperature);
        double HeatCapacity() => Shift("Cp0molar", (heatCapacity, _) => heatCapacity);
        double Helmholtz() => ShiftOfHelmholtzEnergy(question);
        switch (question.Output)
        {
            case "Umolar" or "Hmolar":
                return value + Energy();
            case "Smolar":
                return value + Energy() / t - GasConstant * Helmholtz();
            case "Gmolar":
                return value + GasConstant * t * Helmholtz();
            case "alpha0":
                return value + Helmholtz();
            case "Cvmolar" or "Cpmolar" or "Cp0molar":
                return value + HeatCapacity();
            case "A":
                // w² is proportional to cp/cv, and the difference between the two is not affected.
                double cv = ours.Ask(question.For("Cvmolar")).Value;
                double difference = ours.Ask(question.For("Cpmolar")).Value - cv;
                return value * Math.Sqrt((1 + difference / (cv + HeatCapacity())) / (1 + difference / cv));
            default:
                return null;
        }
    }

    private double ShiftOfHelmholtzEnergy(Question question) => ComponentsOf(question.Fluid).Sum(component =>
        ConstantOf(component.Name, "gas_constant") / GasConstant
        * ShiftOf(component, "alpha0", question.Inputs, (alpha, _) => alpha));

    /// <summary>The change of an ideal property of one component, multiplied by its mole fraction.</summary>
    private double ShiftOf(
        (string Name, double Fraction) component, string output, Inputs inputs, Func<double, double, double> scale)
    {
        double At(double temperature, double density) => scale(
            original.Ask(new Question(
                component.Name, output, new Inputs("T", temperature, "Dmolar", density, "gas"))).Value,
            temperature);

        double temperature = inputs.ValueOf("T");
        double density = inputs.ValueOf("Dmolar");
        double wrongTemperature =
            temperature * ConstantOf(component.Name, "T_reducing") / CriticalConstantOf(component.Name, "T_critical");
        double wrongDensity = density
            * ConstantOf(component.Name, "rhomolar_reducing") / CriticalConstantOf(component.Name, "rhomolar_critical");
        return component.Fraction * (At(wrongTemperature, wrongDensity) - At(temperature, density));
    }

    /// <summary>The names and mole fractions in a name such as "HEOS::Methane[0.4]&amp;Ethane[0.6]" or "HEOS::R410A.mix".</summary>
    private static IEnumerable<(string Name, double Fraction)> ComponentsOf(string mixture)
    {
        var model = (MixtureModel)Fluid.Load(mixture);
        return model.Components.Zip(model.Composition);
    }

    /// <summary>
    /// The number in the data of the original. Usually it reports another one, which it calculates from the equation.
    /// </summary>
    private double CriticalConstantOf(string fluid, string name)
    {
        const string CalculateCriticalPoints = "ENABLE_SUPERANCILLARIES";
        OriginalCoolProp.SetSetting(CalculateCriticalPoints, false);
        double value = ConstantOf(fluid, name);
        OriginalCoolProp.SetSetting(CalculateCriticalPoints, true);
        return value;
    }

    private double ConstantOf(string fluid, string name) =>
        original.Ask(new Question(fluid, name, Inputs.None)).Value;

    // ---- 10-1.3: densities of an imposed phase ----

    /// <summary>
    /// A gas can be compressed from zero density to its state without becoming unstable, and a liquid can be compressed from
    /// its state to a high density. Both are tested with the derivative of the original.
    /// </summary>
    private KnownDefect? ExamineImposedPhase(Question question, Answer theirs, Answer answer)
    {
        if (theirs.IsValue && IsRightPhase(question, theirs.Value))
        {
            return null;
        }

        if (!answer.IsValue)
        {
            return s_impossiblePhase;
        }

        double pressure = original.Ask(question.For("P").At(StateAt(question, answer.Value))).Value;
        bool isRight = IsRightPhase(question, answer.Value)
            && Math.Abs(pressure / question.Inputs.ValueOf("P") - 1) <= DirectEvaluation;
        return !isRight ? null : theirs.IsValue ? s_impossiblePhase : s_phaseNotFound;
    }

    private bool IsRightPhase(Question question, double density)
    {
        const int Steps = 400;
        const double EndOfUnstableRegion = 3; // as a multiple of the reducing density
        const double EndOfRange = 4.5;
        double reducing = ConstantOf(question.Fluid, "rhomolar_reducing");
        (double low, double high) = question.Inputs.ImposedPhase == "gas"
            ? (0, density)
            : (density, Math.Max(density, EndOfUnstableRegion * reducing));
        return density < EndOfRange * reducing && Enumerable.Range(1, Steps)
            .Select(i => low + (high - low) * i / Steps)
            .All(d => original.Ask(question.For("d(P)/d(Dmolar)|T").At(StateAt(question, d))).Value > 0);
    }

    private static Inputs StateAt(Question question, double density) =>
        new("T", question.Inputs.ValueOf("T"), "Dmolar", density, "gas");
}
