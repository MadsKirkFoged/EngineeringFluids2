using CoolPropSharp.Mixtures.Transport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures.Transport;

/// <summary>
/// Checks the formulas of <see cref="EntropyScaling"/> alone: with the density and the entropy that the authors print, the values must
/// agree within the rounding of the printed numbers. What our equations of state give is checked in
/// <see cref="EntropyScalingConditionTests"/>.
/// </summary>
[TestClass]
public sealed class EntropyScalingPublishedValueTests
{
    private const double MicropascalSecond = 1e-6;

    /// <summary>The molar masses are rounded too. That matters where many digits of the value are printed.</summary>
    private const double RoundingOfMolarMasses = 5e-5;

    public static IEnumerable<object[]> Viscosities => PublishedEntropyValue.ReadTable("PublishedEntropyViscosities.txt");

    public static IEnumerable<object[]> Conductivities => PublishedEntropyValue.ReadTable("PublishedEntropyConductivities.txt");

    [TestMethod]
    [DynamicData(nameof(Viscosities))]
    public void The_viscosity_is_the_published_one(PublishedEntropyValue line)
    {
        (double value, double tolerance) = line.Calculate(
            MicropascalSecond,
            (scaling, temperature, density, entropy) =>
                scaling.ViscosityAt(temperature, density, entropy, line.Composition));

        Assert.AreEqual(line.Expected, value, tolerance + RoundingOfMolarMasses * value);
    }

    [TestMethod]
    [DynamicData(nameof(Conductivities))]
    public void The_thermal_conductivity_is_the_published_one(PublishedEntropyValue line)
    {
        (double value, double tolerance) = line.Calculate(
            unit: 1,
            (scaling, temperature, density, entropy) =>
                scaling.ConductivityWithoutEnhancementAt(temperature, density, entropy, line.Composition));

        Assert.AreEqual(line.Expected, value, tolerance + RoundingOfMolarMasses * value);
    }
}
