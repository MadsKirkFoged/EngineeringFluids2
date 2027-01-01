using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.DerivedProperties;

/// <summary>Properties of one phase that follow from the derivatives of the equation of state.</summary>
[TestClass]
public sealed class SinglePhasePropertyTests
{
    private const Property T = Property.Temperature;
    private const Property P = Property.Pressure;
    private const Property D = Property.MolarDensity;
    private const Property H = Property.MolarEnthalpy;
    private const Property S = Property.MolarEntropy;
    private const Property U = Property.MolarInternalEnergy;

    [TestMethod]
    public void Coefficients_are_the_derivatives_that_define_them() => ForEachState((name, model, state, numbers) =>
    {
        double density = state.MolarDensity;
        double isothermal = density * numbers.Derivative(P, D, T);
        double isentropic = isothermal * numbers.Derivative(H, T, P) / numbers.Derivative(U, T, D);
        if (model is not MixtureModel)
        {
            // The components of a mixture have slightly different gas constants, so its entropy is only consistent to about 5e-6.
            Close.AssertAreClose(density * numbers.Derivative(P, D, S), isentropic, 1e-7, name);
        }

        AssertClose(numbers.Derivative(T, P, H), Property.JouleThomsonCoefficient, 1 / state[Property.MolarIsobaricHeatCapacity] / density);
        AssertClose(numbers.Derivative(H, P, T), Property.MolarIsothermalThrottlingCoefficient, 1 / density);
        AssertClose(numbers.Derivative(H, T, P) / numbers.Derivative(U, T, D), Property.HeatCapacityRatio);
        AssertClose(isothermal, Property.IsothermalBulkModulus);
        AssertClose(isentropic, Property.IsentropicBulkModulus);
        AssertClose(1 / isentropic, Property.IsentropicCompressibility);
        AssertClose(-density * density * numbers.Derivative(U, D, T), Property.InternalPressure, state.Pressure);

        // The scale is the size of the terms whose difference the property is.
        void AssertClose(double expected, Property property, double scale = 0) => Assert.AreEqual(
            expected, state[property], 1e-6 * Math.Max(Math.Abs(expected), Math.Abs(scale)), $"{property} of {name}, {state}");
    });

    [TestMethod]
    public void Properties_that_belong_together_satisfy_their_identities() => ForEachState((name, _, state, _) =>
    {
        string what = $"{name}, {state}";
        double squareOfSpeed = state.SpeedOfSound * state.SpeedOfSound;

        Close.AssertAreClose(
            1 / state[Property.IsothermalCompressibility], state[Property.IsothermalBulkModulus], 1e-12, what);
        Close.AssertAreClose(state.MassDensity * squareOfSpeed, state[Property.IsentropicBulkModulus], 1e-12, what);
        Close.AssertAreClose(1 / state[Property.IsentropicBulkModulus], state[Property.IsentropicCompressibility], 1e-12, what);
        Close.AssertAreClose(
            state[Property.IsentropicBulkModulus] / state[Property.IsothermalBulkModulus], state.HeatCapacityRatio, 1e-11, what);
        Close.AssertAreClose(
            -state.JouleThomsonCoefficient * state[Property.MolarIsobaricHeatCapacity],
            state[Property.MolarIsothermalThrottlingCoefficient], 1e-11, what);
    });

    [TestMethod]
    public void The_ideal_gas_and_the_residual_part_add_up_to_the_fluid() => ForEachState((name, _, state, _) =>
    {
        double idealPressure = state.MolarDensity * GasConstantOf(state) * state.Temperature;
        AssertSum(state.Pressure, idealPressure, Property.ResidualPressure);
        foreach ((Property whole, Property ideal, Property residual) in s_parts)
        {
            AssertSum(state[whole], state[ideal], residual);
        }

        void AssertSum(double whole, double ideal, Property residual) => Assert.AreEqual(
            whole, ideal + state[residual], 1e-10 * (Math.Abs(ideal) + Math.Abs(state[residual])), $"{residual} of {name}, {state}");
    });

    [TestMethod]
    public void The_properties_of_the_ideal_gas_satisfy_their_identities() => ForEachState((name, model, state, _) =>
    {
        string what = $"{name}, {state}";
        double temperature = state.Temperature;
        double gasConstant = GasConstantOf(state);
        double isobaric = state[Property.IdealGasMolarIsobaricHeatCapacity];
        double isochoric = state[Property.IdealGasMolarIsochoricHeatCapacity];
        double entropy = temperature * state[Property.IdealGasMolarEntropy];
        double energy = state[Property.IdealGasMolarInternalEnergy];
        double enthalpy = state[Property.IdealGasMolarEnthalpy];
        double scale = Math.Abs(entropy) + Math.Abs(energy) + gasConstant * temperature;

        Close.AssertAreClose(isobaric - gasConstant, isochoric, 1e-12, what);
        Assert.AreEqual(energy - entropy, state[Property.IdealGasMolarHelmholtzEnergy], 1e-12 * scale, what);
        Assert.AreEqual(enthalpy - entropy, state[Property.IdealGasMolarGibbsEnergy], 1e-12 * scale, what);
        Close.AssertAreClose(
            Math.Sqrt(isobaric / isochoric * gasConstant * temperature / state.Model.MolarMass),
            state[Property.IdealGasSpeedOfSound], 1e-12, what);
        double step = 1e-3 * temperature;
        double EnergyAt(double t) =>
            model.StateAt(T, t, D, state.MolarDensity, Phase.Gas)[Property.IdealGasMolarInternalEnergy];
        double slope = (8 * (EnergyAt(temperature + step) - EnergyAt(temperature - step))
            - EnergyAt(temperature + 2 * step) + EnergyAt(temperature - 2 * step)) / (12 * step);
        Close.AssertAreClose(slope, isochoric, 1e-7, what);
    });

