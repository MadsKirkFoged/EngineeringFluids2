using CoolPropSharp.Incompressible;
using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Incompressible;

/// <summary>A state that was found from its properties must have these properties.</summary>
[TestClass]
public class RoundTripTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Every_liquid_is_found_again_from_its_enthalpy_entropy_or_density(bool useOldFits)
    {
        foreach (IncompressibleState state in Liquids.AllStates(useOldFits))
        {
            foreach (Property property in
                new[] { Property.MassEnthalpy, Property.MassEntropy, Property.MassDensity })
            {
                AssertIsFoundAgain(state, property);
            }
        }
    }

    /// <summary>There rounding must not move the state out of the range.</summary>
    [TestMethod]
    public void States_at_the_freezing_point_and_at_the_highest_temperature_are_found_again()
    {
        const double HighPressure = 3e7; // No liquid boils here, so none is missed.
        foreach (IncompressibleModel model in Liquids.AllModels())
        {
            foreach (double temperature in
                new[] { Liquids.LowestTemperatureOf(model), model.Liquid.MaximumTemperature })
            {
                IncompressibleState state = model.At(temperature, HighPressure);
                AssertIsFoundAgain(state, Property.MassEnthalpy);
                AssertIsFoundAgain(state, Property.MassEntropy);
                AssertIsFoundAgain(state, Property.MassDensity);
            }
        }
    }

    [TestMethod]
    public void The_order_of_the_inputs_has_no_meaning()
    {
        IncompressibleModel brine = Liquids.Model("MEG", 0.4);

        IncompressibleState oneWay = brine.StateAt(Property.MassEnthalpy, 20_000, Property.Pressure, 1e6);
        IncompressibleState otherWay = brine.StateAt(Property.Pressure, 1e6, Property.MassEnthalpy, 20_000);

        Assert.AreEqual(oneWay.Temperature, otherWay.Temperature);
    }

    /// <summary>
    /// The densest water of this fit has 279 K, so two temperatures have the same density. In the warmer state the
    /// liquid expands when it is heated, as usual.
    /// </summary>
    [TestMethod]
    public void Of_two_states_with_the_same_density_the_one_that_expands_on_heating_is_returned()
    {
        IncompressibleModel water = Liquids.Model("MEG", 0);
        double density = water.At(274, 1e5).MassDensity;

        IncompressibleState found = water.StateAt(Property.MassDensity, density, Property.Pressure, 1e5);

        Close.AssertAreClose(density, found.MassDensity, 1e-14);
        Assert.IsTrue(found.Temperature > 274);
        Assert.IsTrue(found.PartialDerivative(Property.MassDensity, Property.Temperature, Property.Pressure) < 0);
    }

    /// <summary>
    /// Next to the temperature at which a dilute brine is densest its curve is strongly bent, so the last step of the search must be
    /// very small.
    /// </summary>
    [TestMethod]
    public void The_temperature_is_exact_close_to_that_of_the_highest_density()
    {
        const double Temperature = 262.99735999336446;
        IncompressibleModel brine = Liquids.Model("VCA", 0.147);
        double density = brine.At(Temperature, 5e6).MassDensity;

        double found = brine.StateAt(Property.MassDensity, density, Property.Pressure, 5e6).Temperature;

        Assert.AreEqual(Temperature, found, 1e-10); // The last digit of the density is worth 2e-11 K.
    }

    [TestMethod]
    public void A_search_uses_the_same_enthalpy_and_entropy_as_the_state()
    {
        foreach (IncompressibleState state in Liquids.AllStates())
        {
            CaloricCurves curves = ((IncompressibleModel)state.Model).RequireEquations().Caloric;
            (double temperature, double pressure) = (state.Temperature, state.Pressure);

            Assert.AreEqual(
                curves.EnthalpyAt(temperature, pressure), curves.EnthalpyWithSlopeAt(temperature, pressure).Value);
            Assert.AreEqual(
                curves.EntropyAt(temperature, pressure), curves.EntropyWithSlopeAt(temperature, pressure).Value);
        }
    }

    private static void AssertIsFoundAgain(IncompressibleState state, Property property)
    {
        double value = state[property];
        IncompressibleState found = ((IncompressibleModel)state.Model)
            .StateAt(property, value, Property.Pressure, state.Pressure);

        Assert.AreEqual(value, found[property], AcceptedError(property, value), $"{property} of {state.Describe()}");

        // Two temperatures can only have the same value when the property changes in the unusual direction somewhere.
        bool isSame = Math.Abs(found.Temperature - state.Temperature) <= 1e-7;
        Assert.IsTrue(
            isSame || CurveBendsBack(state, property), $"{property} of {state.Describe()}: {found.Temperature}");
    }

    /// <summary>Enthalpy and entropy have an arbitrary zero, so their error is not relative to the value alone.</summary>
    private static double AcceptedError(Property property, double value) => property switch
    {
        Property.MassEnthalpy => 1e-12 * Math.Abs(value) + 1e-7,
        Property.MassEntropy => 1e-12 * Math.Abs(value) + 1e-9,
        _ => 1e-12 * value,
    };

    /// <summary>
    /// Whether the density rises with temperature, or enthalpy or entropy falls, somewhere in the range of the liquid.
    /// </summary>
    private static bool CurveBendsBack(IncompressibleState state, Property property)
    {
        const int Steps = 100;
        const double Nearby = 1e-3;
        var model = (IncompressibleModel)state.Model;
        double lowest = Liquids.LowestTemperatureOf(model);
        double highest = model.Liquid.MaximumTemperature - Nearby;
        double usualDirection = property == Property.MassDensity ? -1 : 1;
        IEnumerable<IncompressibleState> isobar =
            from step in Enumerable.Range(0, Steps + 1)
            let temperature = double.Lerp(lowest, highest, (double)step / Steps)
            where state.Pressure >= 1.01 * Liquids.BoilingPressure(model, temperature)
            select model.At(temperature, state.Pressure);

        // A difference, because the heat capacity is not the slope of the enthalpy at high pressure (07-A10.5).
        return isobar.Any(point =>
            usualDirection * (point.Neighbour(point.Temperature + Nearby)[property] - point[property]) < 0);
    }
}
