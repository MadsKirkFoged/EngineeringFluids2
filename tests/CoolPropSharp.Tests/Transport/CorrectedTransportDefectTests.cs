using CoolPropSharp.Data;
using CoolPropSharp.Transport.Fluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.Transport;

/// <summary>
/// One proof for every proven error of the transport properties of CoolProp 8.1.0 that is corrected here.
/// docs/DIFFERENCES.md lists them under the same references. Results of the original in the comments were recorded from
/// its DLL.
/// </summary>
[TestClass]
public class CorrectedTransportDefectTests
{
    private const Property T = Property.Temperature;
    private const Property Rho = Property.MolarDensity;

    // The critical points that the correlations for helium and methane contain.
    private const double HeliumTemperature = 5.18992;
    private const double HeliumDensity = 69.158;
    private const double MethaneTemperature = 190.55;
    private const double MethaneDensity = 10139;

    [TestMethod]
    [DataRow(5.25, 69.227, DisplayName = "The equation of the original gives -5.886e-5 / Pa.")]
    [DataRow(5.30, 69.227, DisplayName = "The equation of the original gives -1.020e-6 / Pa.")]
    [DataRow(5.50, 69.227, DisplayName = "The equation of the original gives -9.93e-10 / Pa.")]
    [DataRow(5.25, 72.0, DisplayName = "The equation of the original gives 1.152e-2 / Pa.")]
    [DataRow(5.30, 75.0, DisplayName = "The equation of the original gives 9.894e-4 / Pa.")]
    [DataRow(5.30, 60.0, DisplayName = "The equation of the original gives 3.556e-4 / Pa.")]
    public void Defect_04_16_1_the_scaled_equation_gives_the_compressibility_of_helium(
        double temperature, double density)
    {
        // The equation is an approximation for the critical region, so it can only agree roughly. That of the original
        // is wrong by a factor of 8 or more, or negative, which no stable fluid can be.
        double expected = Fluid.LoadPure("Helium")
            .StateAt(T, temperature, Property.MassDensity, density)[Property.IsothermalCompressibility];

        double scaled = HeliumCriticalEnhancement.ScaledCompressibility(
            density, Math.Abs(1 - temperature / HeliumTemperature), Math.Abs(1 - density / HeliumDensity));

        AssertAreClose(expected, scaled, 0.2);
    }

    [TestMethod]
    [DataRow(5.25, 69.227, 23.71, DisplayName = "The original gives no number.")]
    [DataRow(5.25, 72.0, 23.43, DisplayName = "The original gives 96.68 mW/(m·K).")]
    [DataRow(5.25, 65.0, 22.97, DisplayName = "The original gives 60.68 mW/(m·K).")]
    [DataRow(5.30, 75.0, 21.00, DisplayName = "The original gives 39.06 mW/(m·K).")]
    [DataRow(5.50, 60.0, 17.79, DisplayName = "The original gives 24.93 mW/(m·K).")]
    [DataRow(5.50, 69.227, 18.92, DisplayName = "The original gives 16.52 mW/(m·K).")]
    public void Defect_04_16_1_the_conductivity_of_helium_uses_the_right_compressibility(
        double temperature, double density, double expected)
    {
        // The expected values come from a separate calculation: docs/behaviour/04-transport.md, 16.1.
        PureFluidState state = Fluid.LoadPure("Helium").StateAt(T, temperature, Property.MassDensity, density);

        AssertAreClose(expected, state.ThermalConductivity * 1e3, 3e-4);
    }

    [TestMethod]
    [DataRow("R141b", 0.55)]
    [DataRow("R141b", 0.70)]
    [DataRow("R142b", 0.60)]
    [DataRow("R218", 0.65)]
    [DataRow("RC318", 0.70)]
    [DataRow("R227EA", 0.60)]
    [DataRow("R143a", 0.55)]
    public void Defect_04_16_5_a_dilute_gas_has_a_viscosity(string fluid, double reducedTemperature)
    {
        // The original refuses these saturated vapours with "Not able to get a solution". Their viscosity must be close
        // to the limit of zero density, which the original does calculate.
        PureFluidModel model = Fluid.LoadPure(fluid);
        double temperature = reducedTemperature * model.Constant(Property.CriticalTemperature);
        PureFluidState vapour = model.StateAt(T, temperature, Property.MolarQuality, 1);

        double limit = model.StateAt(T, temperature, Rho, 1e-6).Viscosity;

        AssertAreClose(limit, vapour.Viscosity, 0.02);
        for (double part = 0.5; part > 1e-6; part /= 10)
        {
            AssertAreClose(limit, model.StateAt(T, temperature, Rho, part * vapour.MolarDensity).Viscosity, 0.02);
        }
    }

