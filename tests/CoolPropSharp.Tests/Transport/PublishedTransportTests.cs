using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.Transport;

/// <summary>
/// Compares with values printed in the publications of the correlations. The tables beside this file name them.
/// </summary>
[TestClass]
public class PublishedTransportTests
{
    /// <summary>Lines of the table of viscosities.</summary>
    public static IEnumerable<object[]> Viscosities =>
        CheckValue.ReadTable("PublishedViscosities.txt").Select(line => new object[] { line });

    /// <summary>Lines of the table of thermal conductivities.</summary>
    public static IEnumerable<object[]> Conductivities =>
        CheckValue.ReadTable("PublishedConductivities.txt").Select(line => new object[] { line });

    [TestMethod]
    [DynamicData(nameof(Viscosities))]
    public void The_viscosity_is_the_published_one(CheckValue line)
    {
        double viscosity = line.CreateState().Viscosity;

        AssertAreClose(line.Expected, viscosity * 1e6, line.Tolerance, "viscosity in µPa·s");
    }

    [TestMethod]
    [DynamicData(nameof(Conductivities))]
    public void The_thermal_conductivity_is_the_published_one(CheckValue line)
    {
        double conductivity = line.CreateState().ThermalConductivity;

        AssertAreClose(line.Expected, conductivity * 1e3, line.Tolerance, "conductivity in mW/(m·K)");
    }
}
