using CoolPropSharp.Api;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Property;

namespace CoolPropSharp.Tests.Api;

[TestClass]
public class InputPairsTests
{
    private static readonly Property[] s_molar = [MolarDensity, MolarEnthalpy, MolarEntropy, MolarInternalEnergy];
    private static readonly Property[] s_mass = [MassDensity, MassEnthalpy, MassEntropy, MassInternalEnergy];
    private static readonly Property[] s_qualities = [MolarQuality, MassQuality];

    /// <summary>All pairs with one quantity that does not depend on an amount, and those that share their basis.</summary>
    private static readonly HashSet<(Property, Property)> s_pairs =
    [
        (Pressure, Temperature),
        .. EachWithEach([Pressure, Temperature], [.. s_qualities, .. s_molar, .. s_mass]),
        .. EachWithEach(s_qualities, [.. s_molar, .. s_mass]),
        .. EachWithEach(s_molar, s_molar).Where(pair => pair.Item1 != pair.Item2),
        .. EachWithEach(s_mass, s_mass).Where(pair => pair.Item1 != pair.Item2),
    ];

    [TestMethod]
    public void Exactly_these_pairs_define_a_state_in_any_order()
    {
        Property[] all = Enum.GetValues<Property>();
        foreach ((Property first, Property second) in EachWithEach(all, all))
        {
            bool expected = s_pairs.Contains((first, second)) || s_pairs.Contains((second, first));
            Assert.AreEqual(expected, InputPairs.CanDefineState(first, second), $"{first} and {second}");
        }
    }

    private static IEnumerable<(Property, Property)> EachWithEach(Property[] firsts, Property[] seconds) =>
        from first in firsts from second in seconds select (first, second);
}
