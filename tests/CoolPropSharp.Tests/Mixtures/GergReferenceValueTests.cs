using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures;

/// <summary>
/// Compares the GERG equations with teqp 0.23.2 of NIST, an independent implementation. The numbers are a sample of those in
/// the source code of CoolProp 8.1.0 (src/Backends/GERG/GERGReferenceValues.h), which its authors calculated with teqp and
/// use for the same purpose.
/// </summary>
/// <remarks>
/// All 1174 states of that file were compared once with a separate program. 1156 agreed within 2e-12. The other 18 have mole
/// fractions that add up to 1.00000001, and agreed within 3e-7.
/// </remarks>
[TestClass]
public sealed class GergReferenceValueTests
{
    [TestMethod]
    [DataRow(GergEdition.Gerg2004, "isopentane", 598.455, 1635.5092905,
        -0.288272340527951, -0.0794526729322174, 6156496.38693958, 205.905736558505, 218.266586132376)]
    [DataRow(GergEdition.Gerg2004, "carbonmonoxide", 172.64, 5425,
        -0.290831841085425, 2.7093215664352, 5814444.41533974, 23.2656816224351, 255.781888091486)]
    [DataRow(GergEdition.Gerg2008, "methane", 247.7332, 5069.6713595,
        -0.300568589930107, 3.55810223019054, 7707672.78086536, 28.5883320826798, 378.581874007321)]
    [DataRow(GergEdition.Gerg2008, "nitrogen", 164.0496, 5591.95,
        -0.291761584152273, 2.55079784662602, 5686907.47527095, 23.5355003619478, 248.156168646865)]
    [DataRow(GergEdition.Gerg2008, "carbondioxide", 395.36666, 5312.489349,
        -0.286711773285855, 3.98137923932161, 13180695.7185501, 37.6573725679931, 284.237526445367)]
    [DataRow(GergEdition.Gerg2008, "ethane", 396.9186, 3435.42727,
        -0.295554809662693, 3.46451477938554, 8444437.38270538, 60.1909056063256, 306.731698979197)]
    [DataRow(GergEdition.Gerg2008, "propane", 480.7725, 2500.021544,
        -0.291192398399856, 2.59265124067658, 7501854.04982058, 104.656851884444, 261.863731353242)]
    [DataRow(GergEdition.Gerg2008, "n-butane", 552.6625, 1960.008396,
        -0.287552081825214, 1.26678981006193, 6795808.163692, 156.012111096826, 237.135722177304)]
    [DataRow(GergEdition.Gerg2008, "isobutane", 530.1621, 1930.07147,
        -0.285065584717032, 1.51324743933859, 6432322.46688384, 151.802475416567, 232.524093924472)]
    [DataRow(GergEdition.Gerg2008, "n-pentane", 610.61, 1607.788794,
        -0.289067796353096, -0.280839872493988, 6183162.90938066, 208.076111867738, 220.99807475265)]
    [DataRow(GergEdition.Gerg2008, "isopentane", 598.455, 1635.5,
        -0.288989345083193, -0.0794583534419177, 6159331.33487031, 205.943147140624, 218.4268845424)]
    [DataRow(GergEdition.Gerg2008, "n-hexane", 660.166, 1352.9389375,
        -0.272200051059976, -2.08462004840683, 5687527.42436785, 262.472344532258, 208.785507262524)]
    [DataRow(GergEdition.Gerg2008, "n-heptane", 702.169, 1157.662217,
        -0.275712908146532, -4.05891223693165, 5178851.78145917, 316.698539563269, 198.619210769183)]
    [DataRow(GergEdition.Gerg2008, "n-octane", 740.116, 1028.2020635,
        -0.265942385499717, -6.18554165496078, 4890486.48110705, 371.926605202045, 191.335952128422)]
    [DataRow(GergEdition.Gerg2008, "hydrogen", 43.147, 7470,
        -0.298537426444808, -10.283239153446, 1963977.73568187, 13.1297108422246, 519.81483330097)]
    [DataRow(GergEdition.Gerg2008, "oxygen", 200.9735, 6815,
        -0.29839566985913, 3.40846468195037, 8435359.07922124, 23.2908796779747, 256.017632363114)]
    [DataRow(GergEdition.Gerg2008, "carbonmonoxide", 172.718, 5425,
        -0.291826289281921, 2.71092261791236, 5829145.30400429, 23.1075224139558, 256.655739901989)]
    [DataRow(GergEdition.Gerg2008, "water", 841.2248, 8936.858045,
        -0.306621962652413, 3.78428061989271, 45724835.3878741, 42.1061749344872, 632.709033190836)]
    [DataRow(GergEdition.Gerg2008, "helium", 6.75389, 8699.5,
        -0.350030941795006, -97.8208505154064, 337549.906624823, 12.3389163883573, 137.32982184996)]
    [DataRow(GergEdition.Gerg2008, "argon", 195.8931, 6703.7148295,
        -0.300020309285104, 3.42495474331644, 8060327.29264219, 14.7582135148625, 257.487976424658)]
    [DataRow(GergEdition.Gerg2008, "hydrogensulfide", 485.03, 5095,
        -0.283750815851684, 3.88614956190821, 15432695.3882273, 32.5380476758346, 363.337052134265)]
    [DataRow(GergEdition.Gerg2008, "n-nonane", 772.915, 905,
        -0.269400783275521, -8.43276096204062, 4507715.58046405, 426.255704674986, 184.862446349386)]
    [DataRow(GergEdition.Gerg2008, "n-decane", 803.01, 820,
        -0.261472598808952, -10.7921904608325, 4302487.505867, 482.695389631821, 180.552841335575)]
    public void Pure_components_agree_with_teqp(
        GergEdition edition,
        string name,
        double temperature,
        double density,
        double residual,
        double ideal,
        double pressure,
        double heatCapacity,
        double speedOfSound)
    {
        // Helium and hydrogen have their critical points below the range of the equation.
        var options = new MixtureOptions { CheckLimits = false };
        var model = GergModel.Create(edition, [name], new Composition(1), options);

        AssertState(model, temperature, density, residual, ideal, pressure, heatCapacity, speedOfSound);
    }

