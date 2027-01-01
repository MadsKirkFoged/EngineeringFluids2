using CoolPropSharp.Data;
using CoolPropSharp.Data.Reading;
using CoolPropSharp.Helmholtz;
using CoolPropSharp.Helmholtz.IdealGas;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Helmholtz;

/// <summary>Tests of complete equations of state.</summary>
[TestClass]
public sealed class HelmholtzEnergyTests
{
    /// <summary>
    /// Values from table 6 of the IAPWS-95 release, IAPWS R6-95(2018), "Revised Release on the IAPWS Formulation
    /// 1995". They are given with nine digits.
    /// </summary>
    [TestMethod]
    public void WaterReproducesTheTestValuesOfIapws95At500K()
    {
        FluidData water = FluidLibrary.Shipped.Find("Water");
        double tau = 647.096 / 500;
        double delta = 838.025 / 322;

        HelmholtzDerivatives residual = HelmholtzEnergyFactory.CreateResidual(water.EquationOfState).At(tau, delta);
        HelmholtzDerivatives ideal = HelmholtzEnergyFactory.CreateIdealGas(water.EquationOfState).At(tau, delta);

        AssertClose(-0.342693206e1, residual.Value, 1e-8);
        AssertClose(-0.364366650, residual.Delta, 1e-8);
        AssertClose(0.856063701, residual.DeltaDelta, 1e-8);
        AssertClose(-0.581403435e1, residual.Tau, 1e-8);
        AssertClose(-0.223440737e1, residual.TauTau, 1e-8);
        AssertClose(-0.112176915e1, residual.DeltaTau, 1e-8);

        AssertClose(0.204797733e1, ideal.Value, 1e-8);
        AssertClose(0.384236747, ideal.Delta, 1e-8);
        AssertClose(-0.147637878, ideal.DeltaDelta, 1e-8);
        AssertClose(0.904611106e1, ideal.Tau, 1e-8);
        AssertClose(-0.193249185e1, ideal.TauTau, 1e-8);
        AssertClose(0, ideal.DeltaTau, 0);
    }

    /// <summary>
    /// From the same table. This state is so close to the critical point that the non-analytic terms count.
    /// </summary>
    [TestMethod]
    public void WaterReproducesTheTestValuesOfIapws95NearTheCriticalPoint()
    {
        FluidData water = FluidLibrary.Shipped.Find("Water");
        double tau = 647.096 / 647;
        double delta = 358.0 / 322;

        HelmholtzDerivatives residual = HelmholtzEnergyFactory.CreateResidual(water.EquationOfState).At(tau, delta);

        AssertClose(-0.121202657e1, residual.Value, 1e-8);
        AssertClose(-0.714012024, residual.Delta, 1e-8);
        AssertClose(0.475730696, residual.DeltaDelta, 1e-8);
        AssertClose(-0.321722501e1, residual.Tau, 1e-8);
        AssertClose(-0.996029507e1, residual.TauTau, 1e-8);
        AssertClose(-0.133214720e1, residual.DeltaTau, 1e-8);
    }

    /// <summary>
    /// Values recorded from the original CoolProp 8.1.0 (docs/behaviour/02-helmholtz-terms.md, section 12.2). The
    /// fluids together use every kind of residual term in the data folder.
    /// </summary>
    [TestMethod]
    [DataRow("Water", 500, 46517.487278013294, -3.4269320568155854, -0.36436665036388133, -5.8140343523841596)]
    [DataRow("Water", 647.096, 17873.727995609057, -1.1286403841498263, -0.7705590295466399, -3.054381456453346)]
    [DataRow("CarbonDioxide", 310, 8000, -0.7525674116915614, -0.806507412969128, -1.8609292764637662)]
    [DataRow("Ammonia", 420, 12000, -0.9150827920460054, -0.7599361106501374, -2.344820293552389)]
    [DataRow("Methanol", 400, 20000, -3.5722188269146966, -0.5206403070062972, -6.8824158902489145)]
    [DataRow("R125", 300, 9000, -2.0341552677291252, -0.5808757998778854, -4.321393373171331)]
    [DataRow("Nitrogen", 300, 100, -0.00044831781044368216, -0.04935078999456802, -0.01363741160220822)]
    [DataRow("Helium", 10, 5000, -0.11080337425568908, -0.36726953069286755, -0.38191387150261064)]
    [DataRow("R134a", 350, 1000, -0.3080315867596869, -1.4565746657108103, -0.7635405531837894)]
    [DataRow("n-Propane", 300, 100, -0.038446789027382335, -1.9174397389011013, -0.06717896554739647)]
    public void TheResidualPartEqualsThatOfTheOriginal(
        string fluid, double temperature, double density, double value, double deltaDerivative, double tauDerivative)
    {
        EquationOfStateData equation = FluidLibrary.Shipped.Find(fluid).EquationOfState;

        HelmholtzDerivatives residual = HelmholtzEnergyFactory.CreateResidual(equation).At(
            equation.Reducing.Temperature / temperature, density / equation.Reducing.MolarDensity);

        AssertClose(value, residual.Value, 1e-13);
        AssertClose(deltaDerivative, residual.Delta, 1e-13);
        AssertClose(tauDerivative, residual.Tau, 1e-13);
    }