    [TestMethod]
    public void Defect_04_16_5_only_dilute_gases_use_the_simple_rule()
    {
        // Corresponding states of dense fluids are found, so the simple rule never hides an error there.
        PureFluidModel model = Fluid.LoadPure("R141b");
        PureFluidModel reference = Fluid.LoadPure("n-Propane");
        double critical = model.Constant(Property.CriticalMolarDensity);

        for (double reducedDensity = 0.1; reducedDensity < 2.5; reducedDensity += 0.1)
        {
            PureFluidState state = model.StateAt(T, 500, Rho, reducedDensity * critical);
            Assert.IsTrue(state.FindConformalState(reference).MolarDensity > 0);
        }
    }

    [TestMethod]
    public void Defect_04_16_6_the_scaled_equation_of_methane_has_no_gap()
    {
        // theta contains a power of 1 - 6.098·x. Where this number is negative, theta is 1. The original decides with a
        // wrong exponent, and between x = 1/6.098 and larger values it raises a negative number to a power of 0.71.
        const double DensityDistance = 0.02;
        const double LimitOfTheta = 1 / 6.098;
        static double Susceptibility(double x) => MethaneConductivity.ScaledSusceptibility(
            x * Math.Pow(DensityDistance, 1 / 0.355), DensityDistance);

        AssertAreClose(Susceptibility(LimitOfTheta), Susceptibility(LimitOfTheta * (1 + 1e-9)), 1e-6);
        for (double x = -1; x < 0.45; x += 0.01)
        {
            Assert.IsTrue(Susceptibility(x) > 0, $"x = {x}");
            Assert.IsTrue(Susceptibility(x + 0.01) > Susceptibility(x), $"It must grow towards the spinodal, x = {x}");
        }
    }

    /// <summary>
    /// The original treats a quality below 1e-9 as a rounding error, and uses the density of the whole for the viscosity. In a cold
    /// fluid even less vapour takes a sixth of the volume.
    /// </summary>
    [TestMethod]
    [DataRow("Ethanol", 164.4, 16475, DisplayName = "The original gives 0.02088 Pa·s, and 0.08296 for the boiling liquid.")]
    [DataRow("n-Propane", 85.6, 15000, DisplayName = "The original gives 0.000875 Pa·s, and 0.01071 for the boiling liquid.")]
    public void Defect_04_1_3_a_liquid_with_visible_bubbles_has_no_viscosity(string fluid, double temperature, double density)
    {
        PureFluidState state = Fluid.LoadPure(fluid).StateAt(T, temperature, Rho, density);

        Assert.IsTrue(state.VapourQuality is > 0 and < 1e-9);
        Assert.ThrowsException<PropertyNotAvailableException>(() => state.Viscosity);
        Assert.ThrowsException<PropertyNotAvailableException>(() => state.ThermalConductivity);
        Assert.ThrowsException<PropertyNotAvailableException>(() => state[Property.PrandtlNumber]);
    }

    [TestMethod]
    [DataRow("Ethanol", 164.4)]
    [DataRow("n-Propane", 300)]
    public void Defect_04_1_3_a_rounding_error_of_the_quality_does_not_matter(string fluid, double temperature)
    {
        PureFluidModel model = Fluid.LoadPure(fluid);
        PureFluidState liquid = model.StateAt(T, temperature, Property.MolarQuality, 0);

        PureFluidState state = model.StateAt(T, temperature, Rho, liquid.MolarDensity * (1 - 1e-10));

        Assert.IsTrue(state.VapourQuality is > 0 and < 1e-9);
        Assert.AreEqual(liquid.Viscosity, state.Viscosity);
        Assert.AreEqual(liquid.ThermalConductivity, state.ThermalConductivity);
    }

