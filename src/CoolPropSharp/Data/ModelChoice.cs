namespace CoolPropSharp.Data;

/// <summary>
/// Decides which of several published models of a fluid are used: those in its own data file or the <see cref="AddedModels"/>.
/// </summary>
/// <param name="fluid">The fluid.</param>
/// <param name="preferAdded">
/// Whether an added model of viscosity or conductivity also replaces one of the data file. Otherwise it only fills a gap.
/// </param>
internal sealed class ModelChoice(FluidData fluid, bool preferAdded)
{
    /// <summary>
    /// The data that contain the viscosity to use, or null when there is none. The molecule in them belongs to this model.
    /// </summary>
    public TransportData? ForViscosity => Choose(data => data.Viscosity is not null);

    /// <summary>The same for the thermal conductivity. It can be another publication than that of the viscosity.</summary>
    public TransportData? ForConductivity => Choose(data => data.Conductivity is not null);

    /// <summary>The surface tension, or null. An added equation never replaces that of the data file.</summary>
    public SurfaceTensionData? SurfaceTension => fluid.SurfaceTension
        ?? fluid.Added?.Sources.Select(source => source.SurfaceTension).FirstOrDefault(tension => tension is not null);

    /// <summary>Whether these data are not from the data file of the fluid but from the <see cref="AddedModels"/>.</summary>
    public bool IsAdded(TransportData? data) => data is not null && !ReferenceEquals(data, fluid.Transport);

    private TransportData? Choose(Func<TransportData, bool> isSuitable)
    {
        TransportData? own = fluid.Transport is { } data && isSuitable(data) ? data : null;
        return own is not null && !preferAdded
            ? own
            : fluid.Added?.Sources.Select(source => source.Transport).FirstOrDefault(isSuitable) ?? own;
    }
}
