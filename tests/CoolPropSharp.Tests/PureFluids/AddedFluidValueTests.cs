using System.Globalization;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.PureFluids;

/// <summary>Compares the fluids that CoolProp does not have with the values printed in their publications.</summary>
[TestClass]
public class AddedFluidValueTests
{
    private static readonly (Property Property, double Unit)[] s_columns =
    [
        (Property.Pressure, 1e6),
        (Property.MolarIsochoricHeatCapacity, 1),
        (Property.MolarIsobaricHeatCapacity, 1),
        (Property.SpeedOfSound, 1),
        (Property.MolarEnthalpy, 1),
        (Property.MolarEntropy, 1),
        (Property.MolarHelmholtzEnergy, 1),
    ];

    /// <summary>Lines of the table beside this file.</summary>
    public static IEnumerable<object[]> Lines => File
        .ReadLines(Path.Combine(AppContext.BaseDirectory, "PureFluids", "AddedFluids.txt"))
        .Where(line => line.Length > 0 && line[0] != '#')
        .Select(line => new object[] { line });

    [TestMethod]
    [DynamicData(nameof(Lines))]
    public void The_equation_gives_the_printed_values(string line)
    {
        string[] cells = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        double Number(int column) => double.Parse(cells[column], CultureInfo.InvariantCulture);
        PureFluidState state = Fluid.LoadPure(cells[0]).StateAt(
            Property.Temperature, Number(1), Property.MolarDensity, Number(2) * 1e3);

        for (int i = 0; i < s_columns.Length; i++)
        {
            if (cells[i + 3] != "-")
            {
                (Property property, double unit) = s_columns[i];
                AssertAreClose(Number(i + 3) * unit, state[property], Number(10), $"{property}");
            }
        }
    }

    /// <summary>
    /// B. A. Younglove, NBS TN 1048 (1982), appendix C, at 0.101325 MPa. The table uses a separate equation for the vapour pressure,
    /// which gives a temperature 0.03 K lower than the equation of state.
    /// </summary>
    [TestMethod]
    [DataRow(1, 0.0879, 4728.5, 227.83, 29.65, 39.49, 144.1)]
    [DataRow(0, 21.6563, -6827.8, 147.66, 40.30, 72.20, 757.5)]
    public void Boiling_nitrogen_trifluoride_has_the_printed_properties(
        double quality, double density, double enthalpy, double entropy, double cv, double cp, double speedOfSound)
    {
        PureFluidState state = Fluid.LoadPure("NF3").StateAt(Property.Pressure, 101325, Property.MolarQuality, quality);

        Assert.AreEqual(144.1082, state.Temperature, 0.04);
        AssertAreClose(density * 1e3, state.MolarDensity, 4e-4);
        AssertAreClose(enthalpy, state[Property.MolarEnthalpy], 4e-4);
        AssertAreClose(entropy, state[Property.MolarEntropy], 1e-4);
        AssertAreClose(cv, state[Property.MolarIsochoricHeatCapacity], 2e-4);
        AssertAreClose(cp, state[Property.MolarIsobaricHeatCapacity], 2e-4);
        AssertAreClose(speedOfSound, state.SpeedOfSound, 3e-4);
    }

    /// <summary>
    /// The published critical points. Those of the hexanes, of the amines and of n-hexadecane hold with all printed digits only when
    /// every coefficient is right: the isotherm has a horizontal inflection point there.
    /// </summary>
    [TestMethod]
    [DataRow("3-Methylpentane", 506.0, 2.78, 3.1845, 3e-5)]
    [DataRow("22Dimethylbutane", 490.0, 2.78, 3.1380, 4e-5)]
    [DataRow("23Dimethylbutane", 500.6, 2.80, 3.1610, 8e-5)]
    [DataRow("n-Hexadecane", 722.1, 1.000, 1.4799, 4e-5)]
    [DataRow("n-Docosane", 792.2, 0.723, 1.1740, 3e-5)]
    [DataRow("Monoethanolamine", 671.4, 5.39, 8.125, 1e-5)]
    [DataRow("Diethanolamine", 736.5, 3.3, 4.95075, 1e-5)]
    [DataRow("Methyldiethanolamine", 741, 2.72, 4.6899, 1e-5)]
    [DataRow("1-Hexene", 504.00, 2.83, 3.06297, 1e-5)]
    [DataRow("NitrogenTrifluoride", 234.0, 7.92, 4.4607, 1e-5)]
    [DataRow("CarbonDioxide-2026", 304.1282, 10.6249, 7.37703, 1e-5)]
    public void The_isotherm_is_flat_at_the_published_critical_point(
        string name, double temperature, double density, double pressure, double tolerance)
    {
        PureFluidModel fluid = Fluid.LoadPure(name);
        double PressureAt(double factor) =>
            fluid.Equations.Equation.PressureAt(temperature, density * 1e3 * factor).Pressure;

        AssertAreClose(pressure * 1e6, PressureAt(1), tolerance, "p");
        AssertAreClose(PressureAt(1), PressureAt(0.98), 1e-4, "p of a lower density");
        AssertAreClose(PressureAt(1), PressureAt(1.02), 1e-4, "p of a higher density");
    }

