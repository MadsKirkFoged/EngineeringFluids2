using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Mixtures;

/// <summary>What the models of mixtures have in common, whatever their equation is.</summary>
[TestClass]
public sealed class EveryMixtureModelTests
{
    private const string AmmoniaAndWater = "Ammonia[0.4]&Water[0.6]";

    /// <summary>A mixture for each model.</summary>
    private static readonly string[] s_mixtures =
    [
        "HEOS::Methane[0.4]&n-Hexane[0.6]", "GERG2004::Methane[0.4]&n-Hexane[0.6]", "GERG2008::Methane[0.4]&n-Hexane[0.6]",
        "SRK::Methane[0.4]&n-Hexane[0.6]", "PR::Methane[0.4]&n-Hexane[0.6]", "PCSAFT::METHANE[0.4]&N-HEXANE[0.6]",
        AmmoniaAndWater,
    ];

    public static IEnumerable<object[]> Mixtures => s_mixtures.Select(name => new object[] { name });

    [TestMethod]
    [DynamicData(nameof(Mixtures))]
    public void Liquid_and_vapour_are_single_phases_with_their_names(string name)
    {
        MixtureState state = Boiling(name);

        Assert.AreEqual(Phase.TwoPhase, state.Phase);
        Assert.AreEqual(0.4, state.VapourQuality!.Value, 1e-9);
        Assert.AreEqual(Phase.Liquid, state.Liquid!.Phase);
        Assert.AreEqual(Phase.Gas, state.Vapour!.Phase);
        Assert.IsNull(state.Liquid.VapourQuality);
        Assert.IsNull(state.Vapour.VapourQuality);
        Assert.IsNull(state.Liquid.Liquid);
    }

    [TestMethod]
    [DynamicData(nameof(Mixtures))]
    public void The_properties_of_both_phases_add_up(string name)
    {
        MixtureState state = Boiling(name);

        double liquid = state.Liquid![Property.ResidualMolarEnthalpy];
        double vapour = state.Vapour![Property.ResidualMolarEnthalpy];

        double expected = 0.6 * liquid + 0.4 * vapour;
        Assert.AreEqual(expected, state[Property.ResidualMolarEnthalpy], 1e-9 * Math.Abs(expected));
    }

    [TestMethod]
    [DynamicData(nameof(Mixtures))]
    public void A_component_that_does_not_exist_is_refused(string name)
    {
        MixtureState phase = Boiling(name).Liquid!;
        Func<int, double>[] readings = [phase.FugacityOf, phase.FugacityCoefficientOf];
        foreach (Func<int, double> reading in readings)
        {
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => reading(2));
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => reading(-1));
        }
    }

    [TestMethod]
    [DynamicData(nameof(Mixtures))]
    public void Another_composition_gives_a_model_of_the_same_kind(string name)
    {
        MixtureModel model = Load(name);

        MixtureModel other = model.WithComposition(new Composition(0.7, 0.3));

        Assert.AreEqual(model.GetType(), other.GetType());
        Assert.AreEqual(0.7, other.Composition[0]);
        Assert.IsFalse(other.Description.IsPure);
    }

    private static MixtureModel Load(string name) => (MixtureModel)Fluid.Load(name);

    /// <summary>At 250 K methane and hexane boil. Water needs more.</summary>
    private static MixtureState Boiling(string name) => Load(name).StateAt(
        Property.Temperature, name == AmmoniaAndWater ? 400 : 250, Property.MolarQuality, 0.4);
}
