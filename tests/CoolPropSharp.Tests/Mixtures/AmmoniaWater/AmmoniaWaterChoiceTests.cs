using CoolPropSharp.Api;
using CoolPropSharp.Data;
using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures.AmmoniaWater;

/// <summary>Checks when <see cref="AmmoniaWaterModel"/> is chosen, and with which zero of enthalpy and entropy.</summary>
[TestClass]
public sealed class AmmoniaWaterChoiceTests
{
    [TestMethod]
    [DataRow("Ammonia[0.3]&Water[0.7]")]
    [DataRow("Water[0.7]&Ammonia[0.3]")]
    [DataRow("HEOS::R717[0.3]&H2O[0.7]", DisplayName = "other names of the fluids")]
    [DataRow("Ammonia[0.3]&Water[0.7]&Argon[0]", DisplayName = "an absent component is left out")]
    public void A_fluid_string_chooses_the_special_equation(string fluid)
    {
        FluidModel model = Fluid.Load(fluid);

        Assert.IsInstanceOfType<AmmoniaWaterModel>(model);
        Assert.AreEqual(
            AmmoniaWaterModel.Create(0.3).StateAt(Property.Temperature, 300, Property.Pressure, 1e6).MassDensity,
            CoolProp.PropsSI("D", "T", 300, "P", 1e6, fluid),
            1e-9);
    }

    [TestMethod]
    [DataRow("Ammonia-SRK[0.3]&Water[0.7]", typeof(MultiFluidModel))]
    [DataRow("Ammonia[0.3]&Water-PengRobinson[0.7]", typeof(MultiFluidModel))]
    [DataRow("Ammonia[0.3]&Water[0.6]&Argon[0.1]", typeof(MultiFluidModel))]
    [DataRow("PR::Ammonia[0.3]&Water[0.7]", typeof(CubicModel))]
    [DataRow("Ammonia", typeof(PureFluidModel))]
    public void Other_equations_and_other_components_are_not_affected(string fluid, Type expected) =>
        Assert.AreEqual(expected, Fluid.Load(fluid).GetType());

    [TestMethod]
    public void The_general_equation_can_still_be_asked_for()
    {
        var composition = new Composition(0.3, 0.7);

        Assert.IsInstanceOfType<AmmoniaWaterModel>(Fluid.LoadMixture(["Ammonia", "Water"], composition));
        Assert.IsInstanceOfType<MultiFluidModel>(MultiFluidModel.Create(["Ammonia", "Water"], composition));
    }

    /// <summary>A fluid string leaves it out. But who builds a mixture from three names gets a model with three components.</summary>
    [TestMethod]
    public void An_absent_component_counts_in_LoadMixture() => Assert.IsInstanceOfType<MultiFluidModel>(
        Fluid.LoadMixture(["Ammonia", "Water", "Argon"], new Composition(0.3, 0.7, 0)));

    /// <summary>A user who replaces the data of a fluid wants to see these data in the result.</summary>
    [TestMethod]
    public void A_replaced_fluid_is_used()
    {
        string json = DataArchive.ReadText("fluids/Ammonia.json");
        FluidLibraries libraries = FluidLibraries.Shipped with
        {
            Fluids = FluidLibrary.Shipped.With(json, replaceExisting: true),
        };

        FluidModel model = new ModelFactory(Configuration.Default, libraries).Create("Ammonia[0.3]&Water[0.7]");

        Assert.IsInstanceOfType<MultiFluidModel>(model);
    }

    [TestMethod]
    public void The_reference_states_of_both_fluids_are_kept()
    {
        PureFluidModel ammonia = Fluid.LoadPure("Ammonia");
        PureFluidModel water = Fluid.LoadPure("Water");
        PureFluidModel changedAmmonia = ammonia.WithReferenceState(ReferenceState.Iir);
        PureFluidModel changedWater = water.WithReferenceState(ReferenceState.NormalBoilingPoint);
        FluidLibraries libraries = FluidLibraries.Shipped with
        {
            Fluids = FluidLibrary.Shipped.With(changedAmmonia.Data).With(changedWater.Data),
        };

        foreach (string fluid in (string[])["Ammonia[0.3]&Water[0.7]", "Water[0.7]&Ammonia[0.3]"])
        {
            FluidModel changed = new ModelFactory(Configuration.Default, libraries).Create(fluid);

            Assert.IsInstanceOfType<AmmoniaWaterModel>(changed);
            foreach (Property property in (Property[])
                [Property.MolarEnthalpy, Property.MolarEntropy, Property.MolarInternalEnergy, Property.MolarGibbsEnergy])
            {
                double expected = 0.3 * (At(changedAmmonia, property) - At(ammonia, property))
                    + 0.7 * (At(changedWater, property) - At(water, property));
                Close.AssertAreClose(expected, At(changed, property) - At(Fluid.Load(fluid), property), 1e-9);
            }
        }

        static double At(FluidModel model, Property property) =>
            model.StateAt(Property.Temperature, 450, Property.Pressure, 1e5)[property];
    }

    /// <summary>
    /// The publication sets the entropy and the internal energy of both liquids to zero at their triple points. The data files
    /// of the pure fluids do nearly the same.
    /// </summary>
    [TestMethod]
    [DataRow("Water", 0.0, 273.16)]
    [DataRow("Ammonia", 1.0, 195.495)]
    public void The_usual_zero_is_that_of_the_pure_fluids(string name, double ammonia, double triplePoint)
    {
        MixtureState liquid = AmmoniaWaterModel.Create(ammonia)
            .StateAt(Property.Temperature, triplePoint, Property.MolarQuality, 0);
        PureFluidState usual = Fluid.LoadPure(name).StateAt(Property.Temperature, triplePoint, Property.MolarQuality, 0);

        Assert.AreEqual(0, liquid[Property.MolarInternalEnergy], 0.2);
        Assert.AreEqual(0, liquid[Property.MolarEntropy], 1e-3);
        Assert.AreEqual(usual[Property.MolarEnthalpy], liquid[Property.MolarEnthalpy], 1);
        Assert.AreEqual(usual[Property.MolarEntropy], liquid[Property.MolarEntropy], 5e-3);
    }
}
