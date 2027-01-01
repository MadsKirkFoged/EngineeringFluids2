namespace CoolPropSharp.Data.Reading;

/// <summary>One of the files with <see cref="AddedModels"/>.</summary>
/// <remarks>
/// <para>
/// The member "fluids" contains an object for every fluid, under its canonical name. Its members "viscosity", "conductivity" and
/// "surface_tension" have the format of the fluid files. The member "molecule" holds for viscosity and conductivity.
/// </para>
/// <para>
/// The coefficients of corresponding states are fitted together with certain models of the reference fluid. Where these are not the
/// models of the fluid file, the member "reference_models" has them.
/// </para>
/// </remarks>
internal sealed class AddedModelsFile
{
    private readonly DataNode _fluids;
    private readonly DataNode? _referenceModels;

    private AddedModelsFile(DataNode file)
    {
        _fluids = file.Child("fluids");
        _referenceModels = file.OptionalChild("reference_models");
    }

    /// <param name="name">Name of a file in <c>data/transport</c> without its extension.</param>
    public static AddedModelsFile Read(string name) =>
        new(DataNode.ParseAll(DataArchive.ReadText($"transport/{name}.json"), $"{name}.json").Single());

    /// <summary>Returns the models of a fluid, or null when the file has none.</summary>
    /// <param name="fluidName">Canonical name.</param>
    public AddedModelData? Find(string fluidName)
    {
        if (_fluids.OptionalChild(fluidName) is not { } fluid)
        {
            return null;
        }

        return new AddedModelData(
            new TransportData(
                fluid.OptionalChild("viscosity") is { } viscosity ? ReadViscosity(viscosity) : null,
                fluid.OptionalChild("conductivity") is { } conductivity ? ReadConductivity(conductivity) : null,
                fluid.OptionalChild("molecule") is { } molecule ? ReadMolecule(molecule) : null),
            SaturationReader.ReadSurfaceTension(fluid.OptionalChild("surface_tension")));
    }

    private ViscosityData ReadViscosity(DataNode model)
    {
        ViscosityData data = ViscosityReader.Read(model);
        return data is CorrespondingStatesViscosityData similar
            ? similar with
            {
                ReferenceModels = FindReferenceModels(similar.ReferenceFluid, models => models.Viscosity is not null),
                BlendsGasRule = true,
            }
            : data;
    }

    private ConductivityData ReadConductivity(DataNode model)
    {
        ConductivityData data = ConductivityReader.Read(model);
        return data is CorrespondingStatesConductivityData similar
            ? similar with
            {
                ReferenceModels = FindReferenceModels(similar.ReferenceFluid, models => models.Conductivity is not null),
                BlendsGasRule = true,
            }
            : data;
    }

    private TransportData? FindReferenceModels(string fluidName, Func<TransportData, bool> isSuitable) =>
        TransportReader.Read(_referenceModels?.OptionalChild(fluidName)) is { } models && isSuitable(models)
            ? models
            : null;

    /// <summary>
    /// Chung et al. multiply the viscosity of the dilute gas by a factor Fc for the shape of the molecule. That is the same as
    /// dividing its diameter by the root of Fc, because the viscosity is proportional to 1/sigma².
    /// </summary>
    private static LennardJonesData ReadMolecule(DataNode molecule) => new(
        molecule.Number("sigma") / Math.Sqrt(molecule.OptionalNumber("Fc") ?? 1), molecule.Number("epsilon_over_k"));
}
