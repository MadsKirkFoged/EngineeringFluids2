using CoolPropSharp.Mixtures.Equilibrium;
using CoolPropSharp.Mixtures.MultiFluid;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures.Equilibrium;

[TestClass]
public sealed class EquilibriumSolverTests
{
    [TestMethod]
    [DataRow(1e5, 0.0)]
    [DataRow(1e6, 0.0)]
    [DataRow(1e6, 0.4)]
    [DataRow(3e6, 1.0)]
    public void The_slope_of_the_pressure_is_that_of_neighbouring_states(double pressure, double quality)
    {
        const double Step = 1e-4; // of ln T
        MultiFluidEquation equation = MixtureFactory.EquationOf(["Methane", "Ethane", "n-Propane"]);
        var composition = new Composition(0.5, 0.3, 0.2);
        var flash = new QualityFlash(equation, composition);
        PhasePair pair = flash.AtPressure(pressure, quality);
        double LogPressureAt(double shift) =>
            Math.Log(flash.AtTemperature(pair.Temperature * Math.Exp(shift), quality).Pressure);

        double? slope = new EquilibriumSolver(equation, composition).SlopeOfPressure(pair);

        double expected = (LogPressureAt(Step) - LogPressureAt(-Step)) / (2 * Step);
        Assert.AreEqual(expected, slope!.Value, 1e-5 * expected);
    }
}
