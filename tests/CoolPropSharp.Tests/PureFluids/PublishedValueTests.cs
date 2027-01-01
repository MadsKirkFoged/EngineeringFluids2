using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.PureFluids;

/// <summary>Compares with values printed in publications and with values of the original CoolProp 8.1.0.</summary>
[TestClass]
public class PublishedValueTests
{
    /// <summary>Half a unit of the ninth digit, the last one that IAPWS gives.</summary>
    private const double PrintedDigits = 1e-8;

    /// <summary>
    /// IAPWS R6-95(2018), table 7. Pressure in MPa, energies in kJ/kg. Pressures of the liquid have fewer digits,
    /// because the given density limits them.
    /// </summary>
    [TestMethod]
    [DataRow(300, 0.9965560e3, 0.992418352e-1, 0.413018112e1, 0.150151914e4, 0.393062643)]
    [DataRow(300, 0.1005308e4, 0.200022515e2, 0.406798347e1, 0.153492501e4, 0.387405401)]
    [DataRow(300, 0.1188202e4, 0.700004704e3, 0.346135580e1, 0.244357992e4, 0.132609616)]
    [DataRow(500, 0.4350000, 0.999679423e-1, 0.150817541e1, 0.548314253e3, 0.794488271e1)]
    [DataRow(500, 0.4532000e1, 0.999938125, 0.166991025e1, 0.535739001e3, 0.682502725e1)]
    [DataRow(500, 0.8380250e3, 0.100003858e2, 0.322106219e1, 0.127128441e4, 0.256690919e1)]
    [DataRow(500, 0.1084564e4, 0.700000405e3, 0.307437693e1, 0.241200877e4, 0.203237509e1)]
    [DataRow(647, 0.3580000e3, 0.220384756e2, 0.618315728e1, 0.252145078e3, 0.432092307e1)]
    [DataRow(900, 0.2410000, 0.100062559, 0.175890657e1, 0.724027147e3, 0.916653194e1)]
    [DataRow(900, 0.5261500e2, 0.200000690e2, 0.193510526e1, 0.698445674e3, 0.659070225e1)]
    [DataRow(900, 0.8707690e3, 0.700000006e3, 0.266422350e1, 0.201933608e4, 0.417223802e1)]
    public void Water_has_the_properties_in_the_IAPWS_release(
        double temperature, double density, double pressure, double cv, double speedOfSound, double entropy)
    {
        PureFluidState water = Fluid.LoadPure("Water").StateAt(
            Property.Temperature, temperature, Property.MassDensity, density);

        AssertAreClose(pressure * 1e6, water.Pressure, PrintedDigits, "p");
        AssertAreClose(cv * 1e3, water.MassIsochoricHeatCapacity, PrintedDigits, "cv");
        AssertAreClose(speedOfSound, water.SpeedOfSound, PrintedDigits, "w");
        AssertAreClose(entropy * 1e3, water.MassEntropy, PrintedDigits, "s");
    }

    /// <summary>IAPWS R6-95(2018), table 8. Pressure in MPa, energies in kJ/kg.</summary>
    [TestMethod]
    [DataRow(
        275, 0.698451167e-3, 0.999887406e3, 0.550664919e-2,
        0.775972202e1, 0.250428995e4, 0.283094670e-1, 0.910660121e1)]
    [DataRow(
        450, 0.932203564, 0.890341250e3, 0.481200360e1,
        0.749161585e3, 0.277441078e4, 0.210865845e1, 0.660921221e1)]
    [DataRow(
        625, 0.169082693e2, 0.567090385e3, 0.118290280e3,
        0.168626976e4, 0.255071625e4, 0.380194683e1, 0.518506121e1)]
    public void Water_boils_as_the_IAPWS_release_says(
        double temperature,
        double pressure,
        double liquidDensity,
        double vapourDensity,
        double liquidEnthalpy,
        double vapourEnthalpy,
        double liquidEntropy,
        double vapourEntropy)
    {
        PureFluidModel water = Fluid.LoadPure("Water");
        PureFluidState liquid = water.StateAt(Property.Temperature, temperature, Property.MolarQuality, 0);
        PureFluidState vapour = water.StateAt(Property.Temperature, temperature, Property.MolarQuality, 1);

        AssertAreClose(pressure * 1e6, liquid.Pressure, PrintedDigits, "p");
        AssertAreClose(liquidDensity, liquid.MassDensity, PrintedDigits, "rho'");
        AssertAreClose(vapourDensity, vapour.MassDensity, PrintedDigits, "rho''");
        AssertAreClose(liquidEnthalpy * 1e3, liquid.MassEnthalpy, PrintedDigits, "h'");
        AssertAreClose(vapourEnthalpy * 1e3, vapour.MassEnthalpy, PrintedDigits, "h''");
        AssertAreClose(liquidEntropy * 1e3, liquid.MassEntropy, PrintedDigits, "s'");
        AssertAreClose(vapourEntropy * 1e3, vapour.MassEntropy, PrintedDigits, "s''");
    }

