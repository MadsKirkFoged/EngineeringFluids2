using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.HumidAir;

/// <summary>The equation of state of ice.</summary>
[TestClass]
public class IceStateTests
{
    [TestMethod]
    [DataRow(273.16, 611.657, 0.61167052, 1.0908581273664e-3, -333444.254079, -1220.6943393969)]
    [DataRow(100, 1e8, -222296.513201, 1.0619338925965e-3, -483491.635790, -2611.9512258879)]
    public void Properties_agree_with_an_independent_calculation(
        double temperature, double pressure, double gibbs, double volume, double enthalpy, double entropy)
    {
        // Calculated from the coefficients of the original with a separate script, for
        // docs/behaviour/06-humid-air.md, section 7. These are not the check values of the IAPWS release.
        IceState ice = IceState.At(temperature, pressure);

        AssertAreClose(gibbs, ice.MassGibbsEnergy, 1e-8);
        AssertAreClose(volume, ice.SpecificVolume, 1e-12);
        AssertAreClose(enthalpy, ice.MassEnthalpy, 1e-11);
        AssertAreClose(entropy, ice.MassEntropy, 1e-12);
    }

    [TestMethod]
    [DataRow(260, 1e5)]
    [DataRow(150, 5e7)]
    public void Volume_entropy_and_compressibility_are_derivatives_of_the_Gibbs_energy(double temperature, double pressure)
    {
        const double TemperatureStep = 0.01;
        const double PressureStep = 1e5;
        IceState ice = IceState.At(temperature, pressure);
        double PerPressure(Func<IceState, double> property) => (property(IceState.At(temperature, pressure + PressureStep))
            - property(IceState.At(temperature, pressure - PressureStep))) / (2 * PressureStep);
        double gibbsPerTemperature = (IceState.At(temperature + TemperatureStep, pressure).MassGibbsEnergy
            - IceState.At(temperature - TemperatureStep, pressure).MassGibbsEnergy) / (2 * TemperatureStep);

        AssertAreClose(-gibbsPerTemperature, ice.MassEntropy, 1e-7);
        AssertAreClose(PerPressure(state => state.MassGibbsEnergy), ice.SpecificVolume, 1e-8);
        AssertAreClose(
            -PerPressure(state => state.SpecificVolume) / ice.SpecificVolume, ice.IsothermalCompressibility, 1e-6);
        AssertAreClose(1 / ice.SpecificVolume, ice.MassDensity, 1e-15);
    }

    [TestMethod]
    [DataRow(200)]
    [DataRow(230)]
    [DataRow(250)]
    [DataRow(265)]
    [DataRow(273.16)]
    public void Ice_and_vapour_are_in_equilibrium_on_the_sublimation_curve(double temperature)
    {
        // The two come from different publications: the pressure from a correlation, the energies from equations of
        // state. Their difference changes its sign several times, so it is the error of the correlation.
        const double LargestRelativeErrorOfPressure = 1e-4;
        double pressure = IceState.SublimationPressureAt(temperature);
        PureFluidModel water = Fluid.LoadPure("Water", new PureFluidOptions { CheckLimits = false });
        PureFluidState vapour = water.StateAt(
            Property.Temperature, temperature, Property.Pressure, pressure, Phase.Gas);
        double gibbsOfVapour = vapour.MassEnthalpy - temperature * vapour.MassEntropy;

        // The Gibbs energy of the vapour changes with R·T·ln(p).
        double gibbsPerRelativePressure = water.Constant(Property.GasConstant) / water.MolarMass * temperature;
        Assert.AreEqual(
            IceState.At(temperature, pressure).MassGibbsEnergy, gibbsOfVapour,
            LargestRelativeErrorOfPressure * gibbsPerRelativePressure);
    }

    [TestMethod]
    [DataRow(230, 8.94735)]
    [DataRow(273.16, 611.657)]
    public void The_sublimation_pressure_agrees_with_its_release(double temperature, double expected)
    {
        // 230 K is the check value of IAPWS R14-08(2011) as remembered; the release was not at hand. The triple
        // point is part of the equation.
        AssertAreClose(expected, IceState.SublimationPressureAt(temperature), 1e-6);
    }

    /// <summary>The equation would give 4566 Pa at 300 K, but the vapour pressure of water is 3537 Pa there.</summary>
    [TestMethod]
    [DataRow(273.17)]
    [DataRow(300)]
    public void There_is_no_sublimation_pressure_above_the_triple_point(double temperature)
    {
        var error = Assert.ThrowsException<OutOfRangeException>(() => IceState.SublimationPressureAt(temperature));

        StringAssert.Contains(error.Message, "273.16 K");
    }

    [TestMethod]
    public void A_temperature_must_be_positive()
    {
        Assert.ThrowsException<OutOfRangeException>(() => IceState.At(0, 1e5));
        Assert.ThrowsException<OutOfRangeException>(() => IceState.At(double.NaN, 1e5));
        Assert.ThrowsException<OutOfRangeException>(() => IceState.At(250, double.NaN));
        Assert.ThrowsException<OutOfRangeException>(() => IceState.SublimationPressureAt(-1));
    }
}
