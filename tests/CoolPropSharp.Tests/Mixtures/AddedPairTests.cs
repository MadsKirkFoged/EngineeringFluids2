using CoolPropSharp.Data;
using CoolPropSharp.Helmholtz;
using CoolPropSharp.Mixtures.Interactions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures;

/// <summary>Checks the pairs of fluids that CoolProp does not have, or has with older parameters, against their publications.</summary>
[TestClass]
public sealed class AddedPairTests
{
    private static readonly MixtureOptions s_newer = new() { UseNewerInteractions = true };

    /// <summary>
    /// R. Akasaka, S. Fukuda and Y. Higashi, ACS Omega 10 (2025) 4774, table 9: 0.4 mol of R1123 per mol at 300 K. The densities
    /// are in mol/dm3 and the pressures in MPa. The parameters are printed with five or six digits, so the last digits can differ.
    /// </summary>
    [TestMethod]
    [DataRow("R32", 16, 8.594334, 339.1570, 7.280783)]
    [DataRow("R1234yf", 11, 9.606253, 353.6620, 4.786458)]
    [DataRow("n-Propane", 12, 14.07711, 343.2350, 5.341613)]
    public void R1123_has_the_published_pressures(
        string partner, double density, double pressure, double reducingTemperature, double reducingDensity)
    {
        MultiFluidModel mixture = MultiFluidModel.Create(["R1123", partner], new Composition(0.4, 0.6));

        Assert.AreEqual(reducingTemperature, mixture.Constant(Property.ReducingTemperature), 1e-4);
        Assert.AreEqual(reducingDensity, mixture.Constant(Property.ReducingMolarDensity) / 1000, 1e-5);
        Assert.AreEqual(pressure, PressureAt(mixture, 300, 1000 * density), 2.5e-5 * pressure);
    }

    /// <summary>
    /// R. Beckmueller and others, Cryogenics 140 (2024) 103817, table 6: 0.4 mol of hydrogen per mol. Density in mol/m3, pressure
    /// in MPa, heat capacity in J/(mol K), speed of sound in m/s.
    /// </summary>
    [TestMethod]
    [DataRow("Argon", 110, 1000, 0.847037024, 25.75636847, 237.0698488)]
    [DataRow("Argon", 110, 35000, 41.11072692, 33.91909797, 761.942469)]
    [DataRow("Argon", 180, 10000, 12.91377959, 37.03931193, 331.5672301)]
    [DataRow("Argon", 250, 25000, 77.1085575, 31.14942031, 681.4962467)]
    [DataRow("Neon", 35, 2000, 0.513944845, 26.10526339, 184.6023706)]
    [DataRow("Neon", 35, 45000, 15.67576712, 26.39817742, 598.1471669)]
    [DataRow("Neon", 50, 8000, 2.648152619, 33.78723879, 226.1431589)]
    [DataRow("Neon", 80, 40000, 55.17395369, 31.01954658, 721.7659519)]
    public void Hydrogen_with_argon_and_neon_has_the_published_properties(
        string gas, double temperature, double density, double pressure, double heatCapacity, double speedOfSound)
    {
        const double Tolerance = 5e-6;
        MultiFluidModel mixture = MultiFluidModel.Create([gas, "Hydrogen"], new Composition(0.6, 0.4), s_newer);
        MixtureState state = mixture.StateAt(
            Property.MolarDensity, density, Property.Temperature, temperature, Phase.Gas);

        Assert.AreEqual(pressure, state.Pressure / 1e6, Tolerance * pressure);
        Assert.AreEqual(heatCapacity, state[Property.MolarIsobaricHeatCapacity], Tolerance * heatCapacity);
        Assert.AreEqual(speedOfSound, state[Property.SpeedOfSound], Tolerance * speedOfSound);
    }

    [TestMethod]
    public void The_newer_parameters_are_not_used_unless_asked_for()
    {
        BinaryInteraction argon = MultiFluidModel.Create(["Argon", "Hydrogen"], new Composition(0.6, 0.4)).InteractionBetween(0, 1);
        BinaryInteraction neon = MultiFluidModel.Create(["Neon", "Hydrogen"], new Composition(0.6, 0.4)).InteractionBetween(0, 1);

        Assert.AreEqual((1.0, 1.0, 0.0), (argon.TemperatureGamma, argon.VolumeGamma, argon.DepartureFactor));
        Assert.AreEqual((0.83639, 1.0, 0.0), (neon.TemperatureGamma, neon.VolumeGamma, neon.DepartureFactor));
    }

