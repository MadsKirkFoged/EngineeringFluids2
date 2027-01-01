using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;
using static CoolPropSharp.Tests.PureFluids.Symbols;

namespace CoolPropSharp.Tests.PureFluids;

/// <summary>
/// 01-B-8. The ideal-gas part of R245fa in CoolProp 8.1.0 is not that of its publication. The expected values are from R. Akasaka,
/// Y. Zhou and E. W. Lemmon, J. Phys. Chem. Ref. Data 44 (2015) 013104, table 7. Results of the original in the comments were
/// recorded from its DLL.
/// </summary>
[TestClass]
public class CorrectedR245faDefectTests
{
    private static readonly PureFluidModel s_fluid = Fluid.LoadPure("R245fa");

    /// <summary>
    /// Per mole. At 250 K and 11000 mol/m³ the original returns cv = 114.5589, cp = 162.0827 and w = 908.5629, and its enthalpy and
    /// entropy are 98.87 J/mol and 0.380 J/(mol·K) higher.
    /// </summary>
    [TestMethod]
    [DataRow(250, 11000, 7.454017e6, 23368.3, 118.254, 114.536, 162.060, 908.590)]
    [DataRow(250, 5, 0.01031829e6, 51979.2, 239.262, 94.9026, 103.569, 129.147)]
    [DataRow(400, 9000, 33.14725e6, 50930.8, 196.139, 144.117, 188.486, 593.178)]
    [DataRow(400, 500, 1.352988e6, 67906.7, 250.859, 138.842, 162.544, 135.712)]
    public void Defect_01_B_8_a_uniform_fluid_has_the_published_properties(
        double temperature, double density, double pressure, double h, double s, double cv, double cp, double speedOfSound)
    {
        PureFluidState state = s_fluid.StateAt(T, temperature, Rho, density);

        AssertAreClose(pressure, state.Pressure, 1e-6);
        AssertHasProperties(state, h, s, cv, cp, speedOfSound);
    }

    [TestMethod]
    [DataRow(250, 0, 10900.57, 22962.1, 119.346, 114.156, 163.322, 873.234)]
    [DataRow(250, 1, 8.011195, 51944.2, 235.275, 95.0838, 103.970, 128.702)]
    [DataRow(400, 0, 7151.800, 51559.1, 206.989, 147.755, 255.135, 235.471)]
    [DataRow(400, 1, 1068.455, 65274.9, 241.278, 148.819, 234.947, 106.449)]
    public void Defect_01_B_8_boiling_liquid_and_its_vapour_have_the_published_properties(
        double temperature, double quality, double density, double h, double s, double cv, double cp, double speedOfSound)
    {
        PureFluidState state = s_fluid.StateAt(T, temperature, Q, quality);

        AssertAreClose(density, state.MolarDensity, 1e-6);
        AssertHasProperties(state, h, s, cv, cp, speedOfSound);
    }

    /// <summary>
    /// The publication sets 200 kJ/kg and 1 kJ/(kg·K) for the boiling liquid at 0 °C, and gives the values of the ideal gas at
    /// 0.001 MPa that follow. The original returns 200741.67 J/kg and 1002.8503 J/(kg·K) for the liquid.
    /// </summary>
    [TestMethod]
    public void Defect_01_B_8_the_reference_state_is_that_of_the_publication()
    {
        PureFluidState liquid = s_fluid.StateAt(T, 273.15, Q, 0);
        PureFluidState gas = s_fluid.StateAt(T, 273.15, Rho, 1e-6, Phase.Gas);
        double gasConstant = s_fluid.Constant(Property.GasConstant);

        // The coefficients are printed with ten digits. That leaves 1e-5 J/kg.
        Assert.AreEqual(200_000, liquid.MassEnthalpy, 1e-4);
        Assert.AreEqual(1000, liquid.MassEntropy, 1e-6);
        Assert.AreEqual(54490.07, gas[Property.IdealGasMolarEnthalpy], 0.005);
        double densityAt1000Pa = 1000 / (gasConstant * 273.15);
        double entropyAt1000Pa = gas[Property.IdealGasMolarEntropy] - gasConstant * Math.Log(densityAt1000Pa / 1e-6);
        Assert.AreEqual(268.2193, entropyAt1000Pa, 5e-5);
    }

    /// <summary>The states in the data file were calculated again, in the way of tools/FluidFiles.</summary>
    [TestMethod]
    public void Defect_01_B_8_the_states_in_the_data_file_agree_with_the_equation()
    {
        JsonElement file = JsonDocument.Parse(Fluid.DataFileOf("R245fa")).RootElement;
        JsonProperty[] states =
        [
            .. file.GetProperty("STATES").EnumerateObject(),
            .. file.GetProperty("EOS")[0].GetProperty("STATES").EnumerateObject(),
        ];
        Assert.AreEqual(7, states.Length);
        PureFluidModel withoutLimits = Fluid.LoadPure("R245fa", new PureFluidOptions { CheckLimits = false });
        foreach (JsonProperty stored in states)
        {
            double Stored(string key) => stored.Value.GetProperty(key).GetDouble();
            PureFluidState state = withoutLimits.StateAt(T, Stored("T"), Rho, Stored("rhomolar"));

            AssertAreClose(Stored("hmolar"), state[Property.MolarEnthalpy], 1e-10, stored.Name);
            AssertAreClose(Stored("smolar"), state[Property.MolarEntropy], 1e-10, stored.Name);
        }
    }

    /// <summary>
    /// The tolerances are one unit of the sixth digit. Most values agree within half a unit, none differs by more than 0.7 units. The
    /// table gives cv of the vapour at 250 K with a seventh digit, in which it differs by 2.
    /// </summary>
    private static void AssertHasProperties(
        PureFluidState state, double h, double s, double cv, double cp, double speedOfSound)
    {
        Assert.AreEqual(h, state[Property.MolarEnthalpy], 0.1);
        Assert.AreEqual(s, state[Property.MolarEntropy], 0.001);
        Assert.AreEqual(cv, state[Property.MolarIsochoricHeatCapacity], 0.001);
        Assert.AreEqual(cp, state[Property.MolarIsobaricHeatCapacity], 0.001);
        Assert.AreEqual(speedOfSound, state.SpeedOfSound, 0.001);
    }
}
