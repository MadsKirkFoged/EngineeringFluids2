using CoolPropSharp.Data;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Transport;

/// <summary>Tests when an added model is used and when the one of CoolProp.</summary>
[TestClass]
public class ModelChoiceTests
{
    /// <summary>A model is found by the name of the fluid. The number shows that it is the same substance.</summary>
    [TestMethod]
    public void Every_entry_belongs_to_the_fluid_with_its_CAS_number()
    {
        foreach (string file in AddedModelsList.Files)
        {
            foreach (var entry in AddedModelsList.Entries(file))
            {
                FluidIdentity fluid = FluidLibrary.Shipped.Find(entry.Name).Identity;

                Assert.AreEqual(fluid.Name, entry.Name);
                Assert.AreEqual(fluid.CasNumber, entry.Value.GetProperty("cas").GetString(), entry.Name);
            }
        }
    }

    [TestMethod]
    [DataRow("n-Pentane", Property.Viscosity, "Huber-NISTIR-8209")]
    [DataRow("Isopentane", Property.Viscosity, "Huber-NISTIR-8209")]
    [DataRow("Cyclopentane", Property.Viscosity, "Huber-NISTIR-8209")]
    [DataRow("Propylene", Property.Viscosity, "Huber-NISTIR-8209")]
    [DataRow("R143a", Property.Viscosity, "Huber-NISTIR-8209")]
    [DataRow("R143a", Property.ThermalConductivity, "Huber-NISTIR-8209")]
    [DataRow("R236FA", Property.Viscosity, "Huber-NISTIR-8209")]
    [DataRow("R236FA", Property.ThermalConductivity, "Huber-NISTIR-8209")]
    [DataRow("R236EA", Property.Viscosity, "Huber-NISTIR-8209")]
    [DataRow("R236EA", Property.ThermalConductivity, "Huber-NISTIR-8209")]
    [DataRow("R218", Property.Viscosity, "Huber-NISTIR-8209")]
    [DataRow("R218", Property.ThermalConductivity, "Huber-NISTIR-8209")]
    [DataRow("RC318", Property.Viscosity, "Huber-NISTIR-8209")]
    [DataRow("RC318", Property.ThermalConductivity, "Huber-NISTIR-8209")]
    [DataRow("Ethanol", Property.Viscosity, "Sotiriadou-IJT-2023-ethanol")]
    [DataRow("Argon", Property.Viscosity, "Sotiriadou-IJT-2025-argon")]
    [DataRow("R134a", Property.Viscosity, "Velliadou-2022-R134a")]
    public void The_option_replaces_a_model_of_CoolProp(string name, Property property, string reference)
    {
        PureFluidModel usual = Fluid.LoadPure(name);
        PureFluidModel newer = Fluid.LoadPure(name, AddedModelsList.Newer);

        Assert.AreNotEqual(reference, ReferenceOf(usual, property));
        Assert.AreEqual(reference, ReferenceOf(newer, property));
        Assert.AreNotEqual(WarmLiquid(usual)[property], WarmLiquid(newer)[property]);
    }

    [TestMethod]
    [DataRow("MDM")]
    [DataRow("Acetone")]
    [DataRow("R1336mzz(Z)")]
    public void A_model_that_fills_a_gap_does_not_need_the_option(string name)
    {
        PureFluidState usual = WarmLiquid(Fluid.LoadPure(name));
        PureFluidState newer = WarmLiquid(Fluid.LoadPure(name, AddedModelsList.Newer));

        Assert.AreEqual(newer.Viscosity, usual.Viscosity);
        Assert.AreEqual(newer.ThermalConductivity, usual.ThermalConductivity);
    }

    [TestMethod]
    public void The_reference_fluid_keeps_the_model_that_the_coefficients_were_fitted_with()
    {
        PureFluidState usual = WarmLiquid(Fluid.LoadPure("R1243zf"));
        PureFluidState newer = WarmLiquid(Fluid.LoadPure("R1243zf", AddedModelsList.Newer));

        Assert.AreEqual(usual.Viscosity, newer.Viscosity);
    }

    /// <summary>
    /// NISTIR 8209 was calculated with a reducing density of 220.4781 kg/m³ for the conductivity of its reference fluid propane.
    /// The publication for propane says 220.3 kg/m³, and that is right for propane itself.
    /// </summary>
    [TestMethod]
    public void Propane_itself_is_the_same_with_and_without_the_option()
    {
        PureFluidState usual = WarmLiquid(Fluid.LoadPure("n-Propane"));
        PureFluidState newer = WarmLiquid(Fluid.LoadPure("n-Propane", AddedModelsList.Newer));

        Assert.AreEqual(usual.ThermalConductivity, newer.ThermalConductivity);
        Assert.AreEqual(usual.Viscosity, newer.Viscosity);
    }

    [TestMethod]
    [DataRow("n-Pentane", Property.Viscosity)]
    [DataRow("R134a", Property.Viscosity)]
    [DataRow("R143a", Property.ThermalConductivity)]
    public void A_fluid_that_the_user_replaces_keeps_its_own_models(string name, Property property)
    {
        FluidLibrary library = FluidLibrary.Shipped.With(Fluid.DataFileOf(name), replaceExisting: true);
        var own = new PureFluidModel(library.Find(name), AddedModelsList.Newer, library);

        Assert.AreEqual(WarmLiquid(Fluid.LoadPure(name))[property], WarmLiquid(own)[property]);
    }

    [TestMethod]
    public void A_fluid_that_the_user_replaces_without_a_viscosity_has_none()
    {
        FluidLibrary library = FluidLibrary.Shipped.With(Fluid.DataFileOf("MDM"), replaceExisting: true);
        var own = new PureFluidModel(library.Find("MDM"), AddedModelsList.Newer, library);

        Assert.ThrowsException<PropertyNotAvailableException>(() => WarmLiquid(own).Viscosity);
    }

    private static PureFluidState WarmLiquid(PureFluidModel fluid) => fluid.StateAt(
        Property.Temperature, 0.8 * fluid.Constant(Property.CriticalTemperature), Property.MolarQuality, 0);

    private static string? ReferenceOf(PureFluidModel fluid, Property property) => property == Property.Viscosity
        ? fluid.Description.References.Viscosity
        : fluid.Description.References.ThermalConductivity;
}