    /// <summary>Recorded from the original in the same way.</summary>
    [TestMethod]
    [DataRow("Water", 500, 46517.487278013294, 2.047977334795937, 9.046111061752395)]
    [DataRow("CarbonDioxide", 310, 8000, -1.5325233983602804, 7.976147030568246)]
    [DataRow("Ammonia", 420, 12000, -1.4676356057150015, 8.893167029374174)]
    [DataRow("Methanol", 400, 20000, 3.4182662654917504, 8.491983605284918)]
    [DataRow("R125", 300, 9000, -2.8824537256101506, 14.62648217278614)]
    [DataRow("Nitrogen", 300, 100, -19.655373974216893, 5.93726956480815)]
    [DataRow("Helium", 10, 5000, -1.8122369113159273, 3.3546772119746326)]
    [DataRow("R134a", 350, 1000, -6.20118193758786, 14.54145047441736)]
    [DataRow("n-Propane", 300, 100, -4.025911245922086, 8.31204043923903)]
    public void TheIdealGasPartEqualsThatOfTheOriginal(
        string fluid, double temperature, double density, double value, double tauDerivative)
    {
        EquationOfStateData equation = FluidLibrary.Shipped.Find(fluid).EquationOfState;

        HelmholtzDerivatives ideal = HelmholtzEnergyFactory.CreateIdealGas(equation).At(
            equation.Reducing.Temperature / temperature, density / equation.Reducing.MolarDensity);

        AssertClose(value, ideal.Value, 1e-13);
        AssertClose(tauDerivative, ideal.Tau, 1e-13);
    }

    /// <summary>
    /// The second equation in the methanol file (Piazza and Span, 2013) is never used by the library, but it is the
    /// only one with the association term. The numbers were recorded from the original CoolProp 8.1.0 after adding
    /// that equation to it as a new fluid.
    /// </summary>
    [TestMethod]
    [DataRow(300, 24000, -7.094040234888093, -0.43951339348587526, -8.28026317818768)]
    [DataRow(450, 2000, -0.5983093213033877, -2.584078386992939, -3.0189378907525715)]
    public void AnEquationWithTheAssociationTermEqualsThatOfTheOriginal(
        double temperature, double density, double value, double deltaDerivative, double tauDerivative)
    {
        DataNode file = DataNode.ParseAll(DataArchive.ReadText("fluids/Methanol.json"), "Methanol.json").Single();
        EquationOfStateData equation = EquationOfStateReader.Read(file.Children("EOS")[1]);
        Assert.IsTrue(equation.ResidualTerms.OfType<AssociatingTermData>().Any());

        HelmholtzDerivatives residual = HelmholtzEnergyFactory.CreateResidual(equation).At(
            equation.Reducing.Temperature / temperature, density / equation.Reducing.MolarDensity);

        AssertClose(value, residual.Value, 1e-13);
        AssertClose(deltaDerivative, residual.Delta, 1e-13);
        AssertClose(tauDerivative, residual.Tau, 1e-13);
    }

