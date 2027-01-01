using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.Water97;

/// <summary>
/// Values of the original, recorded from the DLL of CoolProp 8.1.0: docs/behaviour/07-incompressible-if97.md, B9.
/// </summary>
[TestClass]
public class RecordedWaterTests
{
    /// <summary>The original ends its density search when nine digits are certain.</summary>
    private const double DensitySearchOfOriginal = 3e-9;

    [TestMethod]
    [DataRow(300, 3e6, 4121.201603587438, 0.0008534928095696714, 0.6111168976215791)]
    [DataRow(500, 3e6, 3221.392229028302, 0.00011799634144086896, 0.6397904231395427)]
    [DataRow(300, 3500, 1441.3266189747835, 9.759669465255368e-6, 0.018562920962325563)]
    [DataRow(700, 30e6, 2975.538368908862, 3.1919506467595446e-5, 0.16660501787630566)]
    [DataRow(650, 25.5837018e6, 3191.3178732320353, 5.780267000342403e-5, 0.4138689632862336)]
    [DataRow(650, 22.2930643e6, 4041.180790069777, 2.990065597467488e-5, 0.269605650765494)]
    [DataRow(1500, 30e6, 2192.7482936648653, 5.697928062056514e-5, 0.19887328591305017)]
    public void Heat_capacity_and_transport_properties_agree_with_the_original(
        double temperature, double pressure, double cv, double viscosity, double conductivity)
    {
        AssertHas(cv, "Cvmass", "T", temperature, "P", pressure);
        AssertHas(viscosity, "viscosity", "T", temperature, "P", pressure);
        AssertHas(conductivity, "conductivity", "T", temperature, "P", pressure);
    }

    [TestMethod]
    [DataRow(90e3, 0, 91929547.26666242, 273.6590640015843, -1)]
    [DataRow(1500e3, 3.4e3, 58682944.22962954, 609.6836021475203, -1)]
    [DataRow(2100e3, 4.3e3, 60781233.4046568, 712.9540138424652, -1)]
    [DataRow(2600e3, 5.1e3, 34349992.627700515, 713.5347910868887, -1)]
    [DataRow(2800e3, 5.1e3, 94392020.59978919, 855.2350174692119, -1)]
    [DataRow(2800e3, 6e3, 4793911.442032845, 535.4306276969926, -1)]
    [DataRow(3600e3, 7e3, 7527161.440645892, 853.7954902166077, -1)]
    [DataRow(4100e3, 9.5e3, 102478.89965432319, 1047.3579109446841, -1)]
    [DataRow(1800e3, 5.3e3, 36539.893206304594, 346.8475497914448, 0.6418081199735859)]
    [DataRow(2400e3, 6e3, 502008.351818827, 425.13733054525534, 0.8347355315817452)]
    [DataRow(2500e3, 5.5e3, 3936334.9058746994, 522.5579013425317, 0.8247218453858414)]
    public void States_from_enthalpy_and_entropy_agree_with_the_original(
        double enthalpy, double entropy, double pressure, double temperature, double quality)
    {
        AssertHas(pressure, "P", "Hmass", enthalpy, "Smass", entropy);
        AssertHas(temperature, "T", "Hmass", enthalpy, "Smass", entropy);
        AssertHas(quality, "Q", "Hmass", enthalpy, "Smass", entropy);
    }

    [TestMethod]
    public void Mixtures_without_a_published_equation_agree_with_the_original()
    {
        AssertHas(619123.5269730111, "P", "Hmass", 2000e3, "Smass", 5e3);
        AssertHas(0.6361067481637239, "Q", "Hmass", 2000e3, "Smass", 5e3);
    }

    [TestMethod]
    public void States_from_pressure_and_an_energy_agree_with_the_original()
    {
        AssertHas(391.7985087624256, "T", "Hmass", 500e3, "P", 3e6);
        AssertHas(575.3733702384853, "T", "Hmass", 3000e3, "P", 3e6);
        AssertHas(6551.03209971725, "Smass", "Hmass", 3000e3, "P", 3e6);
        AssertHas(12.253352963813334, "Dmass", "Hmass", 3000e3, "P", 3e6);
        AssertHas(2970918.9643672146, "Hmass", "P", 3e6, "Smass", 6.5e3);
    }

    [TestMethod]
    public void Saturated_states_agree_with_the_original()
    {
        AssertHas(20265942.167297546, "P", "T", 640, "Q", 0);
        AssertHas(638.8959115457054, "T", "P", 20e6, "Q", 0);
        AssertHas(0.00837561087288565, "surface_tension", "T", 600, "Q", 0.5);
        AssertHas(452.10807025539674, "Dmass", "P", 21e6, "Q", 0);
        AssertHas(200.49398559627733, "Dmass", "P", 21e6, "Q", 1);

        // 0.1 K below the critical point the density changes 500 times as much as the pressure. The density of the
        // original belongs to a pressure that is wrong by up to 1e-9, which changes the conductivity by 1e-5.
        AssertHas(1.2450361211334144, "conductivity", "T", 647, "Q", 0, 1e-5);
        AssertHas(1.4590020777192463, "conductivity", "T", 647, "Q", 1, 1e-5);
    }

    /// <summary>
    /// At exactly 22.064 MPa the original does not correct the temperature of the published equation. It ends the search
    /// for the density a little early. At 647.0960014 K its density is 5.1e-5 too small, as a bisection of the pressure
    /// shows, while that of this library is 4.7e-7 too small.
    /// </summary>
    [TestMethod]
    [DataRow("Hmass", 2068700, 647.0960021275, 319.92809902, Phase.SupercriticalGas)]
    [DataRow("Hmass", 2075324, 647.0963729422829, 310.456687615, Phase.SupercriticalGas)]
    [DataRow("Hmass", 2090000, 647.0959741978919, 326.730290215, Phase.Liquid)]
    [DataRow("Hmass", 2150000, 647.1073192687, 287.4484515, Phase.SupercriticalGas)]
    [DataRow("Smass", 4320, 647.0791658324, 360.346012765, Phase.Liquid)]
    [DataRow("Smass", 4426.78, 647.0958042811, 331.250784003, Phase.Liquid)]
    [DataRow("Smass", 4440.3, 647.0960014119, 320.181013912, Phase.SupercriticalGas)]
    [DataRow("Smass", 4510, 647.1080674503, 286.771408723, Phase.SupercriticalGas)]
    public void States_at_the_critical_pressure_agree_with_the_original(
        string name, double value, double temperature, double density, Phase phase)
    {
        AssertHas(temperature, "T", name, value, "P", 22.064e6, 1e-12);
        AssertHas(density, "Dmass", name, value, "P", 22.064e6, 6e-5);
        Assert.AreEqual((double)phase, CoolProp.PropsSI("Phase", name, value, "P", 22.064e6, "IF97::Water"));
    }

    private static void AssertHas(
        double expected,
        string output,
        string name1,
        double value1,
        string name2,
        double value2,
        double tolerance = DensitySearchOfOriginal)
    {
        double actual = CoolProp.PropsSI(output, name1, value1, name2, value2, "IF97::Water");
        AssertAreClose(expected, actual, tolerance, output);
    }
}
