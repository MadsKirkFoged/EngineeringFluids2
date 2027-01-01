using System.Globalization;
using CoolPropSharp.Incompressible;
using CoolPropSharp.Tests.PureFluids;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Incompressible;

/// <summary>Liquids that a user describes in a JSON text.</summary>
[TestClass]
public class LiquidReaderTests
{
    private const string LinearDensity = """{ "type": "polynomial", "coeffs": [[1000], [-0.5]] }""";
    private const string ConstantHeatCapacity = """{ "type": "polynomial", "coeffs": [[4000]] }""";

    [TestMethod]
    public void A_liquid_with_linear_density_has_the_properties_that_follow_by_hand()
    {
        IncompressibleState state = Read(Text()).CreateModel().At(350, 2e6);

        const double Density = 1000 - 0.5 * (350 - 300);
        const double VolumeSlope = 0.5 / (Density * Density);
        const double ReferenceDensity = 1000 - 0.5 * (293.15 - 300);
        const double ReferenceSlope = 0.5 / (ReferenceDensity * ReferenceDensity);
        Close.AssertAreClose(Density, state.MassDensity, 1e-14);
        Close.AssertAreClose(
            4000 * (350 - 293.15) + 2e6 * (1 / Density - 350 * VolumeSlope)
                - Liquids.Atmosphere * (1 / ReferenceDensity - 293.15 * ReferenceSlope),
            state.MassEnthalpy, 1e-13);
        Close.AssertAreClose(
            4000 * Math.Log(350 / 293.15) - 2e6 * VolumeSlope + Liquids.Atmosphere * ReferenceSlope,
            state.MassEntropy, 1e-13);
    }

    [TestMethod]
    [DataRow("""{ "type": "polynomial", "coeffs": [[2], [0.1]] }""", 2 + 0.1 * 50)]
    [DataRow("""{ "type": "exppolynomial", "coeffs": [[-7], [0.01]] }""", 0.0015034391929775724)] // exp(-6.5)
    [DataRow("""{ "type": "exponential", "coeffs": [500, -100, 9] }""", 0.0009118819655545162)] // exp(2 - 9)
    [DataRow("""{ "type": "logexponential", "coeffs": [-250, 1, 0] }""", 0.0101)] // 1/100 + 1/100²
    public void Every_kind_of_fit_gives_the_value_of_its_formula(string viscosity, double expected)
    {
        IncompressibleLiquid liquid = Read(Text(extra: $"\"viscosity\": {viscosity}"));

        Close.AssertAreClose(expected, liquid.CreateModel().At(350, 1e5).Viscosity, 1e-14);
    }

    /// <summary>The conductivity of MMG falls below zero where it is coldest and most concentrated.</summary>
    [TestMethod]
    public void A_viscosity_or_conductivity_that_is_not_positive_is_not_a_result()
    {
        IncompressibleState own = Read(Text(extra: "\"viscosity\": { \"type\": \"polynomial\", \"coeffs\": [[-1]] }"))
            .CreateModel().At(350, 1e5);
        IncompressibleLiquid mmg = IncompressibleLiquid.Find("MMG");
        IncompressibleState shipped = mmg.CreateModel(mmg.MaximumFraction).At(mmg.MinimumTemperature, 1e5);

        Assert.ThrowsException<PropertyNotAvailableException>(() => own.Viscosity);
        Assert.ThrowsException<PropertyNotAvailableException>(() => shipped.ThermalConductivity);
    }

    [TestMethod]
    public void A_solution_by_mole_can_be_described()
    {
        IncompressibleLiquid liquid = Read(Text(
            basis: "mole", density: """{ "type": "polynomial", "coeffs": [[1000, 200], [-0.5, 0]] }""",
            extra: "\"xbase\": 0.1, \"xmin\": 0.05, \"xmax\": 0.4"));

        Assert.AreEqual(CompositionBasis.Mole, liquid.Basis);
        Assert.AreEqual(1020, liquid.CreateModel(0.2).At(300, 1e5).MassDensity, 1e-11);
        var error = Assert.ThrowsException<OutOfRangeException>(() => liquid.CreateModel(0.5).At(300, 1e5));
        StringAssert.Contains(error.Message, "with 50 % by mole. The concentration must be between 5 % and 40 %");
    }

