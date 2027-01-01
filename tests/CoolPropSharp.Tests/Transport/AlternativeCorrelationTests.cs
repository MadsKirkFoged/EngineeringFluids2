using System.Text.Json.Nodes;
using CoolPropSharp.Data;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.Transport;

/// <summary>
/// Some correlations are not used by the shipped fluids, because there are newer ones. A user can select them in the
/// data of an own fluid.
/// </summary>
[TestClass]
public class AlternativeCorrelationTests
{
    /// <summary>
    /// IAPWS R4-84(2007), the check values for computer programs. They are divided by the reference values 643.847 K,
    /// 358 kg/m³, 55.2651 µPa·s and 0.742128 mW/(m·K).
    /// </summary>
    [TestMethod]
    [DataRow(0.5, 3.07, 12.0604912273, 835.786416818)]
    [DataRow(0.9, 2.16, 1.6561616211, 627.777590127)]
    [DataRow(1.2, 0.8, 0.7651099154, 259.605241187)]
    public void Heavy_water_after_the_release_of_2007(
        double temperature, double density, double viscosity, double conductivity)
    {
        PureFluidModel fluid = ModifiedFluid("HeavyWater", transport =>
        {
            transport["viscosity"] = BuiltIn("HeavyWater");
            transport["conductivity"] = BuiltIn("HeavyWater");
        });

        PureFluidState state = fluid.StateAt(
            Property.Temperature, temperature * 643.847, Property.MassDensity, density * 358);

        AssertAreClose(viscosity * 55.2651e-6, state.Viscosity, 1e-5);
        AssertAreClose(conductivity * 0.742128e-3, state.ThermalConductivity, 1e-5);
    }

    /// <summary>
    /// Expected values recorded from the original DLL, version 8.1.0, after adding a fluid with the same change.
    /// </summary>
    [TestMethod]
    [DataRow(308, 500, 0.08267616765601218)]
    [DataRow(616.6666666666667, 1100, 0.19381272116621073)]
    public void Carbon_dioxide_with_the_dilute_gas_of_1990_and_the_enhancement_of_2006(
        double temperature, double density, double expected)
    {
        PureFluidModel fluid = ModifiedFluid("CarbonDioxide", transport =>
        {
            JsonNode conductivity = FirstModel(transport, "conductivity");
            conductivity["dilute"] = BuiltIn("CO2");
            conductivity["critical"] = BuiltIn("CarbonDioxideScalabrinJPCRD2006");
            transport["conductivity"] = conductivity;
        });

        PureFluidState state = fluid.StateAt(Property.Temperature, temperature, Property.MassDensity, density);

        AssertAreClose(expected, state.ThermalConductivity, 1e-12);
    }

    /// <summary>
    /// Expected value recorded from the original DLL, version 8.1.0, after adding a fluid with the same change. The
    /// original uses pi with ten digits here.
    /// </summary>
    [TestMethod]
    public void Ammonia_with_the_enhancement_of_1984()
    {
        PureFluidModel fluid = ModifiedFluid("Ammonia", transport =>
        {
            JsonNode conductivity = FirstModel(transport, "conductivity");
            conductivity["critical"] = BuiltIn("Ammonia");
            transport["conductivity"] = conductivity;
        });

        PureFluidState state = fluid.StateAt(
            Property.Temperature, 433.33333333333337, Property.MassDensity, 200.06666666666666);

        AssertAreClose(0.15553718703722358, state.ThermalConductivity, 2e-10);
    }

    [TestMethod]
    public void A_mistake_in_a_formula_names_the_fluid()
    {
        PureFluidModel fluid = ModifiedFluid("Methane", transport =>
        {
            JsonNode viscosity = FirstModel(transport, "viscosity");
            viscosity["dilute"]!["formula"] = "T*nonsense";
            transport["viscosity"] = viscosity;
        });

        var error = Assert.ThrowsException<InvalidFluidDataException>(
            () => fluid.StateAt(Property.Temperature, 300, Property.Pressure, 1e5).Viscosity);

        StringAssert.Contains(error.Message, "MyMethane");
        StringAssert.Contains(error.Message, "nonsense");
    }

    [TestMethod]
    public void An_unknown_built_in_correlation_is_an_error()
    {
        PureFluidModel fluid = ModifiedFluid("Water", transport => transport["viscosity"] = BuiltIn("Lemonade"));

        var error = Assert.ThrowsException<InvalidFluidDataException>(
            () => fluid.StateAt(Property.Temperature, 300, Property.Pressure, 1e5).Viscosity);

        StringAssert.Contains(error.Message, "Lemonade");
    }

    private static JsonObject BuiltIn(string name) => new() { ["BibTeX"] = "", ["hardcoded"] = name };

    /// <summary>A property can have a list of models, of which the first one is used.</summary>
    private static JsonNode FirstModel(JsonNode transport, string property) =>
        (transport[property] is JsonArray models ? models[0]! : transport[property]!).DeepClone();

    private static PureFluidModel ModifiedFluid(string original, Action<JsonNode> change)
    {
        JsonNode fluid = JsonNode.Parse(DataArchive.ReadText($"fluids/{original}.json"))!;
        string name = "My" + original;
        fluid["INFO"]!["NAME"] = name;
        fluid["INFO"]!["CAS"] = "0-0-0";
        fluid["INFO"]!["ALIASES"] = new JsonArray();
        change(fluid["TRANSPORT"]!);

        FluidLibrary library = FluidLibrary.Shipped.With(fluid.ToJsonString());
        return new PureFluidModel(library.Find(name), new PureFluidOptions(), library);
    }
}
