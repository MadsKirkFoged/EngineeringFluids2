using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Helmholtz;
using CoolPropSharp.PureFluids;

namespace CoolPropSharp.Cubics;

/// <summary>
/// An ordinary fluid whose residual part is replaced by a cubic equation, such as "Propane-SRK". It is made from the reducing
/// point and the acentric factor of the fluid. The ideal gas and the transport equations remain. The critical point and the
/// pressure at the triple point are those of the new equation.
/// </summary>
/// <remarks>
/// The result is the data of a fluid like any other, so it can be a component of a <see cref="MultiFluidModel"/> next to
/// fluids with accurate equations. The names are those of the original.
/// </remarks>
internal static class CubicVariant
{
    /// <summary>
    /// In J/(mol·K), CODATA 2014. With this gas constant the original calculates the constants of an equation that replaces
    /// another one.
    /// </summary>
    public const double GasConstantOfConstants = 8.3144598;

    private static readonly (string Ending, CubicEquation Equation)[] s_endings =
        [("-SRK", CubicEquation.SoaveRedlichKwong), ("-PengRobinson", CubicEquation.PengRobinson)];

    /// <summary>Divides a name such as "Propane-SRK" into fluid and equation, or returns null for all other names.</summary>
    public static (string Fluid, CubicEquation Equation)? Read(string name)
    {
        foreach ((string ending, CubicEquation equation) in s_endings)
        {
            if (name.EndsWith(ending, StringComparison.Ordinal))
            {
                return (name[..^ending.Length], equation);
            }
        }

        return null;
    }

    /// <summary>Returns the data of the fluid that has a name such as "Propane-SRK" in the original.</summary>
    /// <remarks>
    /// A blend such as air keeps everything but its residual part. Its bubble and dew pressures are fitted curves, which
    /// belong to the blend and not to the equation, so there is no equilibrium that the new equation could give instead.
    /// </remarks>
    /// <inheritdoc cref="Create"/>
    public static FluidData CreateNamed(FluidData fluid, string name, CubicEquation cubicEquation) =>
        !fluid.EquationOfState.IsPseudoPure
            ? Create(fluid, name, cubicEquation)
            : fluid with
            {
                BeforeReplacement = fluid,
                Identity = fluid.Identity with { Name = name },
                EquationOfState = fluid.EquationOfState with
                {
                    ResidualTerms = [CreateTerm(fluid.EquationOfState, cubicEquation)],
                    Superancillary = null,
                    CriticalSplines = null,
                },
            };

    /// <summary>
    /// Returns the data of a fluid with a cubic equation as its residual part. The result boils like a pure fluid, even if the
    /// fluid is a blend: at each temperature there is one pressure at which liquid and vapour are in equilibrium.
    /// </summary>
    /// <param name="fluid">The data of the fluid.</param>
    /// <param name="name">The name of the result.</param>
    /// <param name="cubicEquation">The cubic equation.</param>
    public static FluidData Create(FluidData fluid, string name, CubicEquation cubicEquation)
    {
        CubicMixtureEquation equation = CreateEquation(fluid.EquationOfState, cubicEquation);
        var pure = new PureCubic(equation);
        double coldest = Math.Max(fluid.EquationOfState.TripleTemperature, pure.Limits.TripleTemperature);
        SaturatedPhases phases = pure.Saturation.AtTemperature(coldest);
        var critical = new StatePoint(
            pure.Limits.CriticalTemperature, pure.Limits.CriticalPressure, pure.Limits.CriticalDensity, null, null);
        StatePoint liquid = ToStatePoint(phases.Liquid);
        StatePoint vapour = ToStatePoint(phases.Vapour);
        return fluid with
        {
            BeforeReplacement = fluid,
            Identity = fluid.Identity with { Name = name },
            Critical = critical,
            TripleLiquid = liquid,
            TripleVapour = vapour,
            SaturationCurves = SaturationFit.To(pure.Saturation.AtTemperature, critical, coldest),
            EquationOfState = fluid.EquationOfState with
            {
                IsPseudoPure = false,
                HighestSaturationPressure = null,
                HighestSaturationTemperature = null,
                ColdestSaturatedLiquid = liquid,
                ColdestSaturatedVapour = vapour,
                CaloricAnchor = null,
                ResidualTerms = [CreateTerm(fluid.EquationOfState, cubicEquation)],
                Superancillary = null,
                CriticalSplines = null,
            },
        };
    }

    /// <summary>
    /// The original calculates the constants a and b with <see cref="GasConstantOfConstants"/>, but the pressure with that of the fluid.
    /// A single gas constant gives exactly the same equation if the critical pressure is multiplied by the ratio of both.
    /// </summary>
    private static CubicMixtureEquation CreateEquation(EquationOfStateData fluid, CubicEquation equation)
    {
        var constants = new CubicFluid
        {
            Name = "",
            CriticalTemperature = fluid.Reducing.Temperature,
            CriticalPressure = fluid.Reducing.Pressure * fluid.GasConstant / GasConstantOfConstants,
            AcentricFactor = fluid.AcentricFactor,
            MolarMass = fluid.MolarMass,
        };
        var form = CubicForm.Of(equation);
        ImmutableArray<CubicComponent> components = [new CubicComponent(constants, form, fluid.GasConstant)];
        return new CubicMixtureEquation(
            form,
            components,
            new ClassicalMixing(components, new InteractionMatrix(1)),
            MixtureOptions.Default with { UniversalGasConstant = fluid.GasConstant });
    }

    private static ReadyTermData CreateTerm(EquationOfStateData fluid, CubicEquation cubicEquation)
    {
        CubicMixtureEquation equation = CreateEquation(fluid, cubicEquation);
        StatePoint reducing = fluid.Reducing;
        var composition = new Composition(1);
        var term = new RescaledTerm(
            new CubicResidual(equation, composition),
            factor: 1,
            tauFactor: CubicMixtureEquation.ReducingTemperature / reducing.Temperature,
            deltaFactor: reducing.MolarDensity / CubicMixtureEquation.ReducingDensity);
        return new ReadyTermData(term, equation.At(composition).DensityOfClosePacking / reducing.MolarDensity);
    }

    /// <summary>Writes a phase in the form of the data of a fluid.</summary>
    public static StatePoint ToStatePoint(PhasePoint phase) =>
        new(phase.Temperature, phase.Pressure, phase.Density, MolarEnthalpy: null, MolarEntropy: null);
}
