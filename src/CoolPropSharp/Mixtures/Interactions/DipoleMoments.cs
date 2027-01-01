using System.Collections.Frozen;
using CoolPropSharp.Data;
using CoolPropSharp.Data.Reading;

namespace CoolPropSharp.Mixtures.Interactions;

/// <summary>Dipole moments of molecules, from <c>data/mixtures/dipole-moments.json</c>, which names the source of each.</summary>
internal static class DipoleMoments
{
    private static readonly Lazy<FrozenDictionary<string, double>> s_values = new(Read);

    /// <summary>Returns the dipole moment in debye, or null when it is not known.</summary>
    public static double? Find(FluidData fluid) =>
        s_values.Value.TryGetValue(fluid.Identity.CasNumber, out double moment) ? moment : null;

    private static FrozenDictionary<string, double> Read()
    {
        const string File = "dipole-moments.json";
        return DataNode.ParseAll(DataArchive.ReadText($"mixtures/{File}"), File).Single().Children("fluids")
            .ToFrozenDictionary(node => node.Text("cas_number"), node => node.Number("dipole_moment"));
    }
}
