using CoolPropSharp.Cubics;
using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Cubics;

/// <summary>The constants of the fluids, and how users change them or add their own.</summary>
[TestClass]
public sealed class CubicFluidTests
{
    private const string Custom = """
        {"name": "MyFluid", "aliases": ["mine"], "CAS": "0-0-0", "Tc": 400, "Tc_units": "K", "pc": 4e6, "pc_units": "Pa",
         "acentric": 0.2, "molemass": 0.05, "molemass_units": "kg/mol"}
        """;

    [TestMethod]
    public void Every_fluid_of_the_original_is_there()
    {
        Assert.AreEqual(116, CubicFluid.All.Count);
        foreach (CubicFluid fluid in CubicFluid.All)
        {
            Assert.AreSame(fluid, CubicFluid.Find(fluid.Name));
        }
    }

    [TestMethod]
    [DataRow("propane")]
    [DataRow("n-Propane")]
    [DataRow("R290")]
    public void A_fluid_is_found_by_any_of_its_names(string name) =>
        Assert.AreEqual("74-98-6", CubicFluid.Find(name).CasNumber);

    [TestMethod]
    public void An_unknown_name_leads_to_a_suggestion()
    {
        var error = Assert.ThrowsException<UnknownFluidException>(() => CubicFluid.Find("Propan"));

        StringAssert.Contains(error.Message, "PROPANE");
    }

    [TestMethod]
    public void Every_fluid_boils_with_both_equations()
    {
        foreach (CubicFluid fluid in CubicFluid.All)
        {
            foreach (CubicEquation equation in Enum.GetValues<CubicEquation>())
            {
                CubicModel model = CubicModel.Create(equation, fluid);
                CubicState state = model.StateAt(
                    Property.Temperature, 0.7 * fluid.CriticalTemperature, Property.MolarQuality, 0);

                // This is the definition of the acentric factor, which both equations were made to reproduce.
                double acentric = -Math.Log10(state.Pressure / fluid.CriticalPressure) - 1;
                Assert.AreEqual(fluid.AcentricFactor, acentric, 0.06 + 0.1 * Math.Abs(fluid.AcentricFactor), fluid.Name);
            }
        }
    }

    [TestMethod]
    public void Users_can_add_a_fluid()
    {
        CubicFluidLibrary library = CubicFluidLibrary.Shipped.With(Custom);

        CubicFluid fluid = library.Find("mine");

        Assert.AreEqual(400, fluid.CriticalTemperature);
        Assert.ThrowsException<UnknownFluidException>(
            () => CubicFluidLibrary.Shipped.Find("mine"), "The fluids of the library stay as they are.");
    }

    [TestMethod]
    public void An_existing_fluid_is_replaced_only_on_request()
    {
        string changed = Custom.Replace("MyFluid", "PROPANE");

        Assert.ThrowsException<InvalidFluidDataException>(() => CubicFluidLibrary.Shipped.With(changed));
        CubicFluidLibrary library = CubicFluidLibrary.Shipped.With(changed, replaceExisting: true);

        Assert.AreEqual(400, library.Find("Propane").CriticalTemperature);
        Assert.AreEqual(CubicFluidLibrary.Shipped.Fluids.Length, library.Fluids.Length);
    }

    [TestMethod]
    public void Without_the_heat_capacity_of_the_ideal_gas_there_is_no_enthalpy_but_a_vapour_pressure()
    {
        CubicModel model = CubicModel.Create(CubicEquation.PengRobinson, CubicFluid.Read(Custom)[0]);

        CubicState state = model.StateAt(Property.Temperature, 300, Property.MolarQuality, 0);

        Assert.IsTrue(state.Pressure is > 1e5 and < 1e6);
        Close.AssertAreClose(state.Vapour!.FugacityOf(0), state.Liquid!.FugacityOf(0), 1e-10);
        Assert.IsTrue(state[Property.ResidualMolarEnthalpy] < 0);
        var error = Assert.ThrowsException<PropertyNotAvailableException>(() => state[Property.MolarEnthalpy]);
        StringAssert.Contains(error.Message, "ideal gas");
        Assert.ThrowsException<PropertyNotAvailableException>(
            () => model.StateAt(Property.Pressure, 1e5, Property.MassEntropy, 1000));
    }

