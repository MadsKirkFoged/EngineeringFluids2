using CoolPropSharp.Mixtures;
using CoolPropSharp.Mixtures.Interactions;
using CoolPropSharp.Tables.Grids;
using CoolPropSharp.Tables.Surfaces;

namespace CoolPropSharp.Api;

/// <summary>The one place where a model is created from a backend and a fluid.</summary>
/// <remarks>
/// The layers below do not know <see cref="Configuration"/>. Each model gets the few settings it needs from here,
/// through its constructor.
/// </remarks>
/// <param name="configuration">The settings.</param>
/// <param name="libraries">What can be found by name, or null for what comes with the library.</param>
internal sealed class ModelFactory(Configuration configuration, FluidLibraries? libraries = null)
{
    public Configuration Configuration { get; } = configuration;

    public FluidLibraries Libraries { get; } = libraries ?? FluidLibraries.Shipped;

    /// <summary>Returns a factory with other settings and the same fluids.</summary>
    public ModelFactory With(Configuration configuration) => new(configuration, Libraries);

    /// <summary>Returns a factory with other fluids and the same settings.</summary>
    public ModelFactory With(FluidLibraries libraries) => new(Configuration, libraries);

    /// <summary>Creates the model for a fluid string such as "Water" or "PR::Propane".</summary>
    /// <exception cref="UnknownFluidException">The text cannot be read or names an unknown fluid.</exception>
    /// <exception cref="OutOfRangeException">The fractions of a mixture do not add up to 1.</exception>
    /// <exception cref="UnsupportedModelException">The backend does not exist.</exception>
    public FluidModel Create(string fluid)
    {
        ArgumentNullException.ThrowIfNull(fluid);
        return Create(FluidStringParser.Parse(fluid, Configuration.FractionDecimalSeparator));
    }

    /// <summary>Creates the model a fluid string asks for.</summary>
    /// <inheritdoc cref="Create(string)" path="/exception"/>
    public FluidModel Create(FluidSpecification fluid) =>
        Libraries.ApplyReference(fluid.Backend, CreateWithUsualReference(fluid));

    private FluidModel CreateWithUsualReference(FluidSpecification fluid) => fluid.Backend switch
    {
        // Every backend has one line here.
        Backend.Helmholtz => fluid.FluidNames is [var name]
            ? CreatePureOrPredefined(name)
            : CreateMixture(fluid.FluidNames, CompositionOf(fluid)),
        Backend.Gerg2004 => CreateGerg(GergEdition.Gerg2004, fluid),
        Backend.Gerg2008 => CreateGerg(GergEdition.Gerg2008, fluid),
        Backend.EosLng => CreateGerg(GergEdition.EosLng, fluid),
        Backend.Aga8Detail => Aga8DetailModel.Create(fluid.FluidNames, CompositionOf(fluid), MixtureOptions),
        Backend.Aga8Gross => Aga8GrossModel.Create(
            fluid.FluidNames, CompositionOf(fluid), Configuration.CheckPropertyLimits),
        Backend.SoaveRedlichKwong => CreateCubic(CubicEquation.SoaveRedlichKwong, fluid),
        Backend.PengRobinson => CreateCubic(CubicEquation.PengRobinson, fluid),
        Backend.VolumeTranslatedPengRobinson => CreateVtpr(fluid),
        Backend.PcSaft => PcSaftModel.Create(Libraries.PcSaft, fluid.FluidNames, CompositionOf(fluid)),
        Backend.Incompressible => CreateLiquid(fluid.FluidNames[0], fluid.Fractions?[0]),
        Backend.IndustrialWater97 => CreateWater(fluid.FluidNames[0], new Water97Model()),
        Backend.BollengierWater => CreateWater(fluid.FluidNames[0], new HighPressureWaterModel()),
        Backend.BicubicTable => CreateGridTable(TableInterpolation.Bicubic, fluid),
        Backend.TaylorSeriesTable => CreateGridTable(TableInterpolation.TaylorSeries, fluid),
        Backend.SurfaceTable => CreateSurfaces(fluid),
        _ => throw new InvalidOperationException("There is no other backend."),
    };

    private PureFluidOptions PureFluidOptions => new()
    {
        CheckLimits = Configuration.CheckPropertyLimits,
        UseSuperancillaries = Configuration.UseSuperancillaries,
        TreatNearlyCriticalAsCritical = Configuration.TreatNearlyCriticalAsCritical,
        UseCriticalSplines = Configuration.UseCriticalSplines,
        UseNewerTransportModels = Configuration.UseNewerTransportModels,
    };

    private MixtureOptions MixtureOptions => Configuration.Mixtures with
    {
        CheckLimits = Configuration.CheckPropertyLimits,
        UseNewerTransportModels = Configuration.UseNewerTransportModels,
    };

    // ---- Equations for the Helmholtz energy. ----

    /// <summary>
    /// Creates the model of a pure or pseudo-pure fluid such as "R410A", or of a well-known mixture such as "R410A.mix".
    /// </summary>
    private FluidModel CreatePureOrPredefined(string name)
    {
        if (PredefinedMixtures.Find(name) is { } mixture)
        {
            return CreateMixture(mixture.Fluids, mixture.Composition);
        }

        return BelongsToOtherEquations(name) is { } hint
            ? throw new UnknownFluidException($"There is no fluid named '{name}'. {hint}")
            : new PureFluidModel(Libraries.FindFluid(name), PureFluidOptions, Libraries.Fluids);
    }

