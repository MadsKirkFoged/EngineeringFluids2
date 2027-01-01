using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Helmholtz;
using CoolPropSharp.Mixtures.Interactions;
using CoolPropSharp.Mixtures.Transport;
using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures.Transport;

/// <summary>
/// Compares entropy scaling with the publications where more than the formulas counts: the equation of state, the viscosity of the
/// dilute gases, or the enhancement near the critical point. The authors have these from another program, so small differences remain.
/// </summary>
[TestClass]
public sealed class EntropyScalingConditionTests
{
    private const double UniversalGasConstant = 8.31446261815324;

    /// <summary>A pair without parameters is a thin gas here, so an estimate is enough.</summary>
    private static readonly MixtureOptions s_newer = new()
    {
        UseNewerTransportModels = true,
        EstimateForUnknownPairs = InteractionEstimate.Linear,
    };

    /// <summary>
    /// Mixtures of Table S7 for the viscosity at their printed pressure. The first five are close to the condition of the authors. The
    /// others have another density or entropy, because the parameters of the pair are different: those of acetone here are from
    /// I. H. Bell and E. W. Lemmon,
    /// J. Chem. Eng. Data 61 (2016) 3752, and GERG-2008 gives the same density of butane with methane as our general equation. The
    /// viscosity of a liquid changes by more than its density.
    /// </summary>
    [TestMethod]
    [DataRow("Acetone", "Water", 0.9920, 293.138, 0.101, 792.55, 331.13, 0.0005)]
    [DataRow("Argon", "Nitrogen", 0.7190, 298.136, 9.807, 149.53, 24.25, 0.0005)]
    [DataRow("CarbonDioxide", "MethylOleate", 0.9998, 313.15, 11.5, 703.24, 58.80, 0.001)]
    [DataRow("n-Decane", "Methane", 0.8680, 289.996, 3.565407, 718.07, 925.02, 0.0005)]
    [DataRow("Argon", "Helium", 0.7630, 298.136, 9.807, 122.72, 25.08, 0.001)]
    [DataRow("Acetone", "SulfurDioxide", 0.9513, 298.136, 0.101, 806.36, 324.00, 0.003)]
    [DataRow("Acetone", "Benzene", 0.0920, 298.136, 0.101, 868.07, 565.55, 0.004)]
    [DataRow("Acetone", "CycloHexane", 0.0910, 307.342, 0.101325, 762.77, 640.36, 0.010)]
    [DataRow("n-Butane", "Methane", 0.6060, 277.592, 8.37272, 506.19, 109.25, 0.012)]
    [DataRow("Acetone", "n-Heptane", 0.0795, 295.995, 0.1013, 683.81, 377.25, 0.016)]
    public void The_viscosity_from_the_pressure_is_close_to_the_published_one(
        string first,
        string second,
        double fraction,
        double temperature,
        double megapascal,
        double density,
        double printed,
        double tolerance)
    {
        MultiFluidModel model = MultiFluidModel.Create([first, second], new Composition(fraction, 1 - fraction), s_newer);
        if (second == "MethylOleate")
        {
            // The printed density belongs to the linear rule. With the fitted parameters it is higher, and the viscosity too.
            FluidLibrary library = FluidLibrary.Shipped;
            model = model.WithInteraction(
                0, 1, EstimatedInteraction.Of(library.Find(first), library.Find(second), InteractionEstimate.Linear));
        }

        MixtureState state = model.StateAt(Property.Temperature, temperature, Property.Pressure, megapascal * 1e6);

        Close.AssertAreClose(printed, state.Viscosity * 1e6, tolerance);
        if (tolerance <= 0.0005)
        {
            Close.AssertAreClose(density, state.MassDensity, 1e-3);
        }
    }

    [TestMethod]
    public void The_two_equations_for_natural_gas_agree_on_butane_with_methane()
    {
        // The authors print 506.19 kg/m³. See the test above.
        double DensityOf(string model) => ((MixtureModel)Fluid.Load($"{model}::n-Butane[0.606]&Methane[0.394]"))
            .StateAt(Property.Temperature, 277.592, Property.Pressure, 8.37272e6).MassDensity;

        Assert.AreEqual(510.2, DensityOf("HEOS"), 0.1);
        Assert.AreEqual(510.3, DensityOf("GERG2008"), 0.1);
    }