    [TestMethod]
    public void Defect_04_16_6_the_conductivity_of_methane_rises_smoothly_towards_the_spinodal()
    {
        // The original gives 2.7835, 2.8887 and 3.3488 W/(m·K) at the first three temperatures, but no number at the
        // last one.
        PureFluidModel methane = Fluid.LoadPure("Methane");
        double Conductivity(double temperature) => methane
            .StateAt(T, temperature, Rho, 1.02 * MethaneDensity, Phase.Liquid).ThermalConductivity;

        AssertAreClose(2.7834958803163078, Conductivity(190.5499), 1e-10);
        AssertAreClose(2.8887026320714293, Conductivity(190.5498), 1e-10);
        AssertAreClose(3.34879385579828, Conductivity(190.5495), 1e-10);
        AssertAreClose(4.7394, Conductivity(190.5490), 1e-4);
        Assert.IsTrue(190.5490 < MethaneTemperature);
    }

    /// <summary>
    /// Saturated liquid. Kaye and Laby, Tables of Physical and Chemical Constants, as quoted by wiki.anton-paar.com/en/pentane. The
    /// tolerance is that of the correlation, not of the table: 1 %, and 2.5 % at 0 °C.
    /// </summary>
    [TestMethod]
    [DataRow(0, 0.273, 0.025, DisplayName = "The original gives 0.2313 mPa·s.")]
    [DataRow(25, 0.214, 0.01, DisplayName = "The original gives 0.1797 mPa·s.")]
    [DataRow(30, 0.205, 0.01, DisplayName = "The original gives 0.1710 mPa·s.")]
    [DataRow(50, 0.173, 0.01, DisplayName = "The original gives 0.1401 mPa·s.")]
    [DataRow(75, 0.140, 0.01, DisplayName = "The original gives 0.1092 mPa·s.")]
    [DataRow(100, 0.115, 0.01, DisplayName = "The original gives 0.0845 mPa·s.")]
    public void Defect_04_16_2_liquid_pentane_has_the_measured_viscosity(double celsius, double expected, double tolerance)
    {
        PureFluidState liquid = Fluid.LoadPure("n-Pentane").StateAt(T, celsius + 273.15, Property.MolarQuality, 0);

        AssertAreClose(expected, liquid.Viscosity * 1e3, tolerance);
    }

    [TestMethod]
    [DataRow(270)]
    [DataRow(300)]
    [DataRow(350)]
    [DataRow(400)]
    [DataRow(450)]
    public void Defect_04_16_2_liquid_pentane_agrees_with_the_newer_model(double temperature)
    {
        // The model of NISTIR 8209 is independent of this one. The original is 17 to 43 % below it.
        double Viscosity(bool newer) => Fluid
            .LoadPure("n-Pentane", new PureFluidOptions { UseNewerTransportModels = newer })
            .StateAt(T, temperature, Property.MolarQuality, 0).Viscosity;

        AssertAreClose(Viscosity(newer: true), Viscosity(newer: false), 0.05);
    }

    /// <summary>
    /// Conductivity of saturated vapour in mW/(m·K) from the NIST Chemistry WebBook. The viscosity and the critical enhancement
    /// of NIST are slightly different, so the values agree within 0.5 %, not in all printed digits.
    /// </summary>
    [TestMethod]
    [DataRow("R22", 180, 4.7193, DisplayName = "R22, 5.134 with the molecule of the original, whose search fails here.")]
    [DataRow("R22", 225, 6.6797, DisplayName = "R22, the original gives 7.261.")]
    [DataRow("R22", 270, 9.1366, DisplayName = "R22, the original gives 9.964.")]
    [DataRow("R124", 180, 5.1166, DisplayName = "R124, 5.671 with the molecule of the original, whose search fails here.")]
    [DataRow("R124", 230, 7.6484, DisplayName = "R124, 8.461 with the molecule of the original, whose search fails here.")]
    [DataRow("R124", 280, 10.677, DisplayName = "R124, 11.820 with the molecule of the original, whose search fails here.")]
    public void Defect_04_16_4_the_conductivity_uses_the_published_molecule(
        string fluid, double temperature, double expected)
    {
        PureFluidState vapour = Fluid.LoadPure(fluid).StateAt(T, temperature, Property.MolarQuality, 1);

        AssertAreClose(expected, vapour.ThermalConductivity * 1e3, 5e-3);
    }

    /// <summary>
    /// Viscosity in µPa·s at 101325 Pa, from the table of V. D. Arp, R. D. McCarty and D. G. Friend, NIST Technical Note 1334 (1998).
    /// </summary>
    [TestMethod]
    [DataRow(100, 9.778)]
    [DataRow(120, 10.79)]
    [DataRow(140, 11.94)]
    public void Defect_04_16_7_the_viscosity_of_helium_is_that_of_the_report(double temperature, double expected)
    {
        double viscosity = Fluid.LoadPure("Helium").StateAt(T, temperature, Property.Pressure, 101_325).Viscosity;

        AssertAreClose(expected, viscosity * 1e6, 5e-4);
    }

