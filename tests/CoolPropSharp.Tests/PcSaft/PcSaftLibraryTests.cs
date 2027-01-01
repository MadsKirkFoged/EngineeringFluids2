using CoolPropSharp.PcSaft;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.PcSaft;

[TestClass]
public class PcSaftLibraryTests
{
    private const string OwnSubstance = """
        [{
          "name": "MY OIL", "CAS": "0000-00-1", "aliases": ["Oil 1"], "molemass": 0.25,
          "m": 6.5, "sigma": 3.9, "u": 250, "sigma_units": "Angstrom", "u_units": "K"
        }]
        """;

    [TestMethod]
    public void The_library_has_180_substances_that_are_found_by_name_and_number()
    {
        Assert.AreEqual(180, PcSaftComponent.All.Count);
        foreach (PcSaftComponent component in PcSaftComponent.All)
        {
            Assert.AreSame(component, PcSaftComponent.Find(component.Name));
            Assert.AreSame(component, PcSaftComponent.Find(component.CasNumber));
        }
    }

    [TestMethod]
    [DataRow("METHANE")]
    [DataRow("Methane")]
    [DataRow("74-82-8")]
    public void A_substance_is_found_in_any_case(string name) =>
        Assert.AreEqual("METHANE", PcSaftComponent.Find(name).Name);

    [TestMethod]
    public void An_unknown_name_leads_to_a_suggestion()
    {
        var error = Assert.ThrowsException<UnknownFluidException>(() => PcSaftComponent.Find("METHANOLL"));

        StringAssert.Contains(error.Message, "'METHANOL'");
    }

    [TestMethod]
    public void Every_substance_has_possible_parameters()
    {
        foreach (PcSaftComponent component in PcSaftComponent.All)
        {
            Assert.IsTrue(component.SegmentNumber is >= 0.9 and < 30, component.Name);
            Assert.IsTrue(component.DispersionEnergy >= 0, component.Name);
            Assert.IsTrue(component.MolarMass is > 0.001 and < 0.5, component.Name);
            Assert.IsTrue(component.IsWater || component.SegmentDiameter is > 1.5 and < 6, component.Name);
            Assert.IsTrue(component.Association is null or { Energy: > 0, Volume: > 0 }, component.Name);
        }
    }

    [TestMethod]
    public void Interactions_do_not_depend_on_the_order()
    {
        PcSaftModel mixture = PcSaftModel.Create(["METHANE", "N-BUTANE"], new Composition(0.5, 0.5));
        PcSaftModel reversed = PcSaftModel.Create(["N-BUTANE", "METHANE"], new Composition(0.5, 0.5));

        Assert.AreEqual(0.022, mixture.InteractionBetween(0, 1).Kij);
        Assert.AreEqual(mixture.InteractionBetween(0, 1), reversed.InteractionBetween(0, 1));
        Assert.AreEqual(mixture.InteractionBetween(0, 1), mixture.InteractionBetween(1, 0));
    }

    [TestMethod]
    public void An_own_interaction_can_be_given_in_both_orders_but_only_once_and_for_two_components()
    {
        PcSaftComponent[] components = [PcSaftComponent.Find("METHANE"), PcSaftComponent.Find("PROPANE")];
        var composition = new Composition(0.5, 0.5);
        var interaction = new PcSaftInteraction(0.02, 0);
        PcSaftModel Create(params (int, int)[] pairs) =>
            PcSaftModel.Create(components, composition, pairs.ToDictionary(pair => pair, _ => interaction));
        double PressureOf(PcSaftModel model) =>
            model.StateAt(Property.Temperature, 300, Property.MolarDensity, 2000, Phase.Gas).Pressure;

        Assert.AreEqual(PressureOf(Create((0, 1))), PressureOf(Create((1, 0))));
        Assert.ThrowsException<ArgumentException>(() => Create((0, 1), (1, 0)));
        Assert.ThrowsException<ArgumentException>(() => Create((0, 1), (1, 1)));
        Assert.ThrowsException<ArgumentException>(() => Create((0, 1), (0, 2)));
    }

    [TestMethod]
    public void An_interaction_can_depend_on_temperature()
    {
        PcSaftModel mixture = PcSaftModel.Create(["Na+", "WATER", "Cl-"], new Composition(0.01, 0.98, 0.01));

        Assert.AreEqual(new PcSaftInteraction(2.37999, -0.007981), mixture.InteractionBetween(0, 1));
    }

    [TestMethod]
    public void A_mixture_without_known_interaction_is_refused()
    {
        var error = Assert.ThrowsException<UnknownFluidException>(
            () => PcSaftModel.Create(["PROPANE", "WATER"], new Composition(0.5, 0.5)));

        StringAssert.Contains(error.Message, "'PROPANE' with 'WATER'");
    }

    [TestMethod]
    public void Substances_can_be_added()
    {
        PcSaftLibrary extended = PcSaftLibrary.Shipped.With(OwnSubstance);

        Assert.AreEqual(181, extended.Components.Length);
        Assert.AreEqual(6.5, extended.Find("oil 1").SegmentNumber);
        Assert.IsNull(extended.Find("MY OIL").Association);
        Assert.ThrowsException<UnknownFluidException>(() => PcSaftLibrary.Shipped.Find("MY OIL"));
    }