    /// <summary>
    /// The ideal-gas constants of these publications make enthalpy and entropy zero for the saturated liquid at the normal boiling
    /// point. Romeo and Lemmon print them with four digits only.
    /// </summary>
    [TestMethod]
    [DataRow("3-Methylpentane", 336.379, 1e-3)]
    [DataRow("22Dimethylbutane", 322.846, 1e-3)]
    [DataRow("23Dimethylbutane", 331.177, 1e-3)]
    [DataRow("Methyldiethanolamine", 519.72, 1e-3)]
    [DataRow("1-Hexene", 336.61, 1e-2)]
    [DataRow("Monoethanolamine", 443.564, 1e-3)]
    [DataRow("Diethanolamine", 541.234, 1e-2)]
    [DataRow("n-Hexadecane", 559.90, 30)]
    [DataRow("n-Docosane", 641.30, 60)]
    public void Enthalpy_and_entropy_are_zero_at_the_normal_boiling_point(string name, double temperature, double tolerance)
    {
        PureFluidState liquid = Fluid.LoadPure(name).StateAt(Property.Pressure, 101325, Property.MolarQuality, 0);

        Assert.AreEqual(temperature, liquid.Temperature, 0.006);
        Assert.AreEqual(0, liquid[Property.MolarEnthalpy], tolerance);
        Assert.AreEqual(0, liquid[Property.MolarEntropy], tolerance / 200);
    }

    /// <summary>E. W. Lemmon, A. H. Harvey and R. Hellmann, NIST IR 8608 (2026), text of sections 5 and 10.</summary>
    [TestMethod]
    public void The_new_equation_of_carbon_dioxide_has_the_properties_in_the_report()
    {
        PureFluidModel fluid = Fluid.LoadPure("CarbonDioxide-2026");
        PureFluidState At(double temperature, double quality) =>
            fluid.StateAt(Property.Temperature, temperature, Property.MolarQuality, quality);
        PureFluidState liquid = At(216.5909, 0);
        PureFluidState vapour = At(216.5909, 1);
        PureFluidState reference = At(273.15, 0);

        Assert.AreEqual(0.51795e6, liquid.Pressure, 5);
        Assert.AreEqual(37.345, 1e6 / liquid.MolarDensity, 0.0005);
        Assert.AreEqual(15425, vapour[Property.MolarEnthalpy] - liquid[Property.MolarEnthalpy], 0.5);
        Assert.AreEqual(3169.9, 1e6 / vapour.MolarDensity - 28.56, 0.05);
        AssertAreClose(200e3, reference.MassEnthalpy, 1e-9);
        AssertAreClose(1000, reference.MassEntropy, 1e-9);
    }

    /// <summary>
    /// Figure 13 of the report shows a density measured by Seitz et al. at 573 K and 100 MPa. It is 0.2 % above the equation of Span
    /// and Wagner and 0.26 % below the new one.
    /// </summary>
    [TestMethod]
    public void The_two_equations_of_carbon_dioxide_differ_at_high_pressure_as_in_the_report()
    {
        double DensityOf(string name) =>
            Fluid.LoadPure(name).StateAt(Property.Temperature, 573.15, Property.Pressure, 100e6).MolarDensity;

        Assert.AreEqual(0.0046, DensityOf("CO2-2026") / DensityOf("CO2") - 1, 0.0005);
    }

    /// <summary>The report says that both equations agree within their uncertainties for most properties.</summary>
    [TestMethod]
    [DataRow(230, 5e6)]
    [DataRow(280, 1e6)]
    [DataRow(290, 20e6)]
    [DataRow(320, 30e6)]
    [DataRow(400, 10e6)]
    [DataRow(700, 20e6)]
    [DataRow(1000, 10e6)]
    public void Both_equations_of_carbon_dioxide_agree(double temperature, double pressure)
    {
        PureFluidState older = Fluid.LoadPure("CO2").StateAt(Property.Temperature, temperature, Property.Pressure, pressure);
        PureFluidState newer = Fluid.LoadPure("CO2-2026").StateAt(Property.Temperature, temperature, Property.Pressure, pressure);

        AssertAreClose(older.MolarDensity, newer.MolarDensity, 1e-3, "density");
        AssertAreClose(older.MassIsobaricHeatCapacity, newer.MassIsobaricHeatCapacity, 1e-2, "cp");
        AssertAreClose(older.SpeedOfSound, newer.SpeedOfSound, 1e-2, "speed of sound");
        AssertAreClose(older.Viscosity, newer.Viscosity, 5e-3, "viscosity");
        AssertAreClose(older.ThermalConductivity, newer.ThermalConductivity, 2e-2, "conductivity");
    }
}
