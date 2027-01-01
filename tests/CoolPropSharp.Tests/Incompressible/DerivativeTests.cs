using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Incompressible;

/// <summary>Partial derivatives, compared with differences between neighbouring states.</summary>
[TestClass]
public class DerivativeTests
{
    private static readonly Property[] s_properties =
    [
        Property.Temperature, Property.Pressure, Property.MassDensity, Property.MassEnthalpy, Property.MassEntropy,
    ];

    [TestMethod]
    [DataRow("MEG", 0.4, 300.0, 1e6)]
    [DataRow("DowQ", 1.0, 420.0, 3e7)]
    [DataRow("LiBr", 0.5, 330.0, 1e6)]
    [DataRow("LBE", 1.0, 700.0, 5e6)]
    [DataRow("AEG", 0.3, 290.0, 8e7)]
    public void All_derivatives_at_constant_temperature_enthalpy_or_entropy_are_right(
        string name, double fraction, double temperature, double pressure)
    {
        IncompressibleState state = Liquids.Model(name, fraction).At(temperature, pressure);

        foreach (Property constant in new[] { Property.Temperature, Property.MassEnthalpy, Property.MassEntropy })
        {
            // Only the pressure is varied. All other properties follow along the line where one stays constant.
            const double Step = 2e5;
            IncompressibleState below = AtOtherPressure(state, constant, pressure - Step);
            IncompressibleState above = AtOtherPressure(state, constant, pressure + Step);

            foreach ((Property of, Property withRespectTo) in Pairs(constant))
            {
                double expected = (above[of] - below[of]) / (above[withRespectTo] - below[withRespectTo]);
                double actual = state.PartialDerivative(of, withRespectTo, constant);

                Close.AssertAreClose(expected, actual, 1e-6, $"d{of}/d{withRespectTo} at constant {constant}");
            }
        }
    }

    [TestMethod]
    public void At_constant_pressure_enthalpy_and_entropy_change_according_to_the_heat_capacity()
    {
        IncompressibleState state = Liquids.Model("MEG", 0.4).At(300, 1e6);
        double heatCapacity = state.MassIsobaricHeatCapacity;
        double AtConstantPressure(Property of, Property withRespectTo) =>
            state.PartialDerivative(of, withRespectTo, Property.Pressure);

        Close.AssertAreClose(heatCapacity, AtConstantPressure(Property.MassEnthalpy, Property.Temperature), 1e-15);
        Close.AssertAreClose(heatCapacity / 300, AtConstantPressure(Property.MassEntropy, Property.Temperature), 1e-15);
        Close.AssertAreClose(300, AtConstantPressure(Property.MassEnthalpy, Property.MassEntropy), 1e-15);

        // From the DLL of CoolProp 8.1.0.
        Close.AssertAreClose(
            -0.511260224939097, AtConstantPressure(Property.MassDensity, Property.Temperature), 1e-12);
    }

    /// <summary>The density depends on the temperature alone, so constant density means constant temperature.</summary>
    [TestMethod]
    public void At_constant_density_only_the_pressure_can_change()
    {
        IncompressibleState state = Liquids.Model("MEG", 0.4).At(300, 1e6);

        Assert.AreEqual(0, state.PartialDerivative(Property.Temperature, Property.Pressure, Property.MassDensity));
        Close.AssertAreClose(
            state.PartialDerivative(Property.MassEnthalpy, Property.Pressure, Property.Temperature),
            state.PartialDerivative(Property.MassEnthalpy, Property.Pressure, Property.MassDensity),
            1e-15);
        AssertIsRefused(state, Property.Pressure, Property.Temperature, Property.MassDensity);
    }

    [TestMethod]
    public void Derivatives_that_do_not_exist_are_refused()
    {
        IncompressibleState state = Liquids.Model("MEG", 0.4).At(300, 1e6);

        AssertIsRefused(state, Property.Pressure, Property.MassDensity, Property.Temperature);
        AssertIsRefused(state, Property.MassEnthalpy, Property.Pressure, Property.Pressure);
        AssertIsRefused(state, Property.MassEnthalpy, Property.MassEnthalpy, Property.Pressure);
        AssertIsRefused(state, Property.MassInternalEnergy, Property.Temperature, Property.Pressure);
        AssertIsRefused(state, Property.MolarEnthalpy, Property.Temperature, Property.Pressure);
    }

    /// <summary>At constant temperature the density does not change, so nothing can be divided by its change.</summary>
    private static IEnumerable<(Property Of, Property WithRespectTo)> Pairs(Property constant) =>
        from of in s_properties
        from withRespectTo in s_properties
        where of != withRespectTo && of != constant && withRespectTo != constant
        where !(constant == Property.Temperature && withRespectTo == Property.MassDensity)
        select (of, withRespectTo);

    private static IncompressibleState AtOtherPressure(IncompressibleState state, Property constant, double pressure) =>
        ((IncompressibleModel)state.Model).StateAt(constant, state[constant], Property.Pressure, pressure);

    private static void AssertIsRefused(FluidState state, Property of, Property withRespectTo, Property constant) =>
        Assert.ThrowsException<PropertyNotAvailableException>(
            () => state.PartialDerivative(of, withRespectTo, constant));
}
