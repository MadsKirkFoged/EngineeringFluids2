using CoolPropSharp.Data.Reading;
using CoolPropSharp.Transport;

namespace CoolPropSharp.Mixtures.Transport;

/// <summary>The two tables of parameters for entropy scaling.</summary>
internal static class EntropyScalingTables
{
    private const double Nanometre = 1e-9;

    private static readonly Lazy<EntropyScalingTable<EntropyViscosityParameters>> s_viscosity =
        new(() => new("entropy-scaling-viscosity", "viscosity", ReadViscosity));

    private static readonly Lazy<EntropyScalingTable<EntropyConductivityParameters>> s_conductivity =
        new(() => new("entropy-scaling-conductivity", "thermal conductivity", ReadConductivity));

    public static EntropyScalingTable<EntropyViscosityParameters> Viscosity => s_viscosity.Value;

    public static EntropyScalingTable<EntropyConductivityParameters> Conductivity => s_conductivity.Value;

    private static EntropyViscosityParameters ReadViscosity(DataNode fluid, EntropyCurve curve) =>
        new(curve, new Molecule(fluid.Number("diameter") * Nanometre, fluid.Number("well_depth")));

    private static EntropyConductivityParameters ReadConductivity(DataNode fluid, EntropyCurve curve) => new(
        curve,
        fluid.Numbers("dilute"),
        fluid.Number("dilute_from"),
        fluid.Number("dilute_to"),
        fluid.Has("correlation_length") ? ReadCritical(fluid) : null);

    private static EntropyCriticalParameters ReadCritical(DataNode fluid) => new(
        fluid.Number("correlation_length") * Nanometre,
        fluid.Number("compressibility_amplitude"),
        1 / (fluid.Number("cutoff_length") * Nanometre),
        fluid.Number("reference_temperature"));
}
