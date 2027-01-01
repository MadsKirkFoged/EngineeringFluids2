using System.Collections.Immutable;

namespace CoolPropSharp.Data;

/// <summary>
/// Everything the data file of a pure or pseudo-pure fluid says. The records in this folder only hold numbers; the
/// calculations are elsewhere.
/// </summary>
/// <param name="Identity">Names and identifiers.</param>
/// <param name="Environment">Environmental and safety data, or null when the file has none.</param>
/// <param name="FormationEnthalpy">Enthalpy of formation, or null when it is not known.</param>
/// <param name="EquationOfState">The equation of state in use, the first one in the file.</param>
/// <param name="Critical">
/// The critical point as published. It is not always the point that reduces temperature and density; for that see
/// <see cref="EquationOfStateData.Reducing"/>.
/// </param>
/// <param name="TripleLiquid">Saturated liquid at the triple point.</param>
/// <param name="TripleVapour">Saturated vapour at the triple point.</param>
/// <param name="SaturationCurves">Approximate saturation curves, used as first guesses.</param>
/// <param name="SurfaceTension">Surface tension correlation, or null when there is none.</param>
/// <param name="MeltingLine">Melting pressure curve, or null when there is none.</param>
/// <param name="Transport">Transport correlations, or null when there are none.</param>
internal sealed record FluidData(
    FluidIdentity Identity,
    EnvironmentalData? Environment,
    FormationEnthalpyData? FormationEnthalpy,
    EquationOfStateData EquationOfState,
    StatePoint Critical,
    StatePoint TripleLiquid,
    StatePoint TripleVapour,
    SaturationCurvesData SaturationCurves,
    SurfaceTensionData? SurfaceTension,
    MeltingLineData? MeltingLine,
    TransportData? Transport)
{
    /// <summary>
    /// The fluid as it was before its equation was replaced by a simple one, or null if this is the original equation. Another
    /// replacement starts from it, so that nothing of the first one remains.
    /// </summary>
    public FluidData? BeforeReplacement { get; init; }

    /// <summary>
    /// Models from other publications than those in the data file, or null for a fluid that the user has added: it has only what its
    /// own data say.
    /// </summary>
    public AddedModels? Added { get; init; }

    /// <summary>
    /// Returns the same fluid with another reference state. All enthalpies and entropies are moved, also those in the
    /// listed states.
    /// </summary>
    /// <param name="shift">The change compared to the data file, not compared to this object.</param>
    public FluidData WithCaloricShift(CaloricShift shift)
    {
        CaloricShift change = shift - EquationOfState.CaloricShift;
        EquationOfStateData equation = EquationOfState;
        return this with
        {
            Critical = Critical.Shifted(change),
            TripleLiquid = TripleLiquid.Shifted(change),
            TripleVapour = TripleVapour.Shifted(change),
            EquationOfState = equation with
            {
                CaloricShift = shift,
                Reducing = equation.Reducing.Shifted(change),
                ColdestSaturatedLiquid = equation.ColdestSaturatedLiquid.Shifted(change),
                ColdestSaturatedVapour = equation.ColdestSaturatedVapour.Shifted(change),
                CaloricAnchor = equation.CaloricAnchor?.Shifted(change),
                HighestSaturationPressure = equation.HighestSaturationPressure?.Shifted(change),
                HighestSaturationTemperature = equation.HighestSaturationTemperature?.Shifted(change),
            },
        };
    }
}

/// <summary>Names and identifiers of a fluid. Text that the file does not give is "N/A", as in the original.</summary>
/// <param name="Name">The canonical name, for example "CarbonDioxide".</param>
/// <param name="CasNumber">CAS registry number. Ten fluids, such as air, have an invented one.</param>
/// <param name="RefpropName">Name of the fluid in REFPROP.</param>
/// <param name="Aliases">Other names, as written in the file.</param>
/// <param name="Formula">Chemical formula with subscripts, for example "H_{2}O_{1}".</param>
/// <param name="InChI">International chemical identifier.</param>
/// <param name="InChIKey">Hashed form of <paramref name="InChI"/>.</param>
/// <param name="Smiles">Structure in SMILES notation.</param>
/// <param name="ChemSpiderId">Number in the ChemSpider database, or -1.</param>
internal sealed record FluidIdentity(
    string Name,
    string CasNumber,
    string RefpropName,
    ImmutableArray<string> Aliases,
    string Formula,
    string InChI,
    string InChIKey,
    string Smiles,
    int ChemSpiderId);

/// <summary>Environmental and safety data. A value that is not known is null.</summary>
/// <param name="AshraeSafetyGroup">Safety group after ASHRAE standard 34, for example "A1".</param>
/// <param name="WarmingPotential20">Global warming potential over 20 years, relative to carbon dioxide.</param>
/// <param name="WarmingPotential100">Global warming potential over 100 years.</param>
/// <param name="WarmingPotential500">Global warming potential over 500 years.</param>
/// <param name="OzoneDepletionPotential">Ozone depletion potential relative to R11.</param>
/// <param name="HealthHazard">Health hazard number.</param>
/// <param name="FlammabilityHazard">Flammability hazard number.</param>
/// <param name="PhysicalHazard">Physical hazard number.</param>
internal sealed record EnvironmentalData(
    string AshraeSafetyGroup,
    double? WarmingPotential20,
    double? WarmingPotential100,
    double? WarmingPotential500,
    double? OzoneDepletionPotential,
    double HealthHazard,
    double FlammabilityHazard,
    double PhysicalHazard)
{
    /// <summary>One of the three hazard numbers, or null for every other property.</summary>
    public double? HazardClass(Property property) => property switch
    {
        Property.FlammabilityHazard => FlammabilityHazard,
        Property.HealthHazard => HealthHazard,
        Property.PhysicalHazard => PhysicalHazard,
        _ => null,
    };
}

/// <summary>Enthalpy of formation of the ideal gas at 298.15 K and 100 kPa.</summary>
/// <param name="Value">In J/mol.</param>
/// <param name="Uncertainty">Half width of the 95 % confidence interval in J/mol.</param>
/// <param name="Source">Name of the source, the Active Thermochemical Tables (ATcT) for all shipped fluids.</param>
/// <param name="Version">Version of the source.</param>
/// <param name="SourceId">Identifier of the species in the source.</param>
internal sealed record FormationEnthalpyData(
    double Value, double Uncertainty, string Source, string Version, string SourceId);

/// <summary>A state for which a data file lists the properties.</summary>
/// <param name="Temperature">In K.</param>
/// <param name="Pressure">In Pa.</param>
/// <param name="MolarDensity">In mol/m³.</param>
/// <param name="MolarEnthalpy">In J/mol, or null when it is not listed.</param>
/// <param name="MolarEntropy">In J/(mol·K), or null when it is not listed.</param>
internal sealed record StatePoint(
    double Temperature, double Pressure, double MolarDensity, double? MolarEnthalpy, double? MolarEntropy)
{
    /// <summary>Returns the same state with another zero of enthalpy and entropy.</summary>
    public StatePoint Shifted(CaloricShift shift) => this with
    {
        MolarEnthalpy = MolarEnthalpy + shift.Enthalpy,
        MolarEntropy = MolarEntropy + shift.Entropy,
    };
}