    [TestMethod]
    public void An_existing_substance_is_only_replaced_when_that_is_wanted()
    {
        PcSaftLibrary extended = PcSaftLibrary.Shipped.With(OwnSubstance);
        string changed = OwnSubstance.Replace("0000-00-1", "0000-00-2").Replace("6.5", "7");

        Assert.ThrowsException<InvalidFluidDataException>(() => extended.With(changed));
        PcSaftLibrary replaced = extended.With(changed, replaceExisting: true);

        Assert.AreEqual(181, replaced.Components.Length);
        Assert.AreEqual(7, replaced.Find("MY OIL").SegmentNumber);
        Assert.ThrowsException<UnknownFluidException>(() => replaced.Find("0000-00-1"));
    }

    [TestMethod]
    public void One_substance_cannot_replace_two()
    {
        // The name of one with the number of another is probably a mistake.
        string confused = OwnSubstance.Replace("MY OIL", "METHANE").Replace("0000-00-1", "74-84-0");

        Assert.ThrowsException<InvalidFluidDataException>(
            () => PcSaftLibrary.Shipped.With(confused, replaceExisting: true));
    }

    [TestMethod]
    public void An_unknown_association_scheme_is_refused()
    {
        string wrong = OwnSubstance.Replace("\"m\"", "\"uAB\": 2000, \"volA\": 0.01, \"assocScheme\": [\"7X\"], \"m\"");

        var error = Assert.ThrowsException<InvalidFluidDataException>(() => PcSaftLibrary.Shipped.With(wrong));

        StringAssert.Contains(error.Message, "7X");
    }

    /// <remarks>Each of them was accepted, and led to a wrong density or to an error that did not tell the cause.</remarks>
    [TestMethod]
    [DataRow("\"m\": 6.5", "\"m\": 0", "\"m\" must be positive")]
    [DataRow("\"m\": 6.5", "\"m\": -6.5", "\"m\" must be positive")]
    [DataRow("\"sigma\": 3.9,", "\"sigma\": 3.9e-10,", "\"sigma\" must be larger than 1")]
    [DataRow("\"sigma\": 3.9,", "\"sigma\": 0.39,", "\"sigma\" must be larger than 1")]
    [DataRow("\"sigma\": 3.9,", "\"sigma\": 390,", "not larger than 100")]
    [DataRow("\"u\": 250", "\"u\": 0", "\"u\" must be positive")]
    [DataRow("0.25,", "250,", "\"molemass\" must be larger than 0 and not larger than 6.5, but is 250")]
    [DataRow("0.25,", "0,", "\"molemass\"")]
    [DataRow("\"u\"", "\"uAB\": -2000, \"volA\": 0.01, \"assocScheme\": [\"2B\"], \"u\"", "\"uAB\" must be positive")]
    [DataRow("\"u\"", "\"uAB\": 2000, \"volA\": 0, \"assocScheme\": [\"2B\"], \"u\"", "\"volA\" must be positive")]
    [DataRow("\"u\"", "\"dipm\": 1.5, \"dipnum\": -1, \"u\"", "\"dipnum\" must be positive")]
    public void Impossible_parameters_and_wrong_units_are_refused(string right, string wrong, string partOfMessage)
    {
        var error = Assert.ThrowsException<InvalidFluidDataException>(
            () => PcSaftLibrary.Shipped.With(OwnSubstance.Replace(right, wrong)));

        StringAssert.Contains(error.Message, partOfMessage);
    }

    /// <summary>The original has zero for everything that a file does not mention, so a file can also say it.</summary>
    [TestMethod]
    [DataRow("\"dipm\": 0, \"dipnum\": 0")]
    [DataRow("\"dipm\": 0, \"dipnum\": 1")]
    [DataRow("\"uAB\": 0, \"volA\": 0, \"assocScheme\": [], \"charge\": 0")]
    [DataRow("\"uAB\": 0, \"volA\": 0")]
    public void A_zero_means_that_an_effect_does_not_exist(string zeros)
    {
        double DensityOf(string json) => PcSaftModel
            .Create([PcSaftLibrary.Shipped.With(json).Find("MY OIL")], new Composition(1))
            .StateAt(Property.Temperature, 300, Property.Pressure, 1e5).MolarDensity;

        Assert.AreEqual(DensityOf(OwnSubstance), DensityOf(OwnSubstance.Replace("\"m\"", $"{zeros}, \"m\"")));
    }

    [TestMethod]
    public void An_ion_can_do_without_dispersion()
    {
        string json = OwnSubstance.Replace("\"u\": 250", "\"u\": 0, \"charge\": 1");
        PcSaftComponent ion = PcSaftLibrary.Shipped.With(json).Find("MY OIL") with { SegmentNumber = 1, SegmentDiameter = 2.8 };

        PcSaftModel solution = PcSaftModel.Create(
            [ion, PcSaftComponent.Find("WATER"), PcSaftComponent.Find("Cl-")],
            new Composition(0.01, 0.98, 0.01),
            new Dictionary<(int, int), PcSaftInteraction> { [(0, 1)] = new(0), [(0, 2)] = new(0) });

        Assert.IsTrue(solution.StateAt(Property.Temperature, 298.15, Property.Pressure, 1e5).MolarDensity is > 4e4 and < 7e4);
    }

