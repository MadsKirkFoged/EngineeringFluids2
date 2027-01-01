using CoolPropSharp.Helmholtz;
using CoolPropSharp.Mixtures.Equilibrium;
using CoolPropSharp.PureFluids;
using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Cubics;

/// <summary>
/// Compares states with numbers that were calculated with the DLL of CoolProp 8.1.0. The original solves for tau = 1/T and the
/// density, like this library, so the numbers agree nearly to the last digit.
/// </summary>
[TestClass]
public sealed class RecordedCubicStateTests
{
    private const CubicEquation Srk = CubicEquation.SoaveRedlichKwong;
    private const CubicEquation Pr = CubicEquation.PengRobinson;
    private const double Tolerance = 1e-12;

    [TestMethod]
    [DataRow(Srk, 1008665.2308375492, 10165.727287377482, 491.1611221953069)]
    [DataRow(Pr, 997429.7988407919, 11535.257504654994, 490.49734239045176)]
    public void Propane_boils_at_300_K(CubicEquation equation, double pressure, double liquid, double vapour)
    {
        CubicState state = Propane(equation).StateAt(Property.Temperature, 300, Property.MolarQuality, 0.4);

        Close.AssertAreClose(pressure, state.Pressure, Tolerance);
        Close.AssertAreClose(liquid, state.Liquid!.MolarDensity, Tolerance);
        Close.AssertAreClose(vapour, state.Vapour!.MolarDensity, Tolerance);
    }

    [TestMethod]
    [DataRow(Srk, 230.97733694319558)]
    [DataRow(Pr, 230.66186457243901)]
    public void Propane_boils_at_1_bar(CubicEquation equation, double temperature)
    {
        CubicState state = Propane(equation).StateAt(Property.Pressure, 1e5, Property.MolarQuality, 0);

        Close.AssertAreClose(temperature, state.Temperature, Tolerance);
    }

    [TestMethod]
    [DataRow(Srk, 300, 1e5, 40.70979009298176)]
    [DataRow(Srk, 300, 1e7, 10985.878812928797)]
    [DataRow(Srk, 400, 1e7, 6685.168762868821)]
    [DataRow(Pr, 300, 1e5, 40.75466192090785)]
    [DataRow(Pr, 300, 1e7, 12378.300198541556)]
    [DataRow(Pr, 400, 1e7, 7313.087837840014)]
    public void Density_of_propane(CubicEquation equation, double temperature, double pressure, double density)
    {
        CubicState state = Propane(equation).StateAt(Property.Temperature, temperature, Property.Pressure, pressure);

        Close.AssertAreClose(density, state.MolarDensity, Tolerance);
    }

    [TestMethod]
    [DataRow(Srk, 74.25812699460944, 65.45474728659192, 249.45196409426262, -108.97462656792429)]
    [DataRow(Pr, 74.24159513603766, 65.44353856778794, 249.17138197360677, -110.91236577356285)]
    public void Energies_of_propane_at_300_K_and_1_bar(
        CubicEquation equation, double isobaric, double isochoric, double speedOfSound, double residualEnthalpy)
    {
        CubicState state = Propane(equation).StateAt(Property.Temperature, 300, Property.Pressure, 1e5);

        Close.AssertAreClose(isobaric, state[Property.MolarIsobaricHeatCapacity], Tolerance);
        Close.AssertAreClose(isochoric, state[Property.MolarIsochoricHeatCapacity], Tolerance);
        Close.AssertAreClose(speedOfSound, state[Property.SpeedOfSound], Tolerance);
        Close.AssertAreClose(residualEnthalpy, state[Property.ResidualMolarEnthalpy], Tolerance);
    }

    [TestMethod]
    [DataRow(Srk, 10270.130634614716)]
    [DataRow(Pr, 11669.872488860487)]
    public void Volume_translation_of_one_millilitre_per_mole(CubicEquation equation, double liquidDensity)
    {
        CubicModel model = Propane(equation).WithFluid(0, CubicFluid.Find("Propane") with { VolumeTranslation = 1e-6 });

        CubicState state = model.StateAt(Property.Temperature, 300, Property.MolarQuality, 0);

        Close.AssertAreClose(liquidDensity, state.MolarDensity, Tolerance);
    }

    [TestMethod]
    [DataRow(Srk, 3799886.224635862, 44.156616212542055, 69.63296696841647, 283.87432041257324, 18016.448223113828,
        85.46634962039695, 1.00169933197374, 0.5719673929082636)]
    [DataRow(Pr, 3711743.807854102, 43.84231241225016, 68.49860738700002, 277.1031564967813, 18010.03131696104,
        85.8132895912902, 0.982208812509927, 0.5591845073943092)]
    public void Methane_with_propane_at_300_K_and_2000_moles_per_cubic_metre(
        CubicEquation equation, double pressure, double isochoric, double isobaric, double speedOfSound, double enthalpy,
        double entropy, double methane, double propane)
    {
        CubicModel model = CubicModel.Create(
            equation, [CubicFluid.Find("Methane"), CubicFluid.Find("n-Propane")], new Composition(0.6, 0.4));

        AssertState(
            model, 300, 2000, [pressure, isochoric, isobaric, speedOfSound, enthalpy, entropy], [methane, propane]);
    }

