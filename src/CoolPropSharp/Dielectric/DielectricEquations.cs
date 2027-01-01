using System.Collections.Frozen;
using CoolPropSharp.Data;
using CoolPropSharp.Data.Reading;

namespace CoolPropSharp.Dielectric;

/// <summary>All published equations for the dielectric constant, from the folder <c>data/dielectric</c>.</summary>
/// <remarks>CoolProp has no such equations.</remarks>
internal static class DielectricEquations
{
    private static readonly Lazy<FrozenDictionary<string, NonpolarDielectricEquation>> s_nonpolar = new(ReadNonpolarFluids);

    private static readonly Lazy<(string CasNumber, WaterDielectricEquation Equation)> s_water = new(() =>
    {
        DataNode data = Read("water.json");
        return (data.Text("cas_number"), new WaterDielectricEquation(data));
    });

    /// <summary>Returns the equation of a pure fluid, or null when there is none.</summary>
    /// <param name="fluid">
    /// A fluid of the library. One that the user has added has no equation: it only has what its own data say.
    /// </param>
    public static IDielectricEquation? Find(FluidData fluid) =>
        fluid.Added is not null && fluid.Identity.CasNumber == s_water.Value.CasNumber
            ? s_water.Value.Equation
            : FindNonpolar(fluid);

    /// <summary>Returns an equation that can be used in mixtures, or null when there is none.</summary>
    /// <inheritdoc cref="Find" path="/param"/>
    public static NonpolarDielectricEquation? FindNonpolar(FluidData fluid) =>
        fluid.Added is null ? null : s_nonpolar.Value.GetValueOrDefault(fluid.Identity.CasNumber);

    private static FrozenDictionary<string, NonpolarDielectricEquation> ReadNonpolarFluids()
    {
        DataNode data = Read("nonpolar-fluids.json");
        double referenceTemperature = data.Number("reference_temperature");
        return data.Children("fluids").ToFrozenDictionary(
            fluid => fluid.Text("cas_number"), fluid => new NonpolarDielectricEquation(fluid, referenceTemperature));
    }

    private static DataNode Read(string file) =>
        DataNode.ParseAll(DataArchive.ReadText($"dielectric/{file}"), file).Single();
}