    /// <summary>
    /// The mixtures of Table S7 for the conductivity at their printed pressure. In the first two, the viscosities of the dilute gases
    /// decide, for which the authors use other correlations.
    /// </summary>
    [TestMethod]
    [DataRow("Argon", "Neon", 0.4, 393.97, 101, 0.03984, 0.004)]
    [DataRow("Deuterium", "Helium", 0.2965, 303.134, 101, 0.14785, 0.008)]
    [DataRow("CarbonDioxide", "Nitrogen", 0.335, 423.134, 101, 0.03136, 0.002)]
    [DataRow("CarbonDioxide", "Ethane", 0.5, 318.11, 1091.673, 0.02172, 0.007)]
    [DataRow("n-Butane", "Methane", 0.606, 377.567, 24131.7, 0.08121, 0.001)]
    [DataRow("Ethanol", "Water", 0.281115, 284.143, 101, 0.28867, 0.0005)]
    public void The_conductivity_from_the_pressure_is_close_to_the_published_one(
        string first, string second, double fraction, double temperature, double kilopascal, double printed, double tolerance)
    {
        MixtureState state = MultiFluidModel.Create([first, second], new Composition(fraction, 1 - fraction), s_newer)
            .StateAt(Property.Temperature, temperature, Property.Pressure, kilopascal * 1e3);

        Close.AssertAreClose(printed, state.ThermalConductivity, tolerance);
    }

    /// <summary>
    /// The two mixtures of Table S7 with hexadecane, which is not in the library, at the printed density and entropy. The share of the
    /// dilute gas is from other viscosities here too.
    /// </summary>
    [TestMethod]
    [DataRow("BENZENE+C16 78.112+226.441 0.970108 294.795 872.25 -52.287 0.13763")]
    [DataRow("C11+C16 156.308+226.441 0.812946 294.545 747.806 -95.556 0.13609")]
    public void The_conductivity_of_a_mixture_with_hexadecane_is_close_to_the_published_one(string row)
    {
        PublishedEntropyValue line = PublishedEntropyValue.Parse(row);

        (double value, _) = line.Calculate(unit: 1, (scaling, temperature, density, entropy) =>
            scaling.ConductivityWithoutEnhancementAt(temperature, density, entropy, line.Composition));

        Close.AssertAreClose(line.Expected, value, 3e-4);
    }

    /// <summary>
    /// The rest of Table S6 for fluids in the library: what the printed conductivity has more than the formula without an
    /// enhancement gives. The authors use the viscosity of the pure fluid for it. That of R143a in CoolProp is less exact.
    /// </summary>
    [TestMethod]
    [DataRow("Benzene", 535.511, 524.149, 0.00372, 0.01)]
    [DataRow("CarbonDioxide", 325.102, 119.842, 0.00094, 0.01)]
    [DataRow("Ethane", 307.632, 51.961, 0.00111, 0.05)]
    [DataRow("Ethanol", 474.11, 38.667, 0.00078, 0.01)]
    [DataRow("Ethylene", 371.425, 51.01, 0.00018, 0.01)]
    [DataRow("IsoButane", 504.861, 141.929, 0.00202, 0.01)]
    [DataRow("Methane", 198.651, 296.573, 0.00183, 0.01)]
    [DataRow("n-Propane", 375.9, 187.506, 0.02090, 0.04)]
    [DataRow("R143a", 473, 417.768, 0.00699, 0.08)]
    [DataRow("EthylBenzene", 464.611, 11.233, 0.00008, 0.01)]
    [DataRow("R161", 333.74, 7.183, 0.00005, 0.01)]
    public void The_enhancement_is_close_to_the_published_one(
        string name, double temperature, double density, double printed, double tolerance)
    {
        PureFluidModel fluid = Fluid.LoadPure(name);
        FluidData data = FluidLibrary.Shipped.Find(name);
        MixtureTransportState state = StateOf(data, temperature, density / data.EquationOfState.MolarMass);
        ImmutableArray<EntropyScalingFluid> components = [new(data)];

        double enhancement = MixtureCriticalEnhancement.ConductivityAt(
            state, components, at => fluid.Transport.Viscosity.At(fluid.Transport.StateAt(at.Temperature, at.Density)));

        // The printed values are differences of rounded numbers.
        Assert.AreEqual(printed, enhancement, tolerance * printed + 1.5e-5);
    }