    [TestMethod]
    [DataRow(Srk, 16537524.261867357, 48.51151835986866, 90.62489666331273, 383.0854741986675, 17466.782287441492,
        78.08303852868585, 1.0208123738001151, 0.2989081392236558, 0.6842310043323877)]
    [DataRow(Pr, 15438226.303312445, 47.36893009346955, 88.84896767708145, 351.80943067906435, 17595.1325067949,
        79.38403645524775, 0.962423334484735, 0.2893307619433968, 0.6694643205643651)]
    public void Three_components_with_interactions_and_volume_translations(
        CubicEquation equation, double pressure, double isochoric, double isobaric, double speedOfSound, double enthalpy,
        double entropy, double methane, double propane, double carbonDioxide)
    {
        CubicModel model = CubicModel.Create(
            equation,
            [
                CubicFluid.Find("Methane") with { VolumeTranslation = -1e-6 },
                CubicFluid.Find("n-Propane") with { VolumeTranslation = 2e-6 },
                CubicFluid.Find("CarbonDioxide") with { VolumeTranslation = 3e-6 },
            ],
            new Composition(0.5, 0.3, 0.2))
            .WithInteraction(0, 1, 0.01).WithInteraction(0, 2, 0.1).WithInteraction(2, 1, 0.13);

        AssertState(
            model,
            350,
            8000,
            [pressure, isochoric, isobaric, speedOfSound, enthalpy, entropy],
            [methane, propane, carbonDioxide]);
    }

    [TestMethod]
    [DataRow(Srk, 1962470.679488121, 72.45614057781944, 102.56364839349867, 200.34368902983158, 27965.98193846985,
        103.64490704869911, 0.780893309416037)]
    [DataRow(Pr, 1918922.681984998, 72.50775743743714, 103.8260436632225, 197.27781184159952, 27848.35092628203,
        103.61562415040054, 0.7677996019833707)]
    public void Propane_with_the_attraction_of_Mathias_and_Copeman(
        CubicEquation equation, double pressure, double isochoric, double isobaric, double speedOfSound, double enthalpy,
        double entropy, double fugacityCoefficient) => AssertState(
            PropaneWith(equation, new MathiasCopemanAttraction(0.7, -0.2, 0.3)),
            330,
            1000,
            [pressure, isochoric, isobaric, speedOfSound, enthalpy, entropy],
            [fugacityCoefficient]);

    [TestMethod]
    [DataRow(Srk, 1941147.830030011, 72.93818614108292, 107.45232803816714, 200.97286965125798, 27730.81879489286,
        103.06350478523797, 0.7771100420187983)]
    [DataRow(Pr, 1897075.9871487927, 73.01198284456326, 109.06815191751178, 197.96922734497036, 27602.824733947527,
        103.0074704501299, 0.7640537435976203)]
    public void Propane_with_the_attraction_of_Twu(
        CubicEquation equation, double pressure, double isochoric, double isobaric, double speedOfSound, double enthalpy,
        double entropy, double fugacityCoefficient) => AssertState(
            PropaneWith(equation, new TwuAttraction(0.4, 0.87, 1.9)),
            330,
            1000,
            [pressure, isochoric, isobaric, speedOfSound, enthalpy, entropy],
            [fugacityCoefficient]);

    [TestMethod]
    [DataRow(Srk, 4146.923429324694)]
    [DataRow(Pr, 4496.753171372319)]
    public void Constants_of_propane(CubicEquation equation, double criticalDensity)
    {
        CubicModel propane = Propane(equation);

        Assert.AreEqual(369.89, propane.Constant(Property.CriticalTemperature));
        Assert.AreEqual(4251200, propane.Constant(Property.CriticalPressure));
        Assert.AreEqual(0.1521, propane.Constant(Property.AcentricFactor));
        Close.AssertAreClose(criticalDensity, propane.Constant(Property.CriticalMolarDensity), Tolerance);
        Close.AssertAreClose(110.967, propane.Constant(Property.MinimumTemperature), Tolerance);
        Close.AssertAreClose(3698.9, propane.Constant(Property.MaximumTemperature), Tolerance);
        Close.AssertAreClose(42512, propane.Constant(Property.MinimumPressure), Tolerance);
        Close.AssertAreClose(425120000, propane.Constant(Property.MaximumPressure), Tolerance);
    }

    private static CubicModel Propane(CubicEquation equation) =>
        CubicModel.Create(equation, CubicFluid.Find("Propane"));

    private static CubicModel PropaneWith(CubicEquation equation, CubicAttraction attraction) =>
        CubicModel.Create(equation, CubicFluid.Find("Propane") with { Attraction = attraction });

    /// <summary>
    /// The original was asked for a uniform gas, without a search for its phase. So this does not depend on the solvers.
    /// </summary>
    private static void AssertState(
        CubicModel model, double temperature, double density, double[] properties, double[] fugacityCoefficients)
    {
        Property[] names =
        [
            Property.Pressure, Property.MolarIsochoricHeatCapacity, Property.MolarIsobaricHeatCapacity,
            Property.SpeedOfSound, Property.MolarEnthalpy, Property.MolarEntropy,
        ];
        HomogeneousState uniform = model.AtComposition.Equation.At(temperature, density);
        var state = new CubicState(
            model, new MixtureFlashResult(new PhasePoint(temperature, uniform.Pressure, density), Phase.Gas));

        for (int i = 0; i < names.Length; i++)
        {
            Close.AssertAreClose(properties[i], state[names[i]], Tolerance, names[i].ToString());
        }

        for (int i = 0; i < fugacityCoefficients.Length; i++)
        {
            Close.AssertAreClose(fugacityCoefficients[i], state.FugacityCoefficientOf(i), Tolerance);
        }
    }
}
