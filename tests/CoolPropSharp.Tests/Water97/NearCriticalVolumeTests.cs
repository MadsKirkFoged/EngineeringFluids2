using CoolPropSharp.Water97;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.Water97;

/// <summary>
/// The equations for the volume around the critical point, IAPWS SR5-05(2016). The numbers of its check tables 3, 5, 11
/// and 13 were taken from IF97.h, a part of CoolProp 8.1.0 that quotes them. Pressure in MPa.
/// </summary>
[TestClass]
public class NearCriticalVolumeTests
{
    /// <summary>One unit of the tenth digit, the last one that is printed.</summary>
    private const double PrintedDigits = 1e-9;

    [TestMethod]
    [DataRow('a', 630, 50, 1.470853100e-3)]
    [DataRow('a', 670, 80, 1.503831359e-3)]
    [DataRow('b', 710, 50, 2.204728587e-3)]
    [DataRow('b', 750, 80, 1.973692940e-3)]
    [DataRow('c', 630, 20, 1.761696406e-3)]
    [DataRow('c', 650, 30, 1.819560617e-3)]
    [DataRow('d', 656, 26, 2.245587720e-3)]
    [DataRow('d', 670, 30, 2.506897702e-3)]
    [DataRow('e', 661, 26, 2.970225962e-3)]
    [DataRow('e', 675, 30, 3.004627086e-3)]
    [DataRow('f', 671, 26, 5.019029401e-3)]
    [DataRow('f', 690, 30, 4.656470142e-3)]
    [DataRow('g', 649, 23.6, 2.163198378e-3)]
    [DataRow('g', 650, 24, 2.166044161e-3)]
    [DataRow('h', 652, 23.6, 2.651081407e-3)]
    [DataRow('h', 654, 24, 2.967802335e-3)]
    [DataRow('i', 653, 23.6, 3.273916816e-3)]
    [DataRow('i', 655, 24, 3.550329864e-3)]
    [DataRow('j', 655, 23.5, 4.545001142e-3)]
    [DataRow('j', 660, 24, 5.100267704e-3)]
    [DataRow('k', 660, 23, 6.109525997e-3)]
    [DataRow('k', 670, 24, 6.427325645e-3)]
    [DataRow('l', 646, 22.6, 2.117860851e-3)]
    [DataRow('l', 646, 23, 2.062374674e-3)]
    [DataRow('m', 648.6, 22.6, 2.533063780e-3)]
    [DataRow('m', 649.3, 22.8, 2.572971781e-3)]
    [DataRow('n', 649.0, 22.6, 2.923432711e-3)]
    [DataRow('n', 649.7, 22.8, 2.913311494e-3)]
    [DataRow('o', 649.1, 22.6, 3.131208996e-3)]
    [DataRow('o', 649.9, 22.8, 3.221160278e-3)]
    [DataRow('p', 649.4, 22.6, 3.715596186e-3)]
    [DataRow('p', 650.2, 22.8, 3.664754790e-3)]
    [DataRow('q', 640, 21.1, 1.970999272e-3)]
    [DataRow('q', 643, 21.8, 2.043919161e-3)]
    [DataRow('r', 644, 21.1, 5.251009921e-3)]
    [DataRow('r', 648, 21.8, 5.256844741e-3)]
    [DataRow('s', 635, 19.1, 1.932829079e-3)]
    [DataRow('s', 638, 20, 1.985387227e-3)]
    [DataRow('t', 626, 17, 8.483262001e-3)]
    [DataRow('t', 640, 20, 6.227528101e-3)]
    [DataRow('u', 644.6, 21.5, 2.268366647e-3)]
    [DataRow('u', 646.1, 22, 2.296350553e-3)]
    [DataRow('v', 648.6, 22.5, 2.832373260e-3)]
    [DataRow('v', 647.9, 22.3, 2.811424405e-3)]
    [DataRow('w', 647.5, 22.15, 3.694032281e-3)]
    [DataRow('w', 648.1, 22.3, 3.622226305e-3)]
    [DataRow('x', 648, 22.11, 4.528072649e-3)]
    [DataRow('x', 649, 22.3, 4.556905799e-3)]
    [DataRow('y', 646.84, 22, 2.698354719e-3)]
    [DataRow('y', 647.05, 22.064, 2.717655648e-3)]
    [DataRow('z', 646.89, 22, 3.798732962e-3)]
    [DataRow('z', 647.15, 22.064, 3.701940010e-3)]
    public void Every_subregion_gives_the_published_volume(
        char subregion, double temperature, double pressure, double volume)
    {
        // The last two check values of subregions y and z lie outside of them, so the subregion is given.
        AssertAreClose(
            volume, NearCriticalVolume.InSubregion(subregion, temperature, pressure * 1e6), PrintedDigits);
    }

    [TestMethod]
    [DataRow("ab", 40, 693.0341408)]
    [DataRow("cd", 25, 649.3659208)]
    [DataRow("ef", 40, 713.9593992)]
    [DataRow("gh", 23, 649.8873759)]
    [DataRow("ij", 23, 651.5778091)]
    [DataRow("jk", 23, 655.8338344)]
    [DataRow("mn", 22.8, 649.6054133)]
    [DataRow("op", 22.8, 650.0106943)]
    [DataRow("qu", 22, 645.6355027)]
    [DataRow("rx", 22, 648.2622754)]
    [DataRow("uv", 22.3, 647.7996121)]
    [DataRow("wx", 22.3, 648.2049480)]
    public void The_lines_between_the_subregions_pass_through_the_published_points(
        string line, double pressure, double temperature) =>
        AssertAreClose(temperature, NearCriticalSubregions.LineAt(line, pressure), PrintedDigits);

    [TestMethod]
    public void The_volume_is_a_good_start_for_the_density_search_everywhere()
    {
        // Close to the critical point the volume changes so rapidly that only the pressure can be compared.
        for (double temperature = 624; temperature < 863; temperature += 7.3)
        {
            double lowest = temperature < 647
                ? SaturationLine.PressureAt(temperature) * 1.0001
                : Math.Max(RegionBoundaries.PressureBetween2And3(temperature), 22.6e6);
            for (double pressure = lowest; pressure <= 100e6; pressure *= 1.07)
            {
                double start = 1 / NearCriticalVolume.At(temperature, pressure);
                double density = NearCriticalEquation.At(temperature, pressure).Density;

                AssertAreClose(density, start, 1e-3, $"{temperature} K, {pressure} Pa");
            }
        }
    }
}