    [TestMethod]
    public void A_text_that_is_not_a_fluid_is_refused()
    {
        Assert.ThrowsException<InvalidFluidDataException>(() => CubicFluid.Read("{\"name\": \"x\"}"));
        Assert.ThrowsException<InvalidFluidDataException>(() => CubicFluid.Read("no JSON"));
    }

    /// <summary>18 refrigerants have an empty alias in the file. It is not a name.</summary>
    [TestMethod]
    public void No_fluid_is_found_without_a_name()
    {
        Assert.IsTrue(CubicFluid.Find("R32").Aliases.Contains(""));
        Assert.ThrowsException<UnknownFluidException>(() => CubicFluid.Find(""));

        CubicFluidLibrary library = CubicFluidLibrary.Shipped.With(Custom.Replace("\"mine\"", "\"\""));

        Assert.AreEqual(400, library.Find("MyFluid").CriticalTemperature);
    }

    /// <summary>
    /// An ideal gas without terms would have the heat capacity 9 J/(mol·K), less than that of single atoms, which is 5/2 R.
    /// </summary>
    [TestMethod]
    public void An_empty_ideal_gas_is_the_same_as_none()
    {
        CubicFluid fluid = CubicFluid.Read(Custom.Replace("\"acentric\"", "\"alpha0\": [], \"acentric\""))[0];

        CubicState state = CubicModel.Create(CubicEquation.PengRobinson, fluid)
            .StateAt(Property.Temperature, 300, Property.MolarQuality, 0);

        Assert.IsTrue(state.Pressure is > 1e5 and < 1e6);
        Assert.ThrowsException<PropertyNotAvailableException>(() => state[Property.MolarEnthalpy]);
        Assert.ThrowsException<PropertyNotAvailableException>(() => state[Property.MolarIsobaricHeatCapacity]);
    }

    /// <summary>In the original, a critical density of zero or less means that it is not known.</summary>
    [TestMethod]
    [DataRow("0")]
    [DataRow("-1")]
    public void An_unknown_critical_density_is_the_same_as_none(string unknown)
    {
        const string IdealGas = "\"alpha0\": [{\"type\": \"IdealGasHelmholtzLogTau\", \"a\": 3}]";
        CubicState StateOf(string idealGas) => CubicModel
            .Create(CubicEquation.PengRobinson, CubicFluid.Read(Custom.Replace("\"acentric\"", $"{idealGas}, \"acentric\""))[0])
            .StateAt(Property.Temperature, 300, Property.Pressure, 1e5);

        CubicState expected = StateOf(IdealGas);
        CubicState actual = StateOf($"{IdealGas}, \"rhomolarc\": {unknown}");

        Assert.AreEqual(expected[Property.MolarEnthalpy], actual[Property.MolarEnthalpy]);
        Assert.AreEqual(expected[Property.MolarEntropy], actual[Property.MolarEntropy]);
    }

    [TestMethod]
    public void Impossible_constants_are_refused()
    {
        CubicFluid propane = CubicFluid.Find("Propane");

        Assert.ThrowsException<ArgumentOutOfRangeException>(() => propane with { CriticalPressure = -1 });
        Assert.ThrowsException<ArgumentException>(() => CubicModel.Create(
            CubicEquation.PengRobinson, propane with { VolumeTranslation = 1e-3 }));
    }

    [TestMethod]
    public void Every_attraction_is_one_at_the_critical_temperature_and_has_the_right_formula_elsewhere()
    {
        const double Slope = 0.7;
        const double Reduced = 0.6;
        double d = 1 - Math.Sqrt(Reduced);
        (CubicAttraction Attraction, double Expected)[] cases =
        [
            (new SoaveAttraction(), Math.Pow(1 + Slope * d, 2)),
            (new MathiasCopemanAttraction(0.7, -0.2, 0.3), Math.Pow(1 + 0.7 * d - 0.2 * d * d + 0.3 * d * d * d, 2)),
            (new TwuAttraction(0.4, 0.87, 1.9),
                Math.Pow(Reduced, 1.9 * (0.87 - 1)) * Math.Exp(0.4 * (1 - Math.Pow(Reduced, 0.87 * 1.9)))),
        ];
        foreach ((CubicAttraction attraction, double expected) in cases)
        {
            double AlphaAt(double reduced) =>
                Math.Pow(attraction.RootAt(PowerSeries.Constant(reduced), Slope).Value, 2);

            Assert.AreEqual(1, AlphaAt(1), 1e-15);
            Close.AssertAreClose(expected, AlphaAt(Reduced), 1e-14);
        }
    }
}
