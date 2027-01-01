using CoolPropSharp.Water97;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.Water97;

/// <summary>
/// The check tables of the equations that give temperature or pressure from enthalpy and entropy. The numbers were
/// taken from IF97.h, a part of CoolProp 8.1.0 that quotes these tables. Pressure in MPa, enthalpy in kJ/kg, entropy in
/// kJ/(kg·K).
/// </summary>
[TestClass]
public class PublishedBackwardEquationTests
{
    /// <summary>One unit of the ninth digit, the last one that the shorter of the tables print.</summary>
    private const double PrintedDigits = 1e-8;

    /// <summary>IAPWS R7-97(2012) for regions 1 and 2, IAPWS SR3-03(2014) for region 3.</summary>
    [TestMethod]
    [DataRow(1, 3, 500, 391.798509)]
    [DataRow(1, 80, 500, 378.108626)]
    [DataRow(1, 80, 1500, 611.041229)]
    [DataRow(2, 0.001, 3000, 534.433241)]
    [DataRow(2, 3, 3000, 575.373370)]
    [DataRow(2, 3, 4000, 1010.77577)]
    [DataRow(2, 5, 3500, 801.299102)]
    [DataRow(2, 5, 4000, 1015.31583)]
    [DataRow(2, 25, 3500, 875.279054)]
    [DataRow(2, 40, 2700, 743.056411)]
    [DataRow(2, 60, 2700, 791.137067)]
    [DataRow(2, 60, 3200, 882.756860)]
    [DataRow(3, 20, 1700, 629.3083892)]
    [DataRow(3, 50, 2000, 690.5718338)]
    [DataRow(3, 100, 2100, 733.6163014)]
    [DataRow(3, 20, 2500, 641.8418053)]
    [DataRow(3, 50, 2400, 735.1848618)]
    [DataRow(3, 100, 2700, 842.0460876)]
    public void Temperature_from_pressure_and_enthalpy_agrees_with_the_check_values(
        int region, double pressure, double enthalpy, double temperature) =>
        AssertAreClose(
            temperature,
            CaloricInput.Enthalpy.TemperatureIn((Region)region, pressure * 1e6, enthalpy * 1e3),
            PrintedDigits);

    /// <summary>IAPWS R7-97(2012) for regions 1 and 2, IAPWS SR3-03(2014) for region 3.</summary>
    [TestMethod]
    [DataRow(1, 3, 0.5, 307.842258)]
    [DataRow(1, 80, 0.5, 309.979785)]
    [DataRow(1, 80, 3, 565.899909)]
    [DataRow(2, 0.1, 7.5, 399.517097)]
    [DataRow(2, 0.1, 8, 514.127081)]
    [DataRow(2, 2.5, 8, 1039.84917)]
    [DataRow(2, 8, 6, 600.48404)]
    [DataRow(2, 8, 7.5, 1064.95556)]
    [DataRow(2, 90, 6, 1038.01126)]
    [DataRow(2, 20, 5.75, 697.992849)]
    [DataRow(2, 80, 5.25, 854.011484)]
    [DataRow(2, 80, 5.75, 949.017998)]
    [DataRow(3, 20, 3.8, 628.2959869)]
    [DataRow(3, 50, 3.6, 629.7158726)]
    [DataRow(3, 100, 4.0, 705.6880237)]
    [DataRow(3, 20, 5.0, 640.1176443)]
    [DataRow(3, 50, 4.5, 716.3687517)]
    [DataRow(3, 100, 5.0, 847.4332825)]
    public void Temperature_from_pressure_and_entropy_agrees_with_the_check_values(
        int region, double pressure, double entropy, double temperature) =>
        AssertAreClose(
            temperature,
            CaloricInput.Entropy.TemperatureIn((Region)region, pressure * 1e6, entropy * 1e3),
            PrintedDigits);

    /// <summary>IAPWS SR2-01(2014) for regions 1 and 2, IAPWS SR4-04(2014) for region 3.</summary>
    [TestMethod]
    [DataRow("1", 0.001, 0, 9.800980614e-4)]
    [DataRow("1", 90, 0, 91.92954727)]
    [DataRow("1", 1500, 3.4, 58.68294423)]
    [DataRow("2a", 2800, 6.5, 1.371012767)]
    [DataRow("2a", 2800, 9.5, 1.879743844e-3)]
    [DataRow("2a", 4100, 9.5, 0.1024788997)]
    [DataRow("2b", 2800, 6, 4.793911442)]
    [DataRow("2b", 3600, 6, 83.95519209)]
    [DataRow("2b", 3600, 7, 7.527161441)]
    [DataRow("2c", 2800, 5.1, 94.3920206)]
    [DataRow("2c", 2800, 5.8, 8.414574124)]
    [DataRow("2c", 3400, 5.8, 83.76903879)]
    [DataRow("3a", 1700, 3.8, 25.55703246)]
    [DataRow("3a", 2000, 4.2, 45.40873468)]
    [DataRow("3a", 2100, 4.3, 60.7812334)]
    [DataRow("3b", 2600, 5.1, 34.34999263)]
    [DataRow("3b", 2400, 4.7, 63.63924887)]
    [DataRow("3b", 2700, 5.0, 88.39043281)]
    public void Pressure_from_enthalpy_and_entropy_agrees_with_the_check_values(
        string subregion, double enthalpy, double entropy, double pressure) =>
        AssertAreClose(
            pressure * 1e6,
            BackwardEquation.ReadPressures()[subregion].At(enthalpy * 1e3, entropy * 1e3),
            PrintedDigits);

    /// <summary>IAPWS SR4-04(2014).</summary>
    [TestMethod]
    [DataRow(1800, 5.3, 346.8475498)]
    [DataRow(2400, 6.0, 425.1373305)]
    [DataRow(2500, 5.5, 522.5579013)]
    public void The_temperature_of_a_mixture_agrees_with_the_check_values(
        double enthalpy, double entropy, double temperature)
    {
        Water97State mixture = new Water97Model().StateAt(
            Property.MassEnthalpy, enthalpy * 1e3, Property.MassEntropy, entropy * 1e3);

        Assert.AreEqual(Phase.TwoPhase, mixture.Phase);
        AssertAreClose(temperature, mixture.Temperature, PrintedDigits);
    }
}