    private MixtureModel CreateMixture(IReadOnlyList<string> names, Composition composition) =>
        MostAccurateMixture.Create([.. names.Select(Libraries.FindFluid)], composition, MixtureOptions, Libraries.Fluids);

    private FluidModel CreateGerg(GergEdition edition, FluidSpecification fluid) => fluid.FluidNames is [var name]
        ? PureGergModel.Create(edition, name, PureFluidOptions)
        : GergModel.Create(edition, fluid.FluidNames, CompositionOf(fluid), MixtureOptions);

    /// <summary>
    /// Explains how to get a fluid that has no Helmholtz energy equation of its own, but is a mixture or has other equations.
    /// Returns null for every other name.
    /// </summary>
    private string? BelongsToOtherEquations(string name)
    {
        if (Libraries.Fluids.Contains(name))
        {
            return null;
        }

        if (name.ToUpperInvariant() is "HUMIDAIR" or "HUMID AIR" or "MOISTAIR" or "MOIST AIR")
        {
            return $"{nameof(CoolProp)}.{nameof(CoolProp.HAPropsSI)} calculates properties of humid air.";
        }

        string capitals = name.ToUpperInvariant();
        if ((PredefinedMixtures.Find(capitals) ?? PredefinedMixtures.Find(capitals + ".MIX")) is { } mixture)
        {
            return $"There is a mixture with this name: '{mixture.FullName}'.";
        }

        return Libraries.Liquids.Contains(name)
            ? $"There is an incompressible liquid with this name: "
                + $"'INCOMP::{name}{Libraries.Liquids.Find(name).ExampleFraction}'."
            : null;
    }

    // ---- Cubic equations. ----

    private CubicModel CreateCubic(CubicEquation equation, FluidSpecification fluid) => CubicModel.Create(
        equation, [.. fluid.FluidNames.Select(Libraries.Cubics.Find)], CompositionOf(fluid), MixtureOptions);

    /// <exception cref="UnsupportedModelException">The user has not said where the parameters are.</exception>
    /// <exception cref="InvalidFluidDataException">They cannot be read.</exception>
    private CubicModel CreateVtpr(FluidSpecification fluid)
    {
        string folder = Configuration.UnifacFolder ?? throw new UnsupportedModelException(
            $"The backend VTPR needs parameters of the UNIFAC method, which are not free. Set "
            + $"{nameof(Configuration)}.{nameof(Configuration.UnifacFolder)} to a folder that contains them.");
        try
        {
            var library = UnifacLibrary.Load(folder);
            return CubicModel.CreateVtpr(
                library, [.. fluid.FluidNames.Select(library.Find)], CompositionOf(fluid), MixtureOptions);
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            throw new InvalidFluidDataException($"The UNIFAC parameters cannot be read. {problem.Message}", problem);
        }
    }

    // ---- Liquids and water. ----

    /// <summary>Creates the model of an incompressible liquid.</summary>
    /// <param name="name">Name of the liquid, for example "MEG".</param>
    /// <param name="fraction">
    /// Concentration of a solution. As in the original, a missing one means 1, and an impossible one is refused only
    /// when a state is calculated. The limits of the solution can be asked for without it.
    /// </param>
    /// <exception cref="UnknownFluidException">There is no such liquid.</exception>
    private IncompressibleModel CreateLiquid(string name, double? fraction)
    {
        var options = new IncompressibleOptions { PreferChebyshevFits = Configuration.PreferChebyshevFits };
        return Libraries.Liquids.Find(name).CreateModelUnchecked(fraction ?? 1, options);
    }

    /// <summary>Returns a model that describes nothing but water, if water was asked for.</summary>
    /// <exception cref="UnknownFluidException">The fluid is not water.</exception>
    private static FluidModel CreateWater(string name, FluidModel model) => name.ToUpperInvariant() is "WATER" or "H2O"
        ? model
        : throw new UnknownFluidException(
            $"This backend knows only the fluid 'Water', also called 'H2O', but not '{name}'.");

    // ---- Tables. ----

    private GridTableModel CreateGridTable(TableInterpolation interpolation, FluidSpecification fluid) =>
        GridTableModel.Create(
            CreateTableSource(fluid, fluid.TableSource!.Value),
            interpolation,
            GridTableOptionsReader.Read(fluid.TableOptions, Configuration.GridTables),
            Configuration.TableFolder);

    private SurfaceModel CreateSurfaces(FluidSpecification fluid)
    {
        (SurfaceOptions options, bool isPrebuilt) = SurfaceOptionsReader.Read(
            fluid.TableOptions, backend => CreateTableSource(fluid, Backends.Parse(backend)));
        SurfaceModel model = SurfaceModel.Create(
            CreateTableSource(fluid, fluid.TableSource!.Value), options, Configuration.TableFolder);
        return isPrebuilt ? model.Prepare() : model;
    }

    /// <summary>Creates the model of the same fluid that calculates the tables.</summary>
    private FluidModel CreateTableSource(FluidSpecification fluid, Backend backend) =>
        Create(fluid with { Backend = backend, TableSource = null, TableOptions = null });

    /// <summary>
    /// The mole fractions of a mixture. A fraction behind a single fluid has no effect, as in the original.
    /// </summary>
    /// <exception cref="OutOfRangeException">The fractions do not add up to 1.</exception>
    private static Composition CompositionOf(FluidSpecification fluid)
    {
        if (fluid.FluidNames.Count == 1)
        {
            return new Composition(1);
        }

        try
        {
            return new Composition([.. fluid.Fractions!]);
        }
        catch (ArgumentException problem)
        {
            throw new OutOfRangeException(problem.Message);
        }
    }
}