    /// <summary>
    /// T. Neumann and others, Int. J. Thermophys. 44 (2023) 178, table 4: betaT, gammaT, betaV and gammaV. The database of
    /// Clapeyron.jl has the same numbers. The order of the fluids is that of the table.
    /// </summary>
    [TestMethod]
    [DataRow("SulfurDioxide", "Water", 1.019562, 0.916311, 1.094032, 0.962547)]
    [DataRow("SulfurDioxide", "Nitrogen", 1.045874, 1.194659, 0.903625, 1.215581)]
    [DataRow("Chlorine", "SulfurDioxide", 1.015678, 0.927820, 1.024354, 1.016621)]
    [DataRow("Nitrogen", "Ammonia", 1.057512, 0.952705, 0.739937, 1.447261)]
    [DataRow("CarbonMonoxide", "Ammonia", 1.057512, 0.952705, 0.739937, 1.707000)]
    [DataRow("Methane", "Ammonia", 1.022371, 0.940156, 1.006058, 1.069834)]
    [DataRow("Hydrogen", "Ammonia", 0.988240, 1.126600, 1.010300, 0.729800)]
    public void Pairs_of_EOS_CG_have_the_published_parameters(
        string first, string second, double betaT, double gammaT, double betaV, double gammaV)
    {
        MultiFluidModel mixture = MultiFluidModel.Create([first, second], new Composition(0.5, 0.5));
        BinaryInteraction pair = mixture.InteractionBetween(0, 1);

        Assert.AreEqual(
            (betaT, gammaT, betaV, gammaV), (pair.TemperatureBeta, pair.TemperatureGamma, pair.VolumeBeta, pair.VolumeGamma));
        Assert.AreEqual(second == "Ammonia" && first == "Hydrogen" ? 1 : 0, pair.DepartureFactor);
        double pressure = mixture.StateAt(Property.Temperature, 450, Property.Pressure, 1e5).Pressure;
        Assert.AreEqual(1e5, pressure, 1e-4);
    }

    /// <summary>
    /// Table 4 of the same article also has pairs that nobody measured. Their numbers are those of the linear rule, so they are an
    /// estimate and are not in the data. Differences of up to 1.5e-4 in
    /// gammaT and 1.5e-3 in gammaV remain, probably because the article used slightly different critical points.
    /// </summary>
    [TestMethod]
    [DataRow("SulfurDioxide", "Argon", 1.141020, 1.021291)]
    [DataRow("SulfurDioxide", "CarbonMonoxide", 1.177903, 1.007241)]
    [DataRow("SulfurDioxide", "Hydrogen", 1.940852, 1.035171)]
    [DataRow("HydrogenChloride", "Argon", 1.074563, 1.001236)]
    [DataRow("HydrogenChloride", "Hydrogen", 1.724556, 1.005948)]
    [DataRow("HydrogenChloride", "Oxygen", 1.069638, 1.001592)]
    [DataRow("Chlorine", "Hydrogen", 1.914078, 1.035410)]
    [DataRow("Ammonia", "Oxygen", 1.118566, 1.000002)]
    public void Unmeasured_pairs_of_EOS_CG_are_the_linear_estimate(
        string first, string second, double gammaT, double gammaV)
    {
        FluidData[] fluids = [FluidLibrary.Shipped.Find(first), FluidLibrary.Shipped.Find(second)];
        BinaryInteraction pair = EstimatedInteraction.Of(fluids[0], fluids[1], InteractionEstimate.Linear);

        Assert.AreEqual(gammaT, pair.TemperatureGamma, 1.5e-4);
        Assert.AreEqual(gammaV, pair.VolumeGamma, 1.5e-3);
        Assert.IsNull(BinaryPairLibrary.Shipped.Find(fluids[0], fluids[1]));
    }

