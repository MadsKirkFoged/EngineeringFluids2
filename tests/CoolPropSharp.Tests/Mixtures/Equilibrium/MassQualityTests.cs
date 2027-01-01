using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures.Equilibrium;

/// <summary>
/// A mass quality together with a density or an energy. If the molar masses of liquid and vapour differ much, the molar quality is
/// far from it, and depends strongly on the compositions of the phases.
/// </summary>
[TestClass]
public class MassQualityTests
{
    [TestMethod]
    [DataRow("Methane[0.5]&n-Hexane[0.5]", 1e6, 0.4)]
    [DataRow("Methane[0.5]&n-Decane[0.5]", 1e6, 0.4)]
    [DataRow("Hydrogen[0.5]&n-Propane[0.5]", 1e6, 0.2)]
    [DataRow("Hydrogen[0.3364]&HydrogenSulfide[0.6636]", 547346.474, 0.1)]
    [DataRow("GERG2008::Hydrogen[0.789]&n-Octane[0.211]", 1172829.147, 0.5)]
    [DataRow("SRK::Hydrogen[0.9147]&n-Propane[0.0853]", 318802.5716, 0.7)]
    [DataRow("PR::Helium[0.2429]&Benzene[0.6181]&Ammonia[0.139]", 905670.1385, 0.1)]
    [DataRow("PR::Neon[0.7072]&n-Hexane[0.2928]", 164509, 0.5573)]
    [DataRow("PR::Neon[0.712]&Xenon[0.0391]&n-Nonane[0.2489]", 482467, 0.4468)]
    [DataRow("Methane[0.5]&n-Hexane[0.5]", 1e7, 0.001)]
    [DataRow("Methane[0.5]&n-Hexane[0.5]", 1e6, 0.999)]
    public void The_same_state_is_found_again(string fluid, double pressure, double quality)
    {
        const Property MassQuality = Property.MassQuality;
        var mixture = (MixtureModel)Fluid.Load(fluid);
        MixtureState known = mixture.StateAt(Property.Pressure, pressure, MassQuality, quality);
        foreach (Property other in new[]
            { Property.MolarDensity, Property.MolarEnthalpy, Property.MolarEntropy, Property.MolarInternalEnergy })
        {
            MixtureState found;
            try
            {
                found = mixture.StateAt(MassQuality, quality, other, known[other]);
            }
            catch (AmbiguousStateException error)
            {
                // Another state has the same two values. The known one must be among those that are named.
                StringAssert.Contains(error.Message, InvariantText.Of($"{Math.Floor(known.Temperature)}."));
                continue;
            }

            Assert.AreEqual(known.Temperature, found.Temperature, 1e-6 * known.Temperature, $"{fluid} from {other}");
            Assert.AreEqual(pressure, found.Pressure, 1e-5 * pressure, $"{fluid} from {other}");
            Assert.AreEqual(quality, found[MassQuality], 1e-12, $"{fluid} from {other}");
        }
    }
}
