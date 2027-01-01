using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.HumidAir;

/// <summary>Results of the original CoolProp 8.1.0, recorded from its DLL.</summary>
[TestClass]
public class RecordedHumidAirTests
{
    /// <summary>
    /// The original calculates the third virial coefficients with three to six correct digits, see 02-7.3 in
    /// docs/DIFFERENCES.md. This causes nearly all of the difference.
    /// </summary>
    private const double Tolerance = 3e-9;

    [TestMethod]
    [DataRow("psi_w", 0.015708496499169233)]
    [DataRow("D", 287.0168866488805)]
    [DataRow("B", 291.033486810309)]
    [DataRow("V", 0.8577882434265997)]
    [DataRow("H", 50423.45039075701)]
    [DataRow("S", 180.75676473200792)]
    [DataRow("U", -36491.943374443195)]
    [DataRow("C", 1025.0009706662242)]
    [DataRow("CV", 731.9237914889395)]
    [DataRow("M", 1.8359000521842316e-05)]
    [DataRow("K", 0.026230573001914247)]
    [DataRow("Z", 0.9996304527806407)]
    [DataRow("speed_of_sound", 347.09883072741206)]
    [DataRow("isentropic_exponent", 1.3999065326990499)]
    public void Air_of_a_room_has_the_recorded_properties(string output, double expected) =>
        AssertAreClose(expected, CoolProp.HAPropsSI(output, "T", 298.15, "P", 101_325, "R", 0.5), Tolerance);

    [TestMethod]
    [DataRow("W", 0.0011234702151090834)]
    [DataRow("D", 259.1925486066228)]
    [DataRow("B", 262.1703359300871)]
    [DataRow("V", 0.7462642033813175)]
    [DataRow("H", -7268.088994876065)]
    [DataRow("S", -26.150674164807274)]
    [DataRow("C", 1007.6547619874182)]
    [DataRow("CV", 718.2380650697836)]
    [DataRow("M", 1.670690554351636e-05)]
    [DataRow("K", 0.023593404142254117)]
    [DataRow("speed_of_sound", 325.40272856314596)]
    public void Frosty_air_has_the_recorded_properties(string output, double expected) =>
        AssertAreClose(expected, CoolProp.HAPropsSI(output, "T", 263.15, "P", 101_325, "R", 0.7), Tolerance);

    [TestMethod]
    [DataRow("D", 363.9614838804885)]
    [DataRow("B", 369.2291569721349)]
    [DataRow("V", 0.12197212445802409)]
    [DataRow("H", 255662.8668253542)]
    [DataRow("S", 109.52103034163363)]
    [DataRow("C", 1121.489272588255)]
    [DataRow("CV", 801.8080341285895)]
    [DataRow("M", 2.2328899513037132e-05)]
    [DataRow("K", 0.033378384317825464)]
    [DataRow("speed_of_sound", 403.1856335833125)]
    public void Hot_compressed_air_has_the_recorded_properties(string output, double expected) =>
        AssertAreClose(expected, CoolProp.HAPropsSI(output, "T", 393.15, "P", 1e6, "W", 0.05), Tolerance);

    [TestMethod]
    [DataRow("H", 60000, "W", 0.012, 302.32515677894133)]
    [DataRow("B", 290, "R", 0.4, 298.9916798557765)]
    [DataRow("V", 0.87, "D", 285, 302.9765097402792)]
    [DataRow("S", 250, "R", 0.6, 302.9602060329472)]
    [DataRow("W", 0.01, "R", 0.5, 298.2730706281331)]
    [DataRow("D", 287, "R", 0.5, 298.1315978545224)]
    [DataRow("B", 290, "W", 0, 319.4816988676366)]
    [DataRow("B", 303.15, "R", 1e-4, 368.8565706538985)]
    public void Two_properties_lead_to_the_recorded_temperature(
        string name1, double value1, string name2, double value2, double expected) =>
        Assert.AreEqual(expected, CoolProp.HAPropsSI("T", name1, value1, "P", 101_325, name2, value2), 1e-7);

    [TestMethod]
    [DataRow("B", 273.15, "R", 0.01, 89_000, DisplayName = "wet bulb between ice and liquid water")]
    [DataRow("B", 333.15, "R", 1e-4, 101_325, DisplayName = "nearly dry air that would be too hot")]
    [DataRow("H", 28_028, "W", 0.11552736, 101_325, DisplayName = "far more water than cold air can hold")]
    public void States_that_the_original_refuses_are_refused_here_too(
        string name1, double value1, string name2, double value2, double pressure) =>
        Assert.ThrowsException<SolutionNotFoundException>(
            () => CoolProp.HAPropsSI("T", name1, value1, "P", pressure, name2, value2));
}