    /// <summary>
    /// The Joule-Thomson coefficient of a thin gas is (T·B' - B)/cp, which is not zero. All residual parts vanish. The published
    /// equation for carbon dioxide with water is left out: it has a term without the density, which does not vanish.
    /// </summary>
    [TestMethod]
    public void A_thin_gas_is_nearly_ideal()
    {
        foreach (string name in SamplePoints.Models.Split(';').Where(name => name != "CarbonDioxide[0.6]&Water[0.4]"))
        {
            FluidModel model = Fluid.Load(name);
            double temperature = 1.4 * SamplePoints.Of(name, 1).First().Temperature;
            FluidState state = model.StateAt(T, temperature, D, 1e-5, Phase.Gas);
            double gasConstant = GasConstantOf(state);
            double second = state[Property.SecondVirialCoefficient];
            double slope = state[Property.SecondVirialCoefficientTemperatureDerivative];

            Close.AssertAreClose(
                state[Property.IdealGasMolarIsobaricHeatCapacity] / state[Property.IdealGasMolarIsochoricHeatCapacity],
                state.HeatCapacityRatio, 1e-7, name);
            Close.AssertAreClose(state[Property.IdealGasSpeedOfSound], state.SpeedOfSound, 1e-7, name);
            Close.AssertAreClose(state.Pressure, state[Property.IsothermalBulkModulus], 1e-7, name);
            Close.AssertAreClose(
                (temperature * slope - second) / state[Property.IdealGasMolarIsobaricHeatCapacity],
                state.JouleThomsonCoefficient, 1e-5, name);
            Close.AssertAreClose(
                gasConstant * temperature * temperature * slope * 1e-10, state[Property.InternalPressure], 1e-5, name);
            foreach ((_, _, Property residual) in s_parts)
            {
                Assert.AreEqual(0, state[residual] / (gasConstant * temperature), 1e-6, $"{residual} of {name}");
            }
        }
    }

    [TestMethod]
    public void Values_per_kilogram_belong_to_the_molar_ones() => ForEachState((name, _, state, _) =>
    {
        foreach ((Property mass, Property molar) in s_massForms)
        {
            Close.AssertAreClose(state[molar] / state.Model.MolarMass, state[mass], 1e-13, $"{mass} of {name}");
        }
    });

    [TestMethod]
    [DataRow("Water", 300, 1e5)]
    [DataRow("Nitrogen", 200, 5e6)]
    [DataRow("Methane[0.9]&Ethane[0.1]", 250, 5e6)]
    [DataRow("Ammonia[0.5]&Water[0.5]", 320, 5e6)]
    [DataRow("IF97::Water", 500, 1e5)]
    [DataRow("INCOMP::MEG[0.3]", 300, 1e5)]
    public void Transport_properties_are_combined_with_density_and_heat_capacity(string name, double temperature, double pressure)
    {
        FluidState state = Fluid.Load(name).StateAt(T, temperature, P, pressure);

        Close.AssertAreClose(state.Viscosity / state.MassDensity, state.KinematicViscosity, 1e-13);
        Close.AssertAreClose(
            state.ThermalConductivity / state.MassDensity / state.MassIsobaricHeatCapacity, state.ThermalDiffusivity, 1e-13);
        Close.AssertAreClose(state.KinematicViscosity / state.ThermalDiffusivity, state[Property.PrandtlNumber], 1e-12);
    }

    [TestMethod]
    [DataRow("Water", 2e5)]
    [DataRow("R410A", 1e6)]
    [DataRow("Methane[0.7]&n-Butane[0.3]", 3e6)]
    [DataRow("SRK::Methane[0.7]&n-Butane[0.3]", 3e6)]
    [DataRow("PR::Propane", 5e5)]
    [DataRow("IF97::Water", 2e5)]
    public void Liquid_and_vapour_together_have_none_of_them(string name, double pressure)
    {
        FluidState state = Fluid.Load(name).StateAt(P, pressure, Property.MolarQuality, 0.4);
        Property[] refused =
        [
            Property.HeatCapacityRatio, Property.JouleThomsonCoefficient, Property.MolarIsothermalThrottlingCoefficient,
            Property.MassIsothermalThrottlingCoefficient, Property.IsentropicCompressibility, Property.IsothermalBulkModulus,
            Property.IsentropicBulkModulus, Property.InternalPressure, Property.KinematicViscosity, Property.ThermalDiffusivity,
            Property.ResidualMolarIsochoricHeatCapacity, Property.ResidualMassIsochoricHeatCapacity,
            Property.ResidualMolarIsobaricHeatCapacity, Property.ResidualMassIsobaricHeatCapacity,
        ];

        foreach (Property property in refused)
        {
            Assert.ThrowsException<PropertyNotAvailableException>(() => state[property], $"{property} of {name}");
        }
    }

