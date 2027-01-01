using CoolPropSharp.Data;
using CoolPropSharp.Helmholtz;
using CoolPropSharp.Helmholtz.Residual;
using CoolPropSharp.Numerics;
using CoolPropSharp.PureFluids;
using CoolPropSharp.PureFluids.Equilibrium;

namespace CoolPropSharp.Cubics;

/// <summary>
/// An ordinary fluid whose residual part is replaced by the generalised equation of Xiang and Deiters. The ideal gas, the
/// acentric factor, the lowest temperature and the transport equations remain those of the fluid. The critical point and the
/// pressure at the triple point are those of the new equation.
/// </summary>
/// <remarks>
/// The equation itself is not cubic, see <see cref="XiangDeitersEquation"/>. It is here because it serves the same purpose as
/// the cubic equations. It is made from the reducing point of the fluid, with its density, and from the acentric factor.
/// </remarks>
internal static class XiangDeitersVariant
{
    /// <summary>Returns the data of a fluid with this equation as its residual part.</summary>
    /// <param name="fluid">The data of the fluid.</param>
    /// <param name="name">The name of the result.</param>
    public static FluidData Create(FluidData fluid, string name)
    {
        StatePoint reducing = fluid.EquationOfState.Reducing;
        IHelmholtzTerm term = XiangDeitersEquation.CreateTerm(
            reducing.Temperature,
            reducing.Pressure,
            reducing.MolarDensity,
            fluid.EquationOfState.AcentricFactor,
            CubicVariant.GasConstantOfConstants);

        EquationOfStateData data = fluid.EquationOfState with
        {
            IsPseudoPure = false,
            ResidualTerms = [new ReadyTermData(term, HighestDelta: double.PositiveInfinity, HasTwoTransitions: true)],
            CaloricAnchor = null,
            HighestSaturationPressure = null,
            HighestSaturationTemperature = null,
            Superancillary = null,
            CriticalSplines = null,
        };
        var equation = EquationOfState.Create(data);
        StatePoint critical = CriticalPointOf(equation);
        double coldest = data.TripleTemperature;
        SaturatedPhases phases = BoilingAt(equation, coldest);
        StatePoint liquid = CubicVariant.ToStatePoint(phases.Liquid);
        StatePoint vapour = CubicVariant.ToStatePoint(phases.Vapour);
        return fluid with
        {
            BeforeReplacement = fluid,
            Identity = fluid.Identity with { Name = name },
            Critical = critical,
            TripleLiquid = liquid,
            TripleVapour = vapour,
            SaturationCurves = SaturationFit.To(temperature => BoilingAt(equation, temperature), critical, coldest),
            EquationOfState = data with { ColdestSaturatedLiquid = liquid, ColdestSaturatedVapour = vapour },
        };
    }

    private static SaturatedPhases BoilingAt(EquationOfState equation, double temperature)
    {
        const double Thinnest = 1e-12;
        const double Densest = 5;
        (double liquid, double vapour) = EqualAreaConstruction.SolveBetween(
            equation, temperature, Thinnest * equation.ReducingDensity, Densest * equation.ReducingDensity)
            ?? throw new SolutionNotFoundException($"The equation has no liquid and vapour in equilibrium at {temperature} K.");
        return SaturatedPhases.At(temperature, equation.PressureAt(temperature, vapour).Pressure, liquid, vapour);
    }

    /// <summary>
    /// Returns the point at which the last isotherm with a falling pressure ends. It is not exactly the critical point from
    /// which the equation was made.
    /// </summary>
    private static StatePoint CriticalPointOf(EquationOfState equation)
    {
        const double LargestDeviation = 0.1;
        double temperature = BracketedRoot.Brent(
            t => equation.PressureAt(t, FlattestDensityAt(equation, t)).First,
            equation.ReducingTemperature * (1 - LargestDeviation),
            equation.ReducingTemperature * (1 + LargestDeviation)).Require("the critical temperature");
        double density = FlattestDensityAt(equation, temperature);
        return new StatePoint(
            temperature, equation.PressureAt(temperature, density).Pressure, density, MolarEnthalpy: null, MolarEntropy: null);
    }

    /// <summary>
    /// Returns the density in mol/m³ at which the pressure rises least. An equation with two transitions has two such
    /// densities, and the one that counts is found by comparing many. See <see cref="TwoTransitions"/>.
    /// </summary>
    private static double FlattestDensityAt(EquationOfState equation, double temperature)
    {
        const int Points = 100;
        const double Lowest = 0.5;
        const double Highest = 1.7;
        const double Distance = (Highest - Lowest) / Points;
        double SlopeAt(double reducedDensity) =>
            equation.PressureAt(temperature, reducedDensity * equation.ReducingDensity).First;

        double nearest = Enumerable.Range(0, Points + 1).Select(i => Lowest + i * Distance).MinBy(SlopeAt);
        return equation.ReducingDensity * Minimum.Golden(SlopeAt, nearest - Distance, nearest + Distance);
    }
}
