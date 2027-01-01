using CoolPropSharp.Data;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Data;

/// <summary>
/// Tests of what is read from the fluid files of CoolProp. The counts were made independently with a script over the files and
/// are listed in docs/behaviour/01-fluid-data.md.
/// </summary>
[TestClass]
public sealed class FluidDataTests
{
    private static readonly Lazy<FluidData[]> s_allFluids = new(
        () => [.. FluidIndex.Read().Where(entry => entry.Folder == "fluids").AsParallel().AsOrdered()
            .Select(entry => FluidLibrary.Shipped.Find(entry.Name))]);

    private static FluidData[] AllFluids => s_allFluids.Value;

    [TestMethod]
    public void EveryFluidFileCanBeRead()
    {
        Assert.AreEqual(137, AllFluids.Length);
        Assert.AreEqual(6, AllFluids.Count(fluid => fluid.EquationOfState.IsPseudoPure));
    }

    [TestMethod]
    public void OptionalBlocksAreReadWhereTheyExist()
    {
        AssertCount(126, fluid => fluid.Environment is not null, "environmental data");
        AssertCount(76, fluid => fluid.FormationEnthalpy is not null, "formation enthalpy");
        AssertCount(131, fluid => fluid.EquationOfState.Superancillary is not null, "superancillary");
        AssertCount(63, fluid => fluid.EquationOfState.CriticalSplines is not null, "critical splines");
        AssertCount(109, fluid => fluid.SurfaceTension is not null, "surface tension");
        AssertCount(30, fluid => fluid.MeltingLine is not null, "melting line");
        AssertCount(110, fluid => fluid.SaturationCurves.LiquidEnthalpy is not null, "enthalpy curve");
        AssertCount(
            6,
            fluid => fluid.SaturationCurves.BubblePressure != fluid.SaturationCurves.DewPressure,
            "different curves for bubble and dew pressure");

        static void AssertCount(int expected, Func<FluidData, bool> hasBlock, string block) =>
            Assert.AreEqual(expected, AllFluids.Count(hasBlock), block);
    }

    [TestMethod]
    public void TransportModelsAreReadInTheirDifferentForms()
    {
        ViscosityData?[] viscosities = [.. AllFluids.Select(fluid => fluid.Transport?.Viscosity)];
        Assert.AreEqual(15, viscosities.OfType<CorrespondingStatesViscosityData>().Count());
        Assert.AreEqual(4, viscosities.OfType<ResidualEntropyViscosityData>().Count());
        Assert.AreEqual(2, viscosities.OfType<ChungViscosityData>().Count());
        Assert.AreEqual(8, viscosities.OfType<BuiltInViscosityData>().Count());
        Assert.AreEqual(47, viscosities.OfType<StagedViscosityData>().Count());

        StagedViscosityData[] staged = [.. viscosities.OfType<StagedViscosityData>()];
        Assert.AreEqual(16, staged.Count(model => model.Dilute is FormulaDiluteViscosityData));
        Assert.AreEqual(18, staged.Count(model => model.Dilute is CollisionIntegralDiluteViscosityData));
        Assert.AreEqual(8, staged.Count(model => model.Dilute is PowersDiluteViscosityData));
        Assert.AreEqual(18, staged.Count(model => model.InitialDensity is RainwaterFriendViscosityData));
        Assert.AreEqual(15, staged.Count(model => model.InitialDensity is null));
        Assert.AreEqual(20, staged.Count(model => model.HigherOrder is BatschinskiHildebrandViscosityData));
        Assert.AreEqual(3, staged.Count(model => model.HigherOrder is FrictionTheoryViscosityData));
        Assert.AreEqual(48, AllFluids.Count(fluid => fluid.Transport?.LennardJones is not null));

        ConductivityData?[] conductivities = [.. AllFluids.Select(fluid => fluid.Transport?.Conductivity)];
        Assert.AreEqual(17, conductivities.OfType<CorrespondingStatesConductivityData>().Count());
        Assert.AreEqual(5, conductivities.OfType<BuiltInConductivityData>().Count());

        StagedConductivityData[] stagedConductivities = [.. conductivities.OfType<StagedConductivityData>()];
        Assert.AreEqual(50, stagedConductivities.Length);
        Assert.AreEqual(33, stagedConductivities.Count(model => model.Dilute is PolynomialRatioDiluteConductivityData));
        Assert.AreEqual(
            3, stagedConductivities.Count(model => model.Dilute is ViscosityAndPowersDiluteConductivityData));
        Assert.AreEqual(35, stagedConductivities.Count(model => model.Residual is PolynomialResidualConductivityData));
        Assert.AreEqual(45, stagedConductivities.Count(model => model.Critical is OlchowySengersData));
    }

    [TestMethod]
    public void OnlyTheFirstEquationOfStateIsUsed()
    {
        // Ammonia: the new equation of Gao et al. comes first, that of Tillner-Roth et al. (1993) second.
        Assert.AreEqual("Gao-JPCRD-2023", FluidLibrary.Shipped.Find("Ammonia").EquationOfState.Reference);
    }

    [TestMethod]
    public void OnlyTheFirstTransportModelIsUsed()
    {
        Assert.AreEqual("Huber-IJR-2016-R1234", FluidLibrary.Shipped.Find("R1234yf").Transport!.Viscosity!.Reference);
    }

    /// <summary>Propyne lists a triple-point temperature of 170.5 K, but its equation starts at 273 K.</summary>
    [TestMethod]
    public void TheTriplePointIsTheColdestSaturationStateOfTheEquation()
    {
        Assert.AreEqual(273, FluidLibrary.Shipped.Find("Propyne").EquationOfState.TripleTemperature);
    }