    /// <summary>The entropy must not lose digits when the reference state is far away from the data.</summary>
    [TestMethod]
    [DataRow(293.15)]
    [DataRow(20.0)]
    [DataRow(3000.0)]
    public void Entropy_is_exact_for_any_reference_temperature(double reference)
    {
        IncompressibleModel liquid = Read(Text(density: """{ "type": "polynomial", "coeffs": [[1000]] }"""))
            .CreateModel().WithReferenceState(reference, 1e5);

        Assert.AreEqual(4000 * Math.Log(350 / reference), liquid.At(350, 1e5).MassEntropy, 1e-8);
    }

    [TestMethod]
    public void A_liquid_that_is_always_frozen_has_no_states()
    {
        IncompressibleModel liquid = Read(Text(
            basis: "mass", extra: "\"T_freeze\": { \"type\": \"polynomial\", \"coeffs\": [[500]] }")).CreateModel(0.5);

        foreach (Property property in new[] { Property.Temperature, Property.MassEnthalpy, Property.MassDensity })
        {
            var error = Assert.ThrowsException<OutOfRangeException>(
                () => liquid.StateAt(property, 350, Property.Pressure, 1e5));
            StringAssert.Contains(error.Message, "freezes at 500");
        }
    }

    [TestMethod]
    public void A_constant_density_does_not_determine_a_temperature()
    {
        IncompressibleModel liquid = Read(Text(density: """{ "type": "polynomial", "coeffs": [[1000]] }"""))
            .CreateModel();

        Assert.AreEqual(1000, liquid.At(300, 1e5).MassDensity);
        foreach (double density in new[] { 900.0, 1000.0, 1100.0 })
        {
            Assert.ThrowsException<OutOfRangeException>(
                () => liquid.StateAt(Property.MassDensity, density, Property.Pressure, 1e5));
        }
    }

    [TestMethod]
    [DataRow("not json")]
    [DataRow("{}")]
    public void A_text_without_a_liquid_is_refused(string json) =>
        Assert.ThrowsException<InvalidFluidDataException>(() => IncompressibleLiquid.Read(json));

    [TestMethod]
    public void Mistakes_in_a_description_are_reported()
    {
        AssertIsRefused(Text(name: "A[B]"), "must not be empty or contain any of the characters");
        AssertIsRefused(Text(basis: "weight"), "\"xid\" must be");
        AssertIsRefused(Text(lowest: 500), "lower than \"Tmax\"");
        AssertIsRefused(Text(density: """{ "type": "notdefined", "coeffs": "null" }"""), "\"density\" is missing");
        AssertIsRefused(Text(density: """{ "type": "exppolynomial", "coeffs": [[1]] }"""), "cannot be used");
        AssertIsRefused(Text(density: """{ "type": "polynomial", "coeffs": [[1, 2]] }"""), "called pure");
        AssertIsRefused(Text(density: """{ "type": "polynomial", "coeffs": [[1, 2], [3]] }"""), "equal length");
        AssertIsRefused(
            Text(density: """{ "type": "polynomial", "coeffs": [[-1000], [-0.5]] }"""), "\"density\" is not positive at 250 K");
        AssertIsRefused(
            Text(density: """{ "type": "polynomial", "coeffs": [[10], [-0.5]] }"""), "\"density\" is not positive at 400 K");
        foreach (string property in new[] { "viscosity", "conductivity", "saturation_pressure", "T_freeze" })
        {
            AssertIsRefused(
                Text(extra: $$"""{{property}}": { "type": "polynomial", "coeffs": [[1, 2]] }""".Insert(0, "\"")), "called pure");
        }

        AssertIsRefused(
            Text(extra: "\"viscosity\": { \"type\": \"exponential\", \"coeffs\": [1, 2] }"), "three numbers");
        AssertIsRefused(
            Text(extra: "\"T_freeze\": { \"type\": \"polynomial\", \"coeffs\": [[250], [1]] }"), "not supported");
        AssertIsRefused(
            Text(extra: "\"density_cheb\": { \"type\": \"chebyshev\", \"Trange\": [280, 400], \"coeffs\": [[1000]] }"),
            "does not cover the range");
        AssertIsRefused(Text(basis: "mass", extra: "\"xmin\": 0.5, \"xmax\": 0.2"), "rising numbers");
        AssertIsRefused(
            Text(extra: "\"specific_heat_cheb\": { \"type\": \"chebyshev\", \"Trange\": [0, 400], \"coeffs\": [[4000]] }"),
            "two positive, rising temperatures");
    }