    /// <summary>
    /// Outside the range of its polynomial, the conductivity of a dilute gas continues with the relation of Eucken. The upper fifth of
    /// each range shows how good that is.
    /// </summary>
    [TestMethod]
    public void The_conductivity_of_a_dilute_gas_continues_smoothly_outside_the_range()
    {
        foreach (string name in (string[])["Methane", "Nitrogen", "CarbonDioxide", "R134a", "Water", "n-Butane", "Xenon"])
        {
            var fluid = new EntropyScalingFluid(FluidLibrary.Shipped.Find(name));
            EntropyConductivityParameters range = fluid.Conductivity;
            foreach (double end in (double[])[range.LowestTemperature, range.HighestTemperature])
            {
                double inside = fluid.DiluteConductivityAt(end * (end == range.LowestTemperature ? 1.0001 : 0.9999));
                double outside = fluid.DiluteConductivityAt(end * (end == range.LowestTemperature ? 0.9999 : 1.0001));

                Close.AssertAreClose(inside, outside, 1e-3, name);
            }

            Assert.IsTrue(fluid.DiluteConductivityAt(0.5 * range.LowestTemperature) > 0, name);
            Assert.IsTrue(
                fluid.DiluteConductivityAt(1.5 * range.HighestTemperature)
                > fluid.DiluteConductivityAt(range.HighestTemperature),
                name);
        }
    }

    /// <summary>
    /// The closer the molecules are, the more viscous the fluid is. So a curve is wrong where it falls, except in thin gas, where its
    /// share is small.
    /// </summary>
    [TestMethod]
    public void The_curves_of_the_viscosity_rise_as_far_as_they_are_said_to_be_known()
    {
        const double EndOfThinGas = 1;
        const double Step = 0.01;
        int known = 0;
        foreach (string name in Fluid.Names)
        {
            if (ViscosityCurveOf(name) is not { } curve || double.IsInfinity(curve.HighestEntropy))
            {
                continue;
            }

            known++;
            for (double entropy = EndOfThinGas; entropy + Step < curve.HighestEntropy; entropy += Step)
            {
                Assert.IsTrue(curve.Polynomial.At(entropy + Step) > curve.Polynomial.At(entropy), $"{name} at {entropy}");
            }
        }

        Assert.IsTrue(known > 50, $"{known}");
    }
    /// <summary>
    /// The first curve is negative far beyond its measurements, the second one has no known end. A negative value has no meaning.
    /// </summary>
    [TestMethod]
    [DataRow("Hydrogen", 6.0, "Hydrogen")]
    [DataRow("Neon", 17.0, "negative")]
    public void A_negative_conductivity_is_refused(string name, double entropy, string reason)
    {
        var scaling = new EntropyScaling([new(FluidLibrary.Shipped.Find(name))]);

        var error = Assert.ThrowsException<OutOfRangeException>(
            () => scaling.ConductivityWithoutEnhancementAt(100, 50000, entropy, new Composition(1.0)));

        StringAssert.Contains(error.Message, reason);
    }

    /// <summary>Nothing may change when a fluid is called a mixture of two that are the same.</summary>
    [TestMethod]
    public void A_mixture_of_equal_components_is_the_component()
    {
        FluidData data = FluidLibrary.Shipped.Find("R32");
        var fluid = new EntropyScalingFluid(data);
        foreach (double density in (double[])[10, 5000, 18000])
        {
            MixtureTransportState alone = StateOf(data, 300, density);
            MixtureTransportState twice = alone with { Composition = new Composition(0.3, 0.7) };
            var one = new EntropyScaling([fluid]);
            var two = new EntropyScaling([fluid, fluid]);

            Close.AssertAreClose(one.ViscosityAt(alone), two.ViscosityAt(twice), 1e-12);
            Close.AssertAreClose(one.ConductivityAt(alone), two.ConductivityAt(twice), 1e-12);
        }
    }

    /// <summary>The curve of a fluid, or null if there is none.</summary>
    private static EntropyCurve? ViscosityCurveOf(string name)
    {
        try
        {
            return new EntropyScalingFluid(FluidLibrary.Shipped.Find(name)).Viscosity.Curve;
        }
        catch (PropertyNotAvailableException)
        {
            return null;
        }
    }
    private static MixtureTransportState StateOf(FluidData fluid, double temperature, double density)
    {
        EquationOfState equation = EquationOfState.Create(fluid.EquationOfState);
        HomogeneousState uniform = equation.At(temperature, density);
        Assert.AreEqual(UniversalGasConstant, equation.GasConstant, 1e-3);
        return new MixtureTransportState(equation, uniform, uniform.Pressure, new Composition(1.0));
    }
}