    [TestMethod]
    [DataRow(1e3)]
    [DataRow(101_325)]
    [DataRow(1e7)]
    public void Defect_04_16_7_the_viscosity_of_helium_has_no_jump(double pressure)
    {
        // The original falls by 2 % at 100 K and 1 bar. A gas that is heated at constant pressure becomes more viscous.
        PureFluidModel helium = Fluid.LoadPure("Helium");
        double Viscosity(double temperature) => helium.StateAt(T, temperature, Property.Pressure, pressure).Viscosity;

        foreach (double end in new[] { 100.0, 110.0 })
        {
            AssertAreClose(Viscosity(end), Viscosity(end + 1e-7), 1e-8);
        }

        for (double temperature = 98; temperature < 112; temperature += 0.1)
        {
            double rise = Viscosity(temperature + 0.1) / Viscosity(temperature) - 1;
            Assert.IsTrue(rise is > 2e-4 and < 8e-4, $"{rise} at {temperature} K");
        }
    }

    /// <summary>
    /// Mylona et al., J. Phys. Chem. Ref. Data 43 (2014) 043104, and for toluene Assael et al., J. Phys. Chem. Ref. Data 41 (2012)
    /// 023104. They print the conductivity in mW/(m·K), and the viscosity in µPa·s that belongs to it. Ours is another one, and the
    /// critical enhancement is proportional to 1/viscosity.
    /// </summary>
    [TestMethod]
    [DataRow("o-Xylene", 635, 270, 28.59, 96.4, 0.05, DisplayName = "o-Xylene, 96.75 with the constant of the original.")]
    [DataRow("m-Xylene", 616, 220, 36.41, 82.8, 0.05, DisplayName = "m-Xylene, 83.03 with the constant of the original.")]
    [DataRow("p-Xylene", 620, 287, 23.98, 107.7, 0.05, DisplayName = "p-Xylene, 108.20 with the constant of the original.")]
    [DataRow("EthylBenzene", 617, 316, 33.22, 140.2, 0.05, DisplayName = "Ethylbenzene, 141.05 with the constant of the original.")]
    [DataRow("Toluene", 595, 46.512, 15.660, 41.549, 0.0005, DisplayName = "Toluene, 41.555 with the constant of the original.")]
    public void Defect_04_16_10_the_critical_enhancement_has_the_published_amplitude(
        string fluid, double temperature, double density, double viscosity, double expected, double printedDigits)
    {
        PureFluidState state = Fluid.LoadPure(fluid).StateAt(T, temperature, Property.MassDensity, density);
        double enhancement = state.ConductivityContributions().Critical;

        double conductivity = state.ThermalConductivity
            + enhancement * (state.Viscosity / (viscosity * 1e-6) - 1);

        Assert.AreEqual(expected, conductivity * 1e3, printedDigits);
    }

    [TestMethod]
    public void Defect_04_16_10_the_critical_enhancement_of_ethanol_has_the_published_amplitude()
    {
        // Assael et al., J. Phys. Chem. Ref. Data 42 (2013) 023102, section 3.3.1. None of the printed conductivities is close enough to
        // the critical point to show the amplitude, so this compares the constant.
        var data = (StagedConductivityData)FluidLibrary.Shipped.Find("Ethanol").Transport!.Conductivity!;

        Assert.AreEqual(1.02, ((OlchowySengersData)data.Critical).Amplitude);
    }

    /// <summary>D. G. Friend, H. Ingham and J. F. Ely, J. Phys. Chem. Ref. Data 20 (1991) 275, table A3, in mW/(m·K).</summary>
    [TestMethod]
    [DataRow(330, 5e6, 34.7, DisplayName = "330 K, the original gives 34.47.")]
    [DataRow(360, 10e6, 53.4, DisplayName = "360 K, the original gives 53.04.")]
    [DataRow(370, 10e6, 50.9, DisplayName = "370 K, the original gives 50.40.")]
    public void Defect_04_16_11_the_conductivity_of_ethane_is_that_of_the_published_table(
        double temperature, double pressure, double expected)
    {
        PureFluidState state = Fluid.LoadPure("Ethane").StateAt(T, temperature, Property.Pressure, pressure);

        Assert.AreEqual(expected, state.ThermalConductivity * 1e3, 0.1);
    }
}