    /// <summary>A polymer has thousands of segments, and its molar mass is thousands of times that of a small molecule.</summary>
    [TestMethod]
    public void A_polymer_can_be_added()
    {
        // The parameters of n-eicosane, but for a chain of 100 kg/mol.
        PcSaftComponent small = PcSaftComponent.Find("N-EICOSANE");
        double segments = small.SegmentNumber * 100 / small.MolarMass;
        string json = FormattableString.Invariant($$"""
            { "name": "POLYMER", "CAS": "0000-00-3", "aliases": [], "molemass": 100, "m": {{segments}},
              "sigma": {{small.SegmentDiameter}}, "u": {{small.DispersionEnergy}} }
            """);

        PcSaftModel polymer = PcSaftModel.Create([PcSaftLibrary.Shipped.With(json).Find("POLYMER")], new Composition(1));
        double massDensity = polymer.StateAt(Property.Temperature, 450, Property.Pressure, 1e7, Phase.Liquid).MassDensity;

        double ofSmall = PcSaftModel.Create([small], new Composition(1))
            .StateAt(Property.Temperature, 450, Property.Pressure, 1e7, Phase.Liquid).MassDensity;
        Assert.IsTrue(massDensity > ofSmall && massDensity < 1.2 * ofSmall, $"{massDensity} and {ofSmall} kg/m³");
    }

    /// <summary>No limit finds all wrong numbers, but a calculation with them must end in an understandable way.</summary>
    [TestMethod]
    public void Parameters_that_give_no_pressure_lead_to_an_error_of_this_library()
    {
        PcSaftComponent wrong = PcSaftComponent.Find("N-BUTANE") with { SegmentNumber = 1e300 };
        PcSaftModel pure = PcSaftModel.Create([wrong], new Composition(1));
        PcSaftModel mixture = PcSaftModel.Create([wrong, PcSaftComponent.Find("METHANE")], new Composition(0.5, 0.5));
        foreach (PcSaftModel model in new[] { pure, mixture })
        {
            foreach (Phase? phase in new Phase?[] { null, Phase.Gas, Phase.Liquid })
            {
                try
                {
                    double density = model.StateAt(Property.Temperature, 300, Property.Pressure, 1e5, phase).MolarDensity;
                    Assert.Fail($"{model} has a density of {density} mol/m³.");
                }
                catch (FluidPropertyException)
                {
                    // What is expected.
                }
            }
        }
    }

    [TestMethod]
    public void A_substance_with_impossible_parameters_has_no_model()
    {
        PcSaftComponent propane = PcSaftComponent.Find("PROPANE");
        PcSaftComponent[] impossible =
        [
            propane with { SegmentNumber = 0 },
            propane with { SegmentDiameter = double.NaN },
            propane with { DispersionEnergy = -200 },
            propane with { MolarMass = 0 },
        ];
        foreach (PcSaftComponent component in impossible)
        {
            var error = Assert.ThrowsException<ArgumentException>(
                () => PcSaftModel.Create([component], new Composition(1)));
            StringAssert.Contains(error.Message, "must be positive");
        }

        PcSaftComponent[] strange =
        [
            propane with { DipoleMoment = -1, DipoleNumber = 1 },
            propane with { DipoleMoment = 1, DipoleNumber = double.NaN },
            propane with { Association = new PcSaftAssociation(2000, -0.03, "2B") },
            propane with { Charge = double.NaN },
        ];
        foreach (PcSaftComponent component in strange)
        {
            var error = Assert.ThrowsException<ArgumentException>(
                () => PcSaftModel.Create([component], new Composition(1)));
            StringAssert.Contains(error.Message, "not negative");
        }
    }

    [TestMethod]
    public void A_text_cannot_contain_the_same_substance_twice()
    {
        string twice = $"[{OwnSubstance.Trim('[', ']')}, {OwnSubstance.Trim('[', ']').Replace("6.5", "7")}]";

        Assert.ThrowsException<InvalidFluidDataException>(() => PcSaftLibrary.Shipped.With(twice));
        PcSaftLibrary replaced = PcSaftLibrary.Shipped.With(twice, replaceExisting: true);

        Assert.AreEqual(181, replaced.Components.Length);
        Assert.AreEqual(7, replaced.Find("MY OIL").SegmentNumber);
    }

    [TestMethod]
    public void The_same_substance_twice_is_refused() => Assert.ThrowsException<UnknownFluidException>(
        () => PcSaftModel.Create(["METHANE", "74-82-8"], new Composition(0.5, 0.5)));

    [TestMethod]
    public void Ions_need_water() => Assert.ThrowsException<UnknownFluidException>(
        () => PcSaftModel.Create(["Na+", "Cl-"], new Composition(0.5, 0.5)));
}