    /// <summary>
    /// "xmax" can be left out and is 1 then, as in the original. The fits of most solutions make no sense there.
    /// </summary>
    [TestMethod]
    public void A_solution_without_its_highest_concentration_can_be_used_where_its_fits_are_valid()
    {
        IncompressibleLiquid liquid = Read(Text(
            basis: "mass", density: """{ "type": "polynomial", "coeffs": [[1000, 200, -3000], [-0.5, 0, 0]] }"""));

        Assert.AreEqual(1020 - 30, liquid.CreateModel(0.1).At(300, 1e5).MassDensity, 1e-11);
        var error = Assert.ThrowsException<OutOfRangeException>(() => liquid.CreateModel(0.9));
        StringAssert.Contains(error.Message, "with 90 % by mass are not valid");
    }

    [TestMethod]
    public void All_solutions_of_the_library_can_be_used_at_every_concentration()
    {
        foreach (IncompressibleLiquid liquid in IncompressibleLiquid.All.Where(liquid => liquid.IsSolution))
        {
            foreach (bool preferChebyshev in new[] { false, true })
            {
                for (int i = 0; i <= 50; i++)
                {
                    double fraction = liquid.MinimumFraction + i / 50.0 * (liquid.MaximumFraction - liquid.MinimumFraction);
                    liquid.CreateModel(fraction, new IncompressibleOptions { PreferChebyshevFits = preferChebyshev });
                }
            }
        }
    }

    [TestMethod]
    public void A_liquid_without_a_basis_is_pure() =>
        Assert.IsFalse(Read(Text().Replace("\"xid\": \"pure\",", "")).IsSolution);

    [TestMethod]
    public void A_library_can_be_extended_without_changing_the_old_one()
    {
        LiquidLibrary extended = LiquidLibrary.Shipped.With($"[{Text(name: "Mine")}, {Text(name: "DowQ")}]");

        Assert.AreEqual("Mine", extended.Find("Mine").Name);
        Assert.AreEqual(250, extended.Find("DowQ").MinimumTemperature);
        Assert.AreEqual(238.15, LiquidLibrary.Shipped.Find("DowQ").MinimumTemperature);
        Assert.ThrowsException<UnknownFluidException>(() => LiquidLibrary.Shipped.Find("Mine"));
        Assert.AreEqual(128, extended.All.Count());
    }

    [TestMethod]
    public void A_solution_cannot_be_replaced_by_a_pure_liquid() =>
        Assert.ThrowsException<InvalidFluidDataException>(() => LiquidLibrary.Shipped.With(Text(name: "MEG")));

    private static IncompressibleLiquid Read(string json) => IncompressibleLiquid.Read(json).Single();

    private static void AssertIsRefused(string json, string partOfMessage)
    {
        var error = Assert.ThrowsException<InvalidFluidDataException>(() => IncompressibleLiquid.Read(json));
        StringAssert.Contains(error.Message, partOfMessage);
    }

    /// <summary>A pure liquid from 250 to 400 K with polynomials in (T - 300 K), unless something else is given.</summary>
    private static string Text(
        string name = "Test",
        string basis = "pure",
        double lowest = 250,
        string density = LinearDensity,
        string? extra = null) => string.Create(
        CultureInfo.InvariantCulture,
        $$"""
        {
            "name": "{{name}}", "description": "A liquid for tests", "reference": "none", "xid": "{{basis}}",
            "Tmin": {{lowest}}, "Tmax": 400, "Tbase": 300,
            "density": {{density}},
            "specific_heat": {{ConstantHeatCapacity}}{{(extra is null ? "" : ", " + extra)}}
        }
        """);
}