    /// <summary>Recorded from the original DLL, version 8.1.0: docs/behaviour/02-helmholtz-terms.md, 12.2.</summary>
    [TestMethod]
    [DataRow(
        "CarbonDioxide", 310, 8000, 8098334.159929327, 52.2124369778375,
        534.554371172459, 191.7442740582349, 16475.70201129108, 68.88137891140644)]
    [DataRow(
        "Ammonia", 420, 12000, 14003274.404955005, 56.09753391937415,
        494.3022066172861, 337.613573872038, 23248.0453795713, 72.38507787058299)]
    [DataRow(
        "Nitrogen", 300, 100, 249325.2325896375, 20.82900718857625,
        29.2390517804801, 353.38989275648345, 8708.473174404206, 184.14593383364365)]
    [DataRow(
        "Helium", 10, 5000, 371807.60160870943, 12.461305380712785,
        24.766306694376865, 181.76241272231886, 202.7733414958777, 28.830223265579303)]
    [DataRow(
        "R134a", 350, 1000, 2058714.91627969, 98.44941240318187,
        140.3105994520907, 134.61690701094616, 44923.291149911296, 176.5908848913715)]
    [DataRow(
        "n-Propane", 300, 100, 239868.66058753172, 66.22025800385839,
        76.04573204242847, 244.92902546197428, 27755.263772938455, 118.31491496977284)]
    public void Properties_agree_with_the_original(
        string fluid,
        double temperature,
        double density,
        double pressure,
        double cv,
        double cp,
        double speedOfSound,
        double enthalpy,
        double entropy)
    {
        PureFluidState state = Fluid.LoadPure(fluid).StateAt(
            Property.Temperature, temperature, Property.MolarDensity, density);

        const double Rounding = 1e-11;
        AssertAreClose(pressure, state.Pressure, Rounding, "p");
        AssertAreClose(cv, state[Property.MolarIsochoricHeatCapacity], Rounding, "cv");
        AssertAreClose(cp, state[Property.MolarIsobaricHeatCapacity], Rounding, "cp");
        AssertAreClose(speedOfSound, state.SpeedOfSound, Rounding, "w");
        AssertAreClose(enthalpy, state[Property.MolarEnthalpy], Rounding, "h");
        AssertAreClose(entropy, state[Property.MolarEntropy], Rounding, "s");
    }

    /// <summary>Recorded from the original DLL, version 8.1.0: docs/behaviour/03-pure-flash.md, 19.</summary>
    [TestMethod]
    public void Saturation_of_water_agrees_with_the_original()
    {
        PureFluidModel water = Fluid.LoadPure("Water");
        PureFluidState At(Property property, double value) => water.StateAt(property, value, Property.MolarQuality, 0);

        const double Rounding = 1e-12;
        AssertAreClose(101417.9966600156, At(Property.Temperature, 373.15).Pressure, Rounding);
        AssertAreClose(245769.3455657737, At(Property.Temperature, 400).Pressure, Rounding);
        AssertAreClose(52038.41760182553, At(Property.Temperature, 400).MolarDensity, Rounding);
        AssertAreClose(22038405.726921394, At(Property.Temperature, 647).Pressure, Rounding);
        AssertAreClose(373.12429584766636, At(Property.Pressure, 101_325).Temperature, Rounding);
        AssertAreClose(453.02800788167445, At(Property.Pressure, 1e6).Temperature, Rounding);
    }
}
