using CoolPropSharp.Data;
using CoolPropSharp.Mixtures.Gerg;
using CoolPropSharp.Mixtures.Interactions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures;

/// <summary>
/// R. Beckmüller and others, J. Phys. Chem. Ref. Data 50 (2021) 013102, print parameters of hydrogen with four gases that differ from
/// those of CoolProp for methane, nitrogen and carbon dioxide. The printed ones belong to the simple equations of GERG-2008 for these
/// gases. According to the article, its supplement has another set for the reference equations, which are used here. EOS-CG-2021 prints
/// the set of CoolProp, also together with the reference equations. So the library keeps that one.
/// </summary>
[TestClass]
public sealed class HydrogenPairTests
{
    private const string PrintedFunctions = """
        [
        {"Name": "PrintedMethane", "type": "Gaussian+Exponential", "Npower": 4,
        "n": [1.690, -1.240, 4.630, 2.900, -3.620, 5.613, -1.040, -8.670],
        "t": [0.269, 0.410, 1.550, 2.120, 0.039, 0.320, 0.414, 0.774],
        "d": [1, 2, 1, 2, 1, 2, 3, 1], "l": [0, 0, 1, 1, 0, 0, 0, 0],
        "eta": [0, 0, 0, 0, 0.2080, 0.0327, 0.0770, 0.1540], "beta": [0, 0, 0, 0, 0.640, 0.369, 0.359, 0.374],
        "gamma": [0, 0, 0, 0, 1.224, 1.603, 1.655, 2.270], "epsilon": [0, 0, 0, 0, 1.59, 0.13, 1.70, 0.08]},
        {"Name": "PrintedNitrogen", "type": "Gaussian+Exponential", "Npower": 4,
        "n": [-1.812, -0.612, -0.485, 0.157, 2.762, 5.195, -3.751, -5.506],
        "t": [0.924, 0.411, 2.846, 3.565, 3.186, 0.748, 2.532, 1.114],
        "d": [1, 2, 1, 2, 1, 1, 1, 1], "l": [1, 1, 2, 2, 0, 0, 0, 0],
        "eta": [0, 0, 0, 0, 1.83, 0.07, 1.82, 0.17], "beta": [0, 0, 0, 0, 1.08, 0.31, 1.14, 0.21],
        "gamma": [0, 0, 0, 0, 1.37, 0.89, 1.55, 0.21], "epsilon": [0, 0, 0, 0, 2.50, 1.45, 2.50, 1.55]},
        {"Name": "PrintedCarbonDioxide", "type": "Gaussian+Exponential", "Npower": 2,
        "n": [3.56, -0.97, -4.56, 12.12, -2.43, -3.17], "t": [1.40, 1.12, 1.87, 0.25, 1.53, 2.28],
        "d": [1, 2, 1, 2, 3, 1], "l": [0, 0, 0, 0, 0, 0],
        "eta": [0, 0, 0.575, 0.210, 0.295, 0.135], "beta": [0, 0, 0.510, 0.826, 0.410, 1],
        "gamma": [0, 0, 0.22, 2.12, 1.44, 1.70], "epsilon": [0, 0, 0.52, 0.15, 0.23, 0.14]}
        ]
        """;

    private static readonly InteractionLibrary s_withPrintedFunctions = InteractionLibrary.Shipped with
    {
        DepartureFunctions = DepartureFunctionLibrary.Shipped.With(PrintedFunctions),
    };

    /// <summary>
    /// Table 12: 0.4 mol of hydrogen per mol, temperature in K, density in mol/m3, pressure in MPa, isobaric heat capacity in J/(mol K),
    /// speed of sound in m/s.
    /// </summary>
    [TestMethod]
    [DataRow("Methane", 150, 500, 0.600550622, 31.8336323, 398.9928799)]
    [DataRow("Methane", 150, 30000, 68.34769157, 40.81884953, 1321.412632)]
    [DataRow("Methane", 250, 20000, 54.33554554, 43.16071594, 949.346793)]
    [DataRow("Methane", 400, 2000, 6.726785283, 37.47080034, 662.291453)]
    [DataRow("Nitrogen", 90, 500, 0.356514001, 28.52201762, 243.6801703)]
    [DataRow("Nitrogen", 90, 30000, 29.14078901, 41.26186557, 844.8178239)]
    [DataRow("Nitrogen", 250, 20000, 65.60743718, 35.76072868, 759.5176811)]
    [DataRow("Nitrogen", 400, 2000, 6.865680124, 30.05858535, 536.1024574)]
    [DataRow("CarbonDioxide", 260, 500, 1.046937897, 34.88944665, 322.0787443)]
    [DataRow("CarbonDioxide", 260, 28000, 85.16586337, 51.96649829, 803.7532831)]
    [DataRow("CarbonDioxide", 350, 20000, 69.13317365, 52.29572509, 639.9155282)]
    [DataRow("CarbonDioxide", 400, 2000, 6.489091224, 39.90481656, 400.6261921)]
    public void The_printed_parameters_belong_to_the_equations_of_GERG(
        string gas, double temperature, double density, double pressure, double heatCapacity, double speedOfSound)
    {
        const double Tolerance = 5e-8;
        MixtureState state = MixtureOf(GergTables.Of(GergEdition.Gerg2008).Find(gas))
            .WithInteraction(0, 1, PrintedParametersOf(gas))
            .StateAt(Property.MolarDensity, density, Property.Temperature, temperature, Phase.Gas);

        Assert.AreEqual(pressure, state.Pressure / 1e6, Tolerance * pressure);
        Assert.AreEqual(heatCapacity, state[Property.MolarIsobaricHeatCapacity], Tolerance * heatCapacity);
        Assert.AreEqual(speedOfSound, state[Property.SpeedOfSound], Tolerance * speedOfSound);
    }

    private static MultiFluidModel MixtureOf(FluidData gas) => MultiFluidModel.Create(
        [gas, FluidLibrary.Shipped.Find("Hydrogen")],
        new Composition(0.6, 0.4),
        new MixtureOptions { UseUniversalGasConstant = false, CheckLimits = false },
        FluidLibrary.Shipped,
        s_withPrintedFunctions);

    private static BinaryInteraction PrintedParametersOf(string gas)
    {
        (double betaT, double gammaT, double betaV, double gammaV) = gas switch
        {
            "Methane" => (1.033, 1.335, 1.001, 1.075),
            "Nitrogen" => (1.022, 1.250, 0.986, 0.783),
            _ => (0.964, 2.014, 1.200, 0.825),
        };
        return new BinaryInteraction
        {
            TemperatureBeta = betaT,
            TemperatureGamma = gammaT,
            VolumeBeta = betaV,
            VolumeGamma = gammaV,
            DepartureFactor = 1,
            DepartureFunction = $"Printed{gas}",
        };
    }
}
