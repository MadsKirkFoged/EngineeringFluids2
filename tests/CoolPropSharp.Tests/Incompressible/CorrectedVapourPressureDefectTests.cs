using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Incompressible;

/// <summary>
/// The vapour pressures of two liquids in CoolProp 8.1.0 are not those of their makers. The fits were made again from the tables of
/// the makers, see docs/DIFFERENCES.md. Results of the original in the comments were recorded from its DLL.
/// </summary>
[TestClass]
public class CorrectedVapourPressureDefectTests
{
    private const double PascalPerPsi = 6894.757;

    /// <summary>
    /// Eastman, technical bulletin TF7096 on Therminol 72, in kPa. The original returns 1.599 kPa at 20 °C, 6.124 at 100 °C and
    /// 31.88 at 200 °C.
    /// </summary>
    [TestMethod]
    [DataRow(100, 0.326)]
    [DataRow(150, 3.12)]
    [DataRow(200, 16.8)]
    [DataRow(250, 61.6)]
    [DataRow(300, 173)]
    [DataRow(340, 345)]
    [DataRow(380, 623)]
    public void Defect_07_A10_8_Therminol_72_boils_at_the_pressure_of_its_maker(double celsius, double kilopascal) =>
        Close.AssertAreClose(1000 * kilopascal, BoilingPressure("T72", celsius), 4e-3);

    /// <summary>Here the table has one or two digits, in kPa.</summary>
    [TestMethod]
    [DataRow(20, 0.001)]
    [DataRow(40, 0.006)]
    [DataRow(60, 0.028)]
    [DataRow(80, 0.105)]
    public void Defect_07_A10_8_cold_Therminol_72_hardly_evaporates(double celsius, double kilopascal) =>
        Assert.AreEqual(1000 * kilopascal, BoilingPressure("T72", celsius), 0.5);

    /// <summary>The original refuses it, because it takes the liquid for boiling at 6124 Pa.</summary>
    [TestMethod]
    public void Defect_07_A10_8_a_liquid_above_its_boiling_pressure_is_accepted()
    {
        IncompressibleModel oil = Liquids.Model("T72");

        Assert.AreEqual(oil.At(373.15, 1e5).MassDensity, oil.At(373.15, 2000).MassDensity);
        Assert.ThrowsException<OutOfRangeException>(() => oil.At(373.15, 300));
    }

    /// <summary>
    /// Dynalene, technical data sheet of the HC series (May 2020), in psi. The original returns 419143 Pa at 160 °C, 727738 at
    /// 180 °C and 1241743 at 200 °C: 11, 18 and 29 % more than the table.
    /// </summary>
    [TestMethod]
    [DataRow(120, 17.9)]
    [DataRow(140, 32.3)]
    [DataRow(160, 55.0)]
    [DataRow(170, 70.4)]
    [DataRow(180, 89.4)]
    [DataRow(190, 112.4)]
    [DataRow(200, 140.1)]
    public void Defect_07_A10_9_Dynalene_HC_40_boils_at_the_pressure_of_its_maker(double celsius, double psi) =>
        Close.AssertAreClose(psi * PascalPerPsi, BoilingPressure("HC40", celsius), 0.02);

    private static double BoilingPressure(string liquid, double celsius) => Liquids.Model(liquid)
        .StateAt(Property.Temperature, celsius + 273.15, Property.MolarQuality, 0).Pressure;
}
