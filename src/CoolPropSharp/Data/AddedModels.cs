using System.Collections.Immutable;
using CoolPropSharp.Data.Reading;

namespace CoolPropSharp.Data;

/// <summary>What one publication adds to a fluid.</summary>
/// <param name="Transport">Viscosity and conductivity. One of them, or both, can be missing.</param>
/// <param name="SurfaceTension">Surface tension, or null when the publication has none.</param>
internal sealed record AddedModelData(TransportData Transport, SurfaceTensionData? SurfaceTension);

/// <summary>
/// Models of viscosity, conductivity and surface tension that the data files of CoolProp do not contain. They come from
/// files of their own in <c>data/transport</c>.
/// </summary>
/// <remarks>
/// Only the fluids that come with the library have such models, because the coefficients belong to their equations of state. The
/// files are read when a model is looked for that the fluid itself does not have, so all other calculations do not wait for them.
/// </remarks>
/// <param name="fluidName">Canonical name of the fluid.</param>
internal sealed class AddedModels(string fluidName)
{
    /// <summary>The files, the preferred one first.</summary>
    private static readonly Lazy<ImmutableArray<AddedModelsFile>> s_files = new(
        () => [AddedModelsFile.Read("newer-models"), AddedModelsFile.Read("nistir-8209")]);

    private readonly Lazy<ImmutableArray<AddedModelData>> _sources = new(
        () => [.. s_files.Value.Select(file => file.Find(fluidName)).OfType<AddedModelData>()]);

    private readonly Lazy<SolidLinesData?> _solidLines = new(() => SolidLinesFile.Find(fluidName));

    /// <summary>What the files contain for this fluid, the preferred source first.</summary>
    public ImmutableArray<AddedModelData> Sources => _sources.Value;

    /// <summary>Melting line and sublimation line from <c>data/solids</c>, or null when there are none.</summary>
    public SolidLinesData? SolidLines => _solidLines.Value;
}
