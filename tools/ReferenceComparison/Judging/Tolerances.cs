using ReferenceComparison.Libraries;
using ReferenceComparison.Sampling;

namespace ReferenceComparison.Judging;

/// <summary>
/// The allowed difference for every question, with the reasons. It has two parts that are added: how exactly the
/// output can be evaluated, and how exactly the original solves for the state with this pair of inputs.
/// </summary>
/// <remarks>
/// The values are meant for ordinary states. Where a state is so sensitive that they are too tight, for example at the
/// critical point, <see cref="SecondOpinion"/> examines the original itself instead of widening the tolerance.
/// </remarks>
internal sealed class Tolerances(FluidUnderTest fluid)
{
    // ---- How exactly an output can be evaluated at a given temperature and density ----

    /// <summary>
    /// A sum of up to about 60 terms that partly cancel, evaluated in another order. Rounding stays near 1e-14, while
    /// a wrong digit in a coefficient is far larger.
    /// </summary>
    private const double DirectEvaluation = 1e-11;

    /// <summary>Quotients of second and third derivatives of the Helmholtz energy lose a few more digits.</summary>
    private const double HigherDerivative = 1e-9;

    /// <summary>
    /// The corresponding-states solver of the original stops at a residual of 1e-9 (04-transport.md, 10.1), and its
    /// reference state is found from two nearly parallel equations.
    /// </summary>
    private const double CorrespondingStates = 1e-7;

    /// <summary>
    /// The enhancement near the critical point subtracts a background from a diverging term, and it contains the
    /// viscosity, so errors of several correlations add up.
    /// </summary>
    private const double TransportCorrelation = 1e-9;

    // ---- How exactly the original finds the state (03-pure-flash.md, section 20) ----

    /// <summary>Nothing to solve, or a direct evaluation of the saturation curves.</summary>
    private const double NoIteration = 0;

    /// <summary>
    /// Density from pressure: the residual is 1e-8 before the last step, which usually gains several digits.
    /// </summary>
    private const double DensityFromPressure = 1e-10;

    /// <summary>Saturation temperature from pressure: a fitted curve solved to 1e-12 in temperature.</summary>
    private const double SaturationFromPressure = 1e-11;

    /// <summary>Temperature from pressure and h, s or u: bisection stops at 30 bits, an error of 9e-10.</summary>
    private const double TemperatureFromPressureAndEnergy = 2e-9;

    /// <summary>Temperature from density and p, h, s, u or quality: 44 bits, or a residual of 1e-10.</summary>
    private const double TemperatureFromDensity = 1e-10;

    /// <summary>Density from temperature and h, s or u: the residual is 1e-8.</summary>
    private const double DensityFromTemperatureAndEnergy = 1e-8;

    /// <summary>Enthalpy with entropy: the scaled residual may be as large as 1e-8.</summary>
    private const double EnthalpyAndEntropy = 1e-8;

    /// <summary>Models that use the solver for corresponding states (04-transport.md, section 13).</summary>
    private static readonly HashSet<string> s_correspondingStatesFluids =
    [
        "R11", "R12", "R13", "R14", "R22", "R32", "R116", "R124", "R141b", "R142b", "R143a", "R218", "R227EA",
        "R236EA", "R236FA", "R1132a", "RC318", "Propylene",
    ];

    public Tolerance For(Question question)
    {
        // A phase is a number only by convention: the next number is a different phase, not a small error.
        if (question.Output is "Phase" or "PHASE")
        {
            return Tolerance.Exact;
        }

        return new Tolerance(
            SensitivityOf(question.Output) * (EvaluationOf(question.Output) + SolutionFrom(question.Inputs)),
            NaturalSizeOf(question.Output));
    }

    /// <summary>
    /// How much larger the relative error of an output is than that of the density. These two are its inverse powers.
    /// </summary>
    private static double SensitivityOf(string output) => output.ToLowerInvariant() switch
    {
        "d2alpha0_ddelta2_consttau" => 2,
        "d3alpha0_ddelta3_consttau" => 3,
        _ => 1,
    };

    private double EvaluationOf(string output) => output switch
    {
        "viscosity" or "conductivity" or "Prandtl" or "V" or "L" or "VISCOSITY" or "CONDUCTIVITY" or "PRANDTL" =>
            s_correspondingStatesFluids.Contains(fluid.Name) ? CorrespondingStates : TransportCorrelation,
        "PIP" or "fundamental_derivative_of_gas_dynamics" => HigherDerivative,
        _ when LowLevelOutputs.OfMixture.Contains(output) => HigherDerivative,
        _ when output.StartsWith("d(", StringComparison.Ordinal) => HigherDerivative,
        _ => DirectEvaluation,
    };

    private static double SolutionFrom(Inputs inputs)
    {
        bool hasEnergy = HasAny(inputs, "Hmolar", "Hmass", "Smolar", "Smass", "Umolar", "Umass");
        bool hasDensity = HasAny(inputs, "Dmolar", "Dmass");

        return inputs switch
        {
            _ when hasDensity && inputs.Has("T") => NoIteration,
            _ when hasDensity => TemperatureFromDensity,
            _ when HasAny(inputs, "Q", "Qmass") => inputs.Has("T") ? NoIteration : SaturationFromPressure,
            _ when hasEnergy && inputs.Has("P") => TemperatureFromPressureAndEnergy,
            _ when hasEnergy && inputs.Has("T") => DensityFromTemperatureAndEnergy,
            _ when hasEnergy => EnthalpyAndEntropy,
            _ when inputs.Are("T", "P") => DensityFromPressure,
            _ => NoIteration,
        };
    }

    /// <summary>The zero of these quantities is a convention, or it may be crossed at ordinary states.</summary>
    private double NaturalSizeOf(string output)
    {
        double molarEnergy = fluid.GasConstant * fluid.CriticalTemperature;
        return output switch
        {
            LowLevelOutputs.ChemicalPotential => molarEnergy,
            "Hmolar" or "Umolar" or "Gmolar" or "Helmholtzmolar"
                or "Hmolar_idealgas" or "Umolar_idealgas" => molarEnergy,
            "Hmass" or "Umass" or "Gmass" or "Helmholtzmass" or "Hmass_idealgas" or "Umass_idealgas"
                or "H" or "U" or "G" => molarEnergy / fluid.MolarMass,
            "Smolar" or "Smolar_idealgas" => fluid.GasConstant,
            "Smass" or "Smass_idealgas" or "S" => fluid.GasConstant / fluid.MolarMass,
            "alpha0" => 1,
            "Q" or "Qmass" => 1,
            _ => 0,
        };
    }

    private static bool HasAny(Inputs inputs, params ReadOnlySpan<string> names)
    {
        foreach (string name in names)
        {
            if (inputs.Has(name))
            {
                return true;
            }
        }

        return false;
    }
}
