using CoolPropSharp.Water97;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.Water97;

/// <summary>
/// Check tables for viscosity, thermal conductivity and surface tension of water. The numbers were taken from the
/// source of CoolProp 8.1.0, which quotes these tables.
/// </summary>
[TestClass]
public class PublishedTransportTests
{
    /// <summary>IAPWS R12-08, table 4, in µPa·s: viscosity without the increase at the critical point.</summary>
    [TestMethod]
    [DataRow(298.15, 998, 889.7351)]
    [DataRow(298.15, 1200, 1437.649467)]
    [DataRow(373.15, 1000, 307.883622)]
    [DataRow(433.15, 1, 14.538324)]
    [DataRow(433.15, 1000, 217.685358)]
    [DataRow(873.15, 1, 32.619287)]
    [DataRow(873.15, 100, 35.802262)]
    [DataRow(873.15, 600, 77.430195)]
    [DataRow(1173.15, 1, 44.217245)]
    [DataRow(1173.15, 100, 47.640433)]
    [DataRow(1173.15, 400, 64.154608)]
    public void Viscosity_agrees_with_the_check_values(double temperature, double density, double viscosity) =>
        AssertAreClose(viscosity * 1e-6, IndustrialTransport.Viscosity(temperature, density), 5e-8);

    /// <summary>IAPWS R15-11, tables 7 and 8, in MPa and W/(m·K).</summary>
    [TestMethod]
    [DataRow(620, 20, 0.481485195)]
    [DataRow(620, 50, 0.545038940)]
    [DataRow(650, 0.3, 0.0522311024)]
    [DataRow(800, 50, 0.177709914)]
    public void Conductivity_agrees_with_the_check_values(
        double temperature, double pressure, double conductivity)
    {
        Water97State water = new Water97Model().StateAt(
            Property.Temperature, temperature, Property.Pressure, pressure * 1e6);

        AssertAreClose(conductivity, water[Property.ThermalConductivity], 5e-9);
    }

    /// <summary>IAPWS R15-11, table 9, next to the critical point, in W/(m·K).</summary>
    [TestMethod]
    [DataRow(222, 0.366879410)]
    [DataRow(322, 1.24182415)]
    public void Conductivity_next_to_the_critical_point_agrees_with_the_check_values(
        double density, double conductivity) =>
        AssertAreClose(
            conductivity,
            IndustrialTransport.Conductivity(NearCriticalEquation.AtDensity(647.35, density)),
            5e-9);

    /// <summary>
    /// IAPWS R1-76(2014), table 1, in °C and mN/m. The table does not contain values of the equation, which differ from
    /// it by up to 0.07 mN/m. The source of the original remarks the same.
    /// </summary>
    [TestMethod]
    [DataRow(20, 72.74)]
    [DataRow(100, 58.92)]
    [DataRow(200, 37.68)]
    [DataRow(300, 14.30)]
    [DataRow(370, 0.45)]
    public void Surface_tension_agrees_with_the_check_values(double celsius, double surfaceTension)
    {
        Water97State boiling = new Water97Model().StateAt(
            Property.Temperature, celsius + 273.15, Property.MassQuality, 0.5);

        Assert.AreEqual(surfaceTension, boiling[Property.SurfaceTension] * 1e3, 0.07);
    }
}