    /// <summary>The function of hydrogen and ammonia, evaluated as it is printed in table 5 of the same article.</summary>
    [TestMethod]
    [DataRow(1.3, 0.4)]
    [DataRow(0.7, 1.8)]
    public void Hydrogen_and_ammonia_have_the_published_departure(double tau, double delta)
    {
        double expected =
            -3.73558 * delta * Math.Pow(tau, 1.28) * Math.Exp(-delta)
            - 7.47092 * Math.Pow(delta, 2) * Math.Pow(tau, 2.05) * Math.Exp(-delta)
            + 1.98413 * delta * Math.Pow(tau, 2.6) * Bell(0.61, 2.06, 0.79, 0.8)
            + 1.87191 * Math.Pow(delta, 2) * Math.Pow(tau, 3.13) * Bell(1.6, 1.74, 2.1, 1.62);

        HelmholtzEnergy function = DepartureFunctionLibrary.Shipped.Find("Hydrogen-Ammonia");

        Assert.AreEqual(expected, function.At(tau, delta).Value, 1e-13);

        double Bell(double eta, double beta, double gamma, double epsilon) =>
            Math.Exp(-eta * Math.Pow(delta - epsilon, 2) - beta * Math.Pow(tau - gamma, 2));
    }

    /// <summary>M. O. McLinden and others, NIST IR 8570 (2025), table 4-3. Only betaT and gammaT were fitted.</summary>
    [TestMethod]
    public void R1132a_and_R1234yf_have_the_published_parameters()
    {
        BinaryInteraction pair = MultiFluidModel.Create(["R1132a", "R1234yf"], new Composition(0.5, 0.5)).InteractionBetween(0, 1);

        Assert.AreEqual((0.9921, 1.0169, 1.0, 1.0, 0.0), (
            pair.TemperatureBeta, pair.TemperatureGamma, pair.VolumeBeta, pair.VolumeGamma, pair.DepartureFactor));
    }

    /// <summary>
    /// I. H. Bell and E. W. Lemmon, J. Chem. Eng. Data 61 (2016) 3752, supporting information, table S3 (tier 2). CoolProp only has the
    /// pairs of tier 1. The library has those of tier 2 whose median error of the boiling pressure is at most 10 % for at least five
    /// measurements.
    /// </summary>
    [TestMethod]
    [DataRow("CarbonDioxide", "Ethanol", 0.99635, 1.10179)]
    [DataRow("CarbonDioxide", "Methanol", 1.00279, 1.06981)]
    [DataRow("Krypton", "Xenon", 0.99998, 1.00805)]
    [DataRow("DimethylEther", "SulfurDioxide", 0.98570, 1.13935)]
    [DataRow("Deuterium", "Helium", 1.00000, 1.24485)]
    [DataRow("R161", "Toluene", 1.00500, 1.06506)]
    public void Less_certain_pairs_have_the_published_parameters(string first, string second, double betaT, double gammaT)
    {
        BinaryInteraction pair = MultiFluidModel.Create([first, second], new Composition(0.5, 0.5)).InteractionBetween(0, 1);

        Assert.AreEqual((betaT, gammaT, 1.0, 1.0, 0.0), (
            pair.TemperatureBeta, pair.TemperatureGamma, pair.VolumeBeta, pair.VolumeGamma, pair.DepartureFactor));
    }

    /// <summary>Rows of the same table with a median error of 13.5 %, 89 % and 0.6 % with only three measurements.</summary>
    [TestMethod]
    [DataRow("o-Xylene", "R22")]
    [DataRow("Oxygen", "Water")]
    [DataRow("n-Octane", "R13")]
    public void Pairs_that_the_published_parameters_do_not_describe_are_refused(string first, string second)
    {
        FluidData[] fluids = [FluidLibrary.Shipped.Find(first), FluidLibrary.Shipped.Find(second)];
        IEnumerable<string> addedPairs = DataArchive.ReadText("mixtures/added_binary_pairs.json").Split('{')
            .Where(pair => fluids.All(fluid => pair.Contains($"\"{fluid.Identity.CasNumber}\"", StringComparison.Ordinal)));

        Assert.AreEqual(0, addedPairs.Count());
    }

    private static double PressureAt(MultiFluidModel mixture, double temperature, double molarDensity) => mixture.StateAt(
        Property.MolarDensity, molarDensity, Property.Temperature, temperature, Phase.Liquid).Pressure / 1e6;
}