    [TestMethod]
    [DataRow("Water", 2e5)]
    [DataRow("R410A", 1e6)]
    [DataRow("Methane[0.7]&n-Butane[0.3]", 3e6)]
    [DataRow("PR::Propane", 5e5)]
    public void Residual_energies_of_liquid_and_vapour_add_up(string name, double pressure)
    {
        FluidState state = Fluid.Load(name).StateAt(P, pressure, Property.MolarQuality, 0.4);
        foreach ((Property whole, Property ideal, Property residual) in s_parts.Where(part => part.Whole != Property.MolarIsobaricHeatCapacity
            && part.Whole != Property.MolarIsochoricHeatCapacity))
        {
            Assert.AreEqual(state[whole], state[ideal] + state[residual], 1e-8 * Math.Abs(state[ideal]) + 1e-8, $"{residual} of {name}");
        }

        Close.AssertAreClose(
            state.Pressure - state.MolarDensity * GasConstantOf(state) * state.Temperature, state[Property.ResidualPressure], 1e-12, name);
        foreach ((Property mass, Property molar) in s_massForms.Where(pair => pair.Molar.ToString().StartsWith("Residual", StringComparison.Ordinal)
            && !pair.Molar.ToString().EndsWith("Capacity", StringComparison.Ordinal)))
        {
            Close.AssertAreClose(state[molar] / state.Model.MolarMass, state[mass], 1e-12, $"{mass} of {name}");
        }
    }

    private static readonly (Property Whole, Property Ideal, Property Residual)[] s_parts =
    [
        (H, Property.IdealGasMolarEnthalpy, Property.ResidualMolarEnthalpy),
        (S, Property.IdealGasMolarEntropy, Property.ResidualMolarEntropy),
        (U, Property.IdealGasMolarInternalEnergy, Property.ResidualMolarInternalEnergy),
        (Property.MolarHelmholtzEnergy, Property.IdealGasMolarHelmholtzEnergy, Property.ResidualMolarHelmholtzEnergy),
        (Property.MolarGibbsEnergy, Property.IdealGasMolarGibbsEnergy, Property.ResidualMolarGibbsEnergy),
        (Property.MolarIsochoricHeatCapacity, Property.IdealGasMolarIsochoricHeatCapacity, Property.ResidualMolarIsochoricHeatCapacity),
        (Property.MolarIsobaricHeatCapacity, Property.IdealGasMolarIsobaricHeatCapacity, Property.ResidualMolarIsobaricHeatCapacity),
    ];

    private static readonly (Property Mass, Property Molar)[] s_massForms =
    [
        (Property.ResidualMassEnthalpy, Property.ResidualMolarEnthalpy),
        (Property.ResidualMassEntropy, Property.ResidualMolarEntropy),
        (Property.ResidualMassGibbsEnergy, Property.ResidualMolarGibbsEnergy),
        (Property.ResidualMassInternalEnergy, Property.ResidualMolarInternalEnergy),
        (Property.ResidualMassHelmholtzEnergy, Property.ResidualMolarHelmholtzEnergy),
        (Property.ResidualMassIsochoricHeatCapacity, Property.ResidualMolarIsochoricHeatCapacity),
        (Property.ResidualMassIsobaricHeatCapacity, Property.ResidualMolarIsobaricHeatCapacity),
        (Property.IdealGasMassIsochoricHeatCapacity, Property.IdealGasMolarIsochoricHeatCapacity),
        (Property.IdealGasMassHelmholtzEnergy, Property.IdealGasMolarHelmholtzEnergy),
        (Property.IdealGasMassGibbsEnergy, Property.IdealGasMolarGibbsEnergy),
        (Property.MassIsothermalThrottlingCoefficient, Property.MolarIsothermalThrottlingCoefficient),
    ];

    /// <summary>The gas constant that the equation itself uses.</summary>
    private static double GasConstantOf(FluidState state) =>
        state[Property.IdealGasMolarIsobaricHeatCapacity] - state[Property.IdealGasMolarIsochoricHeatCapacity];

    private static void ForEachState(Action<string, FluidModel, FluidState, NumericalState> check)
    {
        foreach (string name in SamplePoints.Models.Split(';'))
        {
            FluidModel model = Fluid.Load(name);
            foreach ((double temperature, double density) in SamplePoints.Of(name, count: 40))
            {
                check(
                    name,
                    model,
                    model.StateAt(T, temperature, D, density, Phase.Gas),
                    new NumericalState(model, temperature, density));
            }
        }
    }
}
