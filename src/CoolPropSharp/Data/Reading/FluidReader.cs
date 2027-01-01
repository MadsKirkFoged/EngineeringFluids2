namespace CoolPropSharp.Data.Reading;

/// <summary>Reads the data file of a pure or pseudo-pure fluid.</summary>
internal static class FluidReader
{
    private const string NotAvailable = "N/A";

    public static FluidData Read(DataNode file)
    {
        DataNode info = file.Child("INFO");
        DataNode states = file.Child("STATES");
        DataNode ancillaries = file.Child("ANCILLARIES");
        DataNode equation = file.FirstChild("EOS") ?? throw file.Error("\"EOS\" is missing");

        return new FluidData(
            ReadIdentity(info),
            ReadEnvironment(info.OptionalChild("ENVIRONMENTAL")),
            ReadFormationEnthalpy(info.OptionalChild("STANDARD_STATE")),
            EquationOfStateReader.Read(equation),
            ReadReferenceState(states.Child("critical")),
            ReadState(states.Child("triple_liquid")),
            ReadState(states.Child("triple_vapor")),
            SaturationReader.ReadSaturationCurves(ancillaries),
            SaturationReader.ReadSurfaceTension(ancillaries.OptionalChild("surface_tension")),
            SaturationReader.ReadMeltingLine(ancillaries.OptionalChild("melting_line")),
            TransportReader.Read(file.OptionalChild("TRANSPORT")));
    }

    /// <summary>Reads only the names of a fluid.</summary>
    public static FluidIdentity ReadIdentity(DataNode info) => new(
        info.Text("NAME"),
        info.Text("CAS"),
        info.Text("REFPROP_NAME"),
        info.Texts("ALIASES"),
        info.OptionalText("FORMULA") ?? NotAvailable,
        info.OptionalText("INCHI_STRING") ?? NotAvailable,
        info.OptionalText("INCHI_KEY") ?? NotAvailable,
        info.OptionalText("SMILES") ?? NotAvailable,
        (int)(info.OptionalNumber("CHEMSPIDER_ID") ?? -1));

    /// <summary>Reads a state whose temperature and density others are divided by.</summary>
    public static StatePoint ReadReferenceState(DataNode state) =>
        ReadState(state) with { Temperature = state.PositiveNumber("T"), MolarDensity = state.PositiveNumber("rhomolar") };

    public static StatePoint ReadState(DataNode state) => new(
        state.Number("T"),
        state.Number("p"),
        state.Number("rhomolar"),
        state.OptionalNumber("hmolar"),
        state.OptionalNumber("smolar"));

    private static EnvironmentalData? ReadEnvironment(DataNode? block)
    {
        if (block is not { } environment)
        {
            return null;
        }

        return new EnvironmentalData(
            environment.Text("ASHRAE34"),
            KnownOrNull(environment.Number("GWP20")),
            KnownOrNull(environment.Number("GWP100")),
            KnownOrNull(environment.Number("GWP500")),
            KnownOrNull(environment.Number("ODP")),
            environment.Number("HH"),
            environment.Number("FH"),
            environment.Number("PH"));
    }

    /// <summary>The files mark an unknown potential by a negative number: -1, -9999999999 or -99999999999.</summary>
    private static double? KnownOrNull(double value) => value >= 0 ? value : null;

    /// <summary>
    /// An incomplete block counts as "not known" and is not an error. Fluids added by users may have a block with
    /// other units or without a source.
    /// </summary>
    private static FormationEnthalpyData? ReadFormationEnthalpy(DataNode? standardState)
    {
        if (standardState is not { } state || !state.IsObject("hmolar_formation"))
        {
            return null;
        }

        DataNode formation = state.Child("hmolar_formation");
        return formation.TryText("units") == "J/mol"
               && formation.TryNumber("value") is { } value
               && formation.TryNumber("uncertainty") is { } uncertainty
               && formation.TryText("source") is { } source
               && formation.TryText("version") is { } version
               && formation.TryText("id") is { } id
            ? new FormationEnthalpyData(value, uncertainty, source, version, id)
            : null;
    }
}
