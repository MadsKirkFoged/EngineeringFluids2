using System.Text.Json.Nodes;
using CoolPropSharp.Data;
using CoolPropSharp.Helmholtz;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.Transport;

/// <summary>Tests the models that predict transport properties from those of another fluid.</summary>
[TestClass]
public class CorrespondingStatesTests
{
    [TestMethod]
    [DataRow("R141b", "n-Propane", 300, 101_325)]
    [DataRow("R12", "R134a", 350, 5e6)]
    [DataRow("R14", "Nitrogen", 300, 1e6)]
    public void Conformal_states_have_the_same_reduced_properties(
        string fluid, string reference, double temperature, double pressure)
    {
        PureFluidModel referenceFluid = Fluid.LoadPure(reference);
        PureFluidState state = Fluid.LoadPure(fluid).StateAt(
            Property.Temperature, temperature, Property.Pressure, pressure);

        ConformalState conformal = state.FindConformalState(referenceFluid);

        HelmholtzDerivatives expected = Residual(state);
        HelmholtzDerivatives found = Residual(referenceFluid.StateAt(
            Property.Temperature, conformal.Temperature, Property.MolarDensity, conformal.MolarDensity));
        Assert.AreEqual(expected.Value, found.Value, 1e-9, "alphar");
        Assert.AreEqual(expected.Delta, found.Delta, 1e-9, "Z - 1");
    }

    [TestMethod]
    public void A_fluid_corresponds_to_itself()
    {
        PureFluidModel propane = Fluid.LoadPure("n-Propane");
        PureFluidState state = propane.StateAt(Property.Temperature, 300, Property.Pressure, 5e6);

        ConformalState conformal = state.FindConformalState(propane, new ConformalState(310, 11_000));

        AssertAreClose(300, conformal.Temperature, 1e-7);
        AssertAreClose(state.MolarDensity, conformal.MolarDensity, 1e-7);
    }

    /// <summary>
    /// Recorded from the original DLL, version 8.1.0: viscosity in Pa·s or conductivity in W/(m·K). The tolerance is
    /// that of the search for the conformal state.
    /// </summary>
    [TestMethod]
    [DataRow("R141b", 300, 101_325, Property.Viscosity, 0.0003990840022042553)]
    [DataRow("R141b", 400, 101_325, Property.Viscosity, 1.2447547540945909e-5)]
    [DataRow("R141b", 300, 101_325, Property.ThermalConductivity, 0.09036576817800333)]
    [DataRow("R14", 300, 1e6, Property.Viscosity, 1.785528287747906e-5)]
    [DataRow("R12", 120, 1e4, Property.Viscosity, 0.010427618236287642)]
    public void The_prediction_agrees_with_the_original(
        string fluid, double temperature, double pressure, Property property, double expected)
    {
        PureFluidState state = Fluid.LoadPure(fluid).StateAt(
            Property.Temperature, temperature, Property.Pressure, pressure);

        AssertAreClose(expected, state[property], 1e-9);
    }

    /// <summary>
    /// The value of the original was recorded from its DLL. Here the conductivity has molecular parameters of its own, see 04-16.4 in
    /// docs/DIFFERENCES.md. Without them nothing else is different.
    /// </summary>
    [TestMethod]
    public void Without_its_own_molecule_the_conductivity_of_R22_is_that_of_the_original()
    {
        JsonNode file = JsonNode.Parse(Fluid.DataFileOf("R22"))!;
        Assert.IsTrue(file["TRANSPORT"]!["conductivity"]!.AsObject().Remove("sigma_eta"));
        FluidLibrary library = FluidLibrary.Shipped.With(file.ToJsonString(), replaceExisting: true);

        PureFluidState state = new PureFluidModel(library.Find("R22"), PureFluidOptions.Default, library)
            .StateAt(Property.Temperature, 300, Property.Pressure, 1e6);

        AssertAreClose(0.012239974454308826, state.ThermalConductivity, 1e-9);
    }

    /// <summary>
    /// Residual entropy scaling. Recorded values from the tests of CoolProp 8.1.0: dilute gas, vapour, two compressed
    /// liquids.
    /// </summary>
    [TestMethod]
    [DataRow(250, 1e-10, 9.2922657253765002e-06)]
    [DataRow(350, 100, 1.314939784502e-05)]
    [DataRow(300, 10_000, 3.6854833102371e-04)]
    [DataRow(400, 8_000, 1.289196192878e-04)]
    public void The_viscosity_of_R1233zdE_follows_from_its_residual_entropy(
        double temperature, double density, double expected)
    {
        PureFluidState state = Fluid.LoadPure("R1233zd(E)").StateAt(
            Property.Temperature, temperature, Property.MolarDensity, density);

        AssertAreClose(expected, state.Viscosity, 1e-10);
    }

    /// <summary>
    /// Without the check, the models of the reference fluids were created until the stack was full, which ends a program.
    /// </summary>
    [TestMethod]
    [DataRow("R143a", "R143a")]
    [DataRow("R143a", "R236FA")]
    public void Fluids_that_name_each_other_as_reference_are_refused(string first, string second)
    {
        FluidLibrary library = FluidLibrary.Shipped
            .With(WithReference(first, second), replaceExisting: true)
            .With(WithReference(second, first), replaceExisting: true);
        PureFluidState state = new PureFluidModel(library.Find(first), PureFluidOptions.Default, library)
            .StateAt(Property.Temperature, 300, Property.Pressure, 1e5);

        Assert.ThrowsException<InvalidFluidDataException>(() => state.Viscosity);
        Assert.ThrowsException<InvalidFluidDataException>(() => state.ThermalConductivity);
    }

    private static string WithReference(string fluid, string reference)
    {
        JsonNode file = JsonNode.Parse(Fluid.DataFileOf(fluid))!;
        foreach (string property in new[] { "viscosity", "conductivity" })
        {
            Assert.IsNotNull(file["TRANSPORT"]![property]!["reference_fluid"]);
            file["TRANSPORT"]![property]!["reference_fluid"] = reference;
        }

        return file.ToJsonString();
    }

    private static HelmholtzDerivatives Residual(PureFluidState state) =>
        ((PureFluidModel)state.Model).Equations.Equation.ResidualAt(state.Temperature, state.MolarDensity);
}