    /// <summary>
    /// At the critical point of water the heat capacity depends completely on how the singularity is avoided. The
    /// value 36610.524399306 J/(mol·K) is recorded from the original CoolProp 8.1.0 (specification 02, section 12.2).
    /// </summary>
    [TestMethod]
    public void TheHeatCapacityExactlyAtTheCriticalPointOfWaterEqualsThatOfTheOriginal()
    {
        EquationOfStateData equation = FluidLibrary.Shipped.Find("Water").EquationOfState;
        double delta = 17873.727995609057 / equation.Reducing.MolarDensity;

        double residual = HelmholtzEnergyFactory.CreateResidual(equation).At(1, delta).TauTau;
        double ideal = HelmholtzEnergyFactory.CreateIdealGas(equation).At(1, delta).TauTau;

        AssertClose(36610.524399306, -equation.GasConstant * (residual + ideal), 1e-9);
    }

    [TestMethod]
    public void EveryDerivativeOfEveryFluidMatchesAFiniteDifference()
    {
        (double Tau, double Delta)[] points = [(1.4, 0.4), (0.8, 1.5), (1.1, 2.2)];
        Parallel.ForEach(FluidLibrary.Shipped.Names, name =>
        {
            EquationOfStateData equation = FluidLibrary.Shipped.Find(name).EquationOfState;
            HelmholtzEnergy residual = HelmholtzEnergyFactory.CreateResidual(equation);
            HelmholtzEnergy ideal = HelmholtzEnergyFactory.CreateIdealGas(equation);
            foreach ((double tau, double delta) in points)
            {
                NumericalDerivatives.AssertAreCorrect(residual, tau, delta, tolerance: 1e-8, name);
                NumericalDerivatives.AssertAreCorrect(ideal, tau, delta, tolerance: 1e-8, name);
            }
        });
    }

    /// <summary>
    /// The third virial coefficient is the second derivative in the limit of zero density. It must not be lost in
    /// rounding at delta = 1e-12, the density at which the virial coefficients are calculated.
    /// </summary>
    [TestMethod]
    [DataRow("Water")]
    [DataRow("Nitrogen")]
    [DataRow("R134a")]
    [DataRow("HeavyWater")]
    public void DerivativesInDensityKeepTheirAccuracyAtVeryLowDensity(string fluid)
    {
        EquationOfStateData equation = FluidLibrary.Shipped.Find(fluid).EquationOfState;
        HelmholtzEnergy residual = HelmholtzEnergyFactory.CreateResidual(equation);

        HelmholtzDerivatives limit = residual.At(0.9, 1e-12);
        const double Step = 1e-5;
        HelmholtzDerivatives nearby = residual.At(0.9, Step);
        double extrapolated = nearby.DeltaDelta
                              - Step * nearby.DeltaDeltaDelta
                              + Step * Step / 2 * nearby.DeltaDeltaDeltaDelta;

        AssertClose(extrapolated, limit.DeltaDelta, 1e-8);
    }

    [TestMethod]
    public void AddingAnOffsetCreatesANewEnergyAndLeavesTheOldOneUnchanged()
    {
        var original = new HelmholtzEnergy([new LeadTerm(1, 2), new LogTauTerm(3)]);
        double before = original.At(1.2, 0.7).Value;

        HelmholtzEnergy shifted = original.With(new OffsetTerm(0.5, 0.25));

        Assert.AreEqual(before, original.At(1.2, 0.7).Value);
        Assert.AreEqual(before + 0.5 + 0.25 * 1.2, shifted.At(1.2, 0.7).Value, 1e-14);
    }

    [TestMethod]
    public void ThePrefactorMultipliesTheValueAndAllDerivatives()
    {
        HelmholtzDerivatives plain = new HelmholtzEnergy([new LeadTerm(1, 2), new LogTauTerm(3)]).At(1.2, 0.7);
        HelmholtzDerivatives tripled = new HelmholtzEnergy([new LeadTerm(1, 2), new LogTauTerm(3)], 3).At(1.2, 0.7);

        AssertClose(3 * plain.Value, tripled.Value, 1e-15);
        AssertClose(3 * plain.Tau, tripled.Tau, 1e-15);
        AssertClose(3 * plain.DeltaDelta, tripled.DeltaDelta, 1e-15);
        AssertClose(3 * plain.TauTauTauTau, tripled.TauTauTauTau, 1e-15);
    }

    private static void AssertClose(double expected, double actual, double relativeTolerance) =>
        Assert.AreEqual(expected, actual, relativeTolerance * Math.Abs(expected));
}
