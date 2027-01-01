using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.Transport;

/// <summary>
/// Compares the models that this library adds to those of CoolProp with the values printed in their publications. The tables
/// beside this file name them.
/// </summary>
[TestClass]
public class AddedTransportTests
{
    /// <summary>Accepted difference from NISTIR 8209 for a viscosity, unless there is a reason for more.</summary>
    private const double ViscosityTolerance = 0.001;

    /// <summary>The same for a thermal conductivity.</summary>
    private const double ConductivityTolerance = 0.002;

    /// <summary>Lines of the table of viscosities.</summary>
    public static IEnumerable<object[]> Viscosities => Lines("AddedViscosities.txt");

    /// <summary>Lines of the table of thermal conductivities.</summary>
    public static IEnumerable<object[]> Conductivities => Lines("AddedConductivities.txt");

    [TestMethod]
    [DynamicData(nameof(Viscosities))]
    public void The_viscosity_is_the_published_one(CheckValue line) => AssertAreClose(
        line.Expected, line.CreateState(AddedModelsList.Newer).Viscosity * 1e6, line.Tolerance, "viscosity in µPa·s");

    [TestMethod]
    [DynamicData(nameof(Conductivities))]
    public void The_thermal_conductivity_is_the_published_one(CheckValue line) => AssertAreClose(
        line.Expected,
        line.CreateState(AddedModelsList.Newer).ThermalConductivity * 1e3,
        line.Tolerance,
        "conductivity in mW/(m·K)");

    /// <summary>
    /// The method needs an equation of state, so it gives another value with another equation. For these fluids the report used one
    /// that was not published yet, and names it: that of siloxanes "for submission" in 2018, unpublished ones for vinyl chloride and
    /// R1243zf, and papers of conferences for R1123 and R1224yd(Z). CoolProp has the final equations.
    /// </summary>
    [TestMethod]
    [DataRow("MD3M", "Thol-FPE-2019-siloxanes")]
    [DataRow("MD4M", "Thol-FPE-2019-siloxanes")]
    [DataRow("D5", "Thol-FPE-2019-siloxanes")]
    [DataRow("VinylChloride", "Thol-IJT-2022-VinylChloride")]
    [DataRow("R1123", "Akasaka-IJR-2020-R1123")]
    [DataRow("R1243zf", "Akasaka-IJT-2025-R1243zf")]
    [DataRow("R1224YDZ", "Akasaka-IJT-2023-R1224ydZ")]
    public void A_fluid_with_a_wider_tolerance_has_a_later_equation_of_state(string name, string equation)
    {
        Assert.IsTrue(IsException(name));
        Assert.AreEqual(equation, Fluid.LoadPure(name).Description.References.EquationOfState);
    }

    [TestMethod]
    public void No_other_fluid_has_a_wider_tolerance()
    {
        string[] exceptions = [.. CheckValue.ReadTable("AddedViscosities.txt")
            .Concat(CheckValue.ReadTable("AddedConductivities.txt"))
            .Select(line => line.Fluid).Distinct().Where(IsException)];

        CollectionAssert.AreEquivalent(
            new[] { "MD3M", "MD4M", "D5", "VinylChloride", "R1123", "R1243zf", "R1224YDZ" }, exceptions);
    }
    /// <summary>
    /// The conductivity of R1224yd(Z) differs from the report by 0.9 %. The part of the dilute gas causes this: the report
    /// prints 15.7256 mW/(m·K) for it, and the ideal-gas heat capacity of the equation in CoolProp gives more.
    /// </summary>
    [TestMethod]
    public void The_conductivity_of_R1224ydZ_differs_because_of_the_dilute_gas()
    {
        PureFluidState gas = Fluid.LoadPure("R1224YDZ").StateAt(
            Property.Temperature, 385.8, Property.MolarDensity, 1e-6);

        double difference = gas.ThermalConductivity * 1e3 / 15.7256 - 1;

        Assert.AreEqual(0.034, difference, 0.001);
    }

    /// <summary>
    /// The publication prints 89.2912 mW/(m·K) for this state next to the critical point. The enhancement there is inversely
    /// proportional to the viscosity. The authors used a viscosity that they have not published, about 12.7 µPa·s. That of
    /// NISTIR 8209 is higher, so the enhancement is lower.
    /// </summary>
    [TestMethod]
    public void Neon_next_to_the_critical_point_depends_on_the_viscosity()
    {
        PureFluidState state = Fluid.LoadPure("Neon").StateAt(Property.Temperature, 44.5, Property.MassDensity, 450);

        AssertAreClose(81.40, state.ThermalConductivity * 1e3, 1e-3);
        AssertAreClose(14.65, state.Viscosity * 1e6, 1e-3);
    }

    private static IEnumerable<object[]> Lines(string table) =>
        CheckValue.ReadTable(table).Select(line => new object[] { line });

    private static bool IsException(string fluid) =>
        CheckValue.ReadTable("AddedViscosities.txt").Any(line => line.Fluid == fluid && line.Tolerance > ViscosityTolerance)
        || CheckValue.ReadTable("AddedConductivities.txt").Any(
            line => line.Fluid == fluid && line.Tolerance > ConductivityTolerance);
}