    [TestMethod]
    [DataRow("methane", "propane", -1.65325800301635, 2.84608257758748,
        -10825601.8517294, 2531.02883604332, 322.579005857058)]
    [DataRow("methane", "oxygen", -0.171228192264745, 2.89488549398602,
        8848796.60020867, 24.3934310117218, 328.142662239253)]
    [DataRow("nitrogen", "ethane", -0.577564982630318, 2.87444540269658,
        5352116.54575621, 42.8282437618586, 231.693974795591)]
    [DataRow("nitrogen", "hydrogen", 0.0413230518869922, 2.9004054521874,
        10922285.4077074, 20.6356501856722, 529.935808972337)]
    [DataRow("carbondioxide", "hydrogen", -0.121454923427155, 2.89466566040948,
        9313151.10594977, 23.6284162539688, 389.955132835702)]
    [DataRow("ethane", "oxygen", -0.361529096079312, 2.88270338779369,
        7100269.72229328, 31.7699987486941, 257.708425597344)]
    [DataRow("n-butane", "hydrogensulfide", -3.80040856005596, 2.84237998814921,
        -32585116.0668485, 3260.55038102795, 477.028920659689)]
    [DataRow("isobutane", "oxygen", -0.656933018365836, 2.84969463533647,
        4685469.22876116, 55.1110368301977, 164.973120028084)]
    [DataRow("n-hexane", "oxygen", -1.05029661009602, 2.8144682393114,
        1922811.90565059, 104.043210716486, 86.1801156295921)]
    [DataRow("n-octane", "hydrogen", -1.02424698306227, 2.78107731222454,
        2763851.98192679, 86.3208577433384, 125.444268026277)]
    [DataRow("hydrogen", "oxygen", -0.00533050829445462, 2.90001008745424,
        10444429.0786689, 20.9754613469313, 406.356549841313)]
    [DataRow("carbonmonoxide", "hydrogensulfide", -0.585228210883187, 2.89407753497404,
        4889465.20463967, 39.2952809051293, 211.614845627161)]
    [DataRow("helium", "hydrogensulfide", -0.161296072447539, 2.90068650112612,
        8929150.36200031, 21.3042320072781, 357.858376431993)]
    public void Mixtures_of_two_components_agree_with_teqp(
        string first,
        string second,
        double residual,
        double ideal,
        double pressure,
        double heatCapacity,
        double speedOfSound)
    {
        var model = GergModel.Create(GergEdition.Gerg2008, [first, second], new Composition(0.4, 0.6));

        AssertState(model, 250, 5000, residual, ideal, pressure, heatCapacity, speedOfSound);
    }

    /// <summary>The phase is imposed, because some of these states would split into two phases.</summary>
    private static void AssertState(
        GergModel model,
        double temperature,
        double density,
        double residual,
        double ideal,
        double pressure,
        double heatCapacity,
        double speedOfSound)
    {
        MixtureState state = model.StateAt(
            Property.Temperature, temperature, Property.MolarDensity, density, Phase.Gas);

        AssertClose(residual, state[Property.ResidualHelmholtz]);
        AssertClose(ideal, state[Property.IdealHelmholtz]);
        AssertClose(pressure, state.Pressure);
        AssertClose(heatCapacity, state[Property.MolarIsochoricHeatCapacity]);
        AssertClose(speedOfSound, state.SpeedOfSound);
    }

    private static void AssertClose(double expected, double actual) =>
        Assert.AreEqual(expected, actual, 1e-11 * Math.Abs(expected));
}
