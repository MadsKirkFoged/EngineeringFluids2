using CoolPropSharp.Data;

namespace CoolPropSharp.PureFluids;

/// <summary>Turns the names in a data file into the public description of a fluid.</summary>
internal static class FluidDescriptionFactory
{
    /// <param name="data">The data of the fluid.</param>
    public static FluidDescription Create(FluidData data) => Create(data, new ModelChoice(data, preferAdded: false));

    /// <param name="data">The data of the fluid.</param>
    /// <param name="choice">The models of viscosity, conductivity and surface tension that are used.</param>
    public static FluidDescription Create(FluidData data, ModelChoice choice)
    {
        FluidIdentity identity = data.Identity;
        return new FluidDescription
        {
            Name = identity.Name,
            Aliases = identity.Aliases,
            IsPure = !data.EquationOfState.IsPseudoPure,
            Formula = KnownOrNull(identity.Formula),
            CasNumber = KnownOrNull(identity.CasNumber),
            AshraeNumber = FindAshraeNumber(identity),
            RefpropName = KnownOrNull(identity.RefpropName),
            Smiles = KnownOrNull(identity.Smiles),
            InChI = KnownOrNull(identity.InChI),
            InChIKey = KnownOrNull(identity.InChIKey),
            ChemSpiderId = identity.ChemSpiderId > 0 ? identity.ChemSpiderId : null,
            References = new FluidReferences
            {
                EquationOfState = KnownOrNull(data.EquationOfState.Reference),
                IdealGasHeatCapacity = KnownOrNull(data.EquationOfState.HeatCapacityReference),
                Viscosity = KnownOrNull(choice.ForViscosity?.Viscosity?.Reference),
                ThermalConductivity = KnownOrNull(choice.ForConductivity?.Conductivity?.Reference),
                SurfaceTension = KnownOrNull(choice.SurfaceTension?.Reference),
                MeltingLine = KnownOrNull((data.MeltingLine ?? data.Added?.SolidLines?.MeltingLine)?.Reference),
                SublimationLine = KnownOrNull(data.Added?.SolidLines?.SublimationLine?.Reference),
            },
        };
    }

    /// <summary>The data files have no entry of its own for this number, but it is one of the names.</summary>
    private static string? FindAshraeNumber(FluidIdentity identity) =>
        identity.Aliases.Prepend(identity.Name).FirstOrDefault(name =>
            name.Length > 1 && name[0] == 'R' && char.IsAsciiDigit(name[1]));

    private static string? KnownOrNull(string? text) => text is "" or "N/A" ? null : text;
}