    [TestMethod]
    public void TheReducingPointIsKeptApartFromTheCriticalPoint()
    {
        FluidData methanol = FluidLibrary.Shipped.Find("Methanol");

        Assert.AreEqual(513.38, methanol.EquationOfState.Reducing.Temperature);
        Assert.AreEqual(512.5, methanol.Critical.Temperature);
    }

    [TestMethod]
    public void NamesThatDifferOnlyInCaseAreKeptApart()
    {
        NonAnalyticCoefficients water = FluidLibrary.Shipped.Find("Water").EquationOfState.ResidualTerms
            .OfType<NonAnalyticTermData>().Single().Rows[0];

        // Table 2 of the IAPWS-95 release, term 55.
        Assert.AreEqual(3.5, water.SmallA);
        Assert.AreEqual(0.85, water.SmallB);
        Assert.AreEqual(0.32, water.A);
        Assert.AreEqual(0.2, water.B);
        Assert.AreEqual(28, water.C);
        Assert.AreEqual(700, water.D);
    }

    [TestMethod]
    public void AnAlyLeeHeatCapacityBecomesAPolynomialAndVibrations()
    {
        // The file of n-heptane has two Aly-Lee blocks. Only the first has a constant part.
        var terms = FluidLibrary.Shipped.Find("n-Heptane").EquationOfState.IdealGasTerms;

        Assert.AreEqual(1, terms.OfType<HeatCapacityPolynomialData>().Count());
        Assert.IsTrue(terms.OfType<PlanckEinsteinTermData>().SelectMany(term => term.Rows).All(row => row.Theta < 0));
        Assert.IsTrue(terms.OfType<PlanckEinsteinTermData>().SelectMany(term => term.Rows).Any(row => row.D == 1));
    }

    /// <summary>
    /// Published check value: 1356.76 MPa at 320 K for ice VI, Wagner et al., J. Phys. Chem. Ref. Data 40 (2011)
    /// 043103. The original gives 1337.45 MPa because of two swapped digits in its data file.
    /// </summary>
    [TestMethod]
    public void TheMeltingPressureOfIceViIsCorrected()
    {
        var iceVi = (ReducedTemperatureMeltingSegmentData)FluidLibrary.Shipped.Find("Water").MeltingLine!.Segments[3];

        double pressure = MeltingPressure(iceVi, 320);

        Assert.AreEqual(1356.76e6, pressure, 0.005e6);
    }

    /// <summary>The curves of ice V and ice VI meet at their triple point with the liquid.</summary>
    [TestMethod]
    public void TheMeltingCurvesOfIceVAndIceViMeet()
    {
        var segments = FluidLibrary.Shipped.Find("Water").MeltingLine!.Segments;

        double endOfIceV = MeltingPressure((ReducedTemperatureMeltingSegmentData)segments[2], 273.31);

        Assert.AreEqual(endOfIceV, segments[3].ReferencePressure, 1e-5 * endOfIceV);
    }

    /// <summary>
    /// The potential of R11 is 1 by definition and no substance exceeds about 16. The original returns 99999999 for
    /// eleven fluids, its marker for "unknown" with the wrong sign.
    /// </summary>
    [TestMethod]
    public void AnUnknownOzoneDepletionPotentialIsNotReportedAsANumber()
    {
        Assert.IsNull(FluidLibrary.Shipped.Find("R1233zd(E)").Environment!.OzoneDepletionPotential);
        Assert.AreEqual(1, FluidLibrary.Shipped.Find("R11").Environment!.OzoneDepletionPotential);
        Assert.IsTrue(AllFluids.All(fluid => fluid.Environment?.OzoneDepletionPotential is null or (>= 0 and < 20)));
    }

    /// <summary>The number of blocks of each kind shows that no block was skipped.</summary>
    [TestMethod]
    public void AllKindsOfTermsAreRead()
    {
        HelmholtzTermData[] residual = [.. AllFluids.SelectMany(fluid => fluid.EquationOfState.ResidualTerms)];
        Assert.AreEqual(135 + 11 + 1 + 1, residual.OfType<ExponentialTermData>().Count());
        Assert.AreEqual(79, residual.OfType<GaussianTermData>().Count());
        Assert.AreEqual(2, residual.OfType<NonAnalyticTermData>().Count());
        Assert.AreEqual(1, residual.OfType<GaoBTermData>().Count());

        HelmholtzTermData[] ideal = [.. AllFluids.SelectMany(fluid => fluid.EquationOfState.IdealGasTerms)];
        Assert.AreEqual(137, ideal.OfType<LeadTermData>().Count());
        Assert.AreEqual(137, ideal.OfType<LogTauTermData>().Count());
        Assert.AreEqual(55, ideal.OfType<OffsetTermData>().Count());
        Assert.AreEqual(17, ideal.OfType<PowerTermData>().Count());
    }

    /// <summary>
    /// The files of R407C, R410A and R507A list three exponents for two factors. Like the original we ignore the
    /// last one.
    /// </summary>
    [TestMethod]
    public void ASurplusExponentInTheConductivityDataIsIgnored()
    {
        var conductivity = (StagedConductivityData)FluidLibrary.Shipped.Find("R407C").Transport!.Conductivity!;
        var dilute = (PolynomialRatioDiluteConductivityData)conductivity.Dilute;

        CollectionAssert.AreEqual(
            new PowerCoefficients[] { new(-0.009628, 0), new(7.638e-05, 1) }, dilute.Numerator.ToArray());
    }

    private static double MeltingPressure(ReducedTemperatureMeltingSegmentData segment, double temperature)
    {
        double reduced = temperature / segment.ReferenceTemperature;
        return segment.ReferencePressure
               * (1 + segment.Rows.Sum(row => row.Factor * (Math.Pow(reduced, row.Exponent) - 1)));
    }
}
