using System.Globalization;

namespace CoolPropSharp.Tests.Mixtures.Equilibrium;

/// <summary>Mixtures for which the DLL of CoolProp 8.1.0 was asked.</summary>
internal static class SampleMixtures
{
    public static MixtureModel MethaneEthane { get; } = MultiFluidModel.Create(["Methane", "Ethane"], new Composition(0.5, 0.5));

    public static MixtureModel LightGas { get; } =
        MultiFluidModel.Create(["Methane", "Ethane", "n-Propane"], new Composition(0.7, 0.2, 0.1));

    public static MixtureModel LightGasOfGerg { get; } =
        GergModel.Create(GergEdition.Gerg2008, ["methane", "ethane", "propane"], new Composition(0.7, 0.2, 0.1));

    /// <summary>All 21 components of GERG-2008, with much methane as in a natural gas.</summary>
    public static MixtureModel EverythingInGerg { get; } = CreateEverythingInGerg();

    /// <summary>A mixture from its components with their amounts, for example "Methane 0.4 Ethane 0.6".</summary>
    public static MixtureModel Parse(string text)
    {
        string[] words = text.Split(' ');
        double[] amounts = [.. words.Where((_, i) => i % 2 == 1).Select(word => double.Parse(word, CultureInfo.InvariantCulture))];
        return Fluid.LoadMixture([.. words.Where((_, i) => i % 2 == 0)], Composition.FromAmounts(amounts));
    }

    private static GergModel CreateEverythingInGerg()
    {
        IReadOnlyList<string> names = GergModel.ComponentsOf(GergEdition.Gerg2008);
        return GergModel.Create(
            GergEdition.Gerg2008, names, Composition.FromAmounts([.. names.Select(name => name == "methane" ? 0.8 : 0.01)]));
    }
}
