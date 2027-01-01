using CoolPropSharp.Api;
using CoolPropSharp.Data;
using CoolPropSharp.Incompressible;
using CoolPropSharp.Mixtures;
using CoolPropSharp.Mixtures.Interactions;

namespace CoolPropSharp;

/// <summary>
/// Creates fluid models by name. This is where object-oriented programs start:
/// <code>
/// FluidModel water = Fluid.Load("Water");
/// FluidState state = water.StateAt(Property.Pressure, 101_325, Property.Temperature, 300);
/// double density = state.MassDensity;
/// </code>
/// </summary>
public static class Fluid
{
    /// <summary>
    /// The names of all pure fluids, and of the blends that are treated like one, in alphabetical order. Each can be
    /// loaded by its name. <see cref="PureFluidModel.Description"/> has the other names, the formula and the sources.
    /// </summary>
    public static IReadOnlyList<string> Names { get; } = [.. FluidLibrary.Shipped.Names];

    /// <summary>
    /// The names of all incompressible liquids and solutions in alphabetical order. They are loaded as
    /// "INCOMP::Water" or, with a concentration, as "INCOMP::MEG[0.3]". <see cref="IncompressibleLiquid.All"/> also
    /// has their descriptions and limits.
    /// </summary>
    public static IReadOnlyList<string> IncompressibleNames { get; } = [.. LiquidLibrary.Shipped.Names];

    /// <summary>
    /// The names of well-known mixtures, such as refrigerant blends and typical natural gases, in alphabetical order.
    /// Each can be loaded by its name, for example "R410A.mix".
    /// Besides those of CoolProp there are 36 newer blends of ASHRAE standard 34.
    /// </summary>
    /// <remarks>
    /// "R410A" without the ending is the same blend with an equation of its own, which treats it like a pure fluid. Some
    /// mixtures cannot be calculated, because there are no parameters for a pair of their components.
    /// </remarks>
    public static IReadOnlyList<string> PredefinedMixtureNames { get; } =
        [.. PredefinedMixtures.All.Select(mixture => mixture.FullName)];

    /// <summary>Creates a model from the same text that <see cref="CoolProp"/> uses for fluids.</summary>
    /// <param name="fluid">
    /// For example "Water", "Methane[0.9]&amp;Ethane[0.1]", "PR::Propane", "INCOMP::MEG[0.3]" or, for tables,
    /// "BICUBIC&amp;HEOS::Water".
    /// </param>
    /// <param name="configuration">Settings, or null for those of CoolProp 8.1.0.</param>
    /// <remarks>
    /// The result does not depend on global settings such as <see cref="CoolProp.Configuration"/>. Use
    /// <see cref="CoolProp.LoadModel"/> if it should. Models never change, so a repeated call may return the same one.
    /// </remarks>
    /// <exception cref="FluidPropertyException">There is no such fluid, model or option; the message says why.</exception>
    public static FluidModel Load(string fluid, Configuration? configuration = null) => configuration is null
        ? ModelCache.Default.GetEvenWithTables(fluid)
        : new ModelFactory(configuration).Create(fluid);

    /// <summary>
    /// Creates the most accurate model of a pure fluid. It has a few abilities more than other models, such as
    /// <see cref="PureFluidModel.WithReferenceState"/>.
    /// </summary>
    /// <param name="name">Name, alias or CAS number, for example "R134a".</param>
    /// <param name="options">Settings, or null for those of CoolProp 8.1.0.</param>
    /// <exception cref="UnknownFluidException">There is no such fluid.</exception>
    public static PureFluidModel LoadPure(string name, PureFluidOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        return new PureFluidModel(FluidLibrary.Shipped.Find(name), options ?? PureFluidOptions.Default, FluidLibrary.Shipped);
    }

    /// <summary>
    /// Creates the most accurate model of a mixture. This is a <see cref="MultiFluidModel"/>, or an
    /// <see cref="AmmoniaWaterModel"/> for ammonia and water without other components. The names of other kinds of models are
    /// <see cref="GergModel"/>, <see cref="CubicModel"/> and <see cref="PcSaftModel"/>.
    /// </summary>
    /// <param name="names">Name, alias or CAS number of each component.</param>
    /// <param name="composition">Their mole fractions.</param>
    /// <param name="options">Settings, or null for those of CoolProp 8.1.0.</param>
    /// <exception cref="UnknownFluidException">
    /// There is no such fluid, or there are no parameters for a pair of them.
    /// </exception>
    public static MixtureModel LoadMixture(
        IReadOnlyList<string> names, Composition composition, MixtureOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(names);
        ArgumentNullException.ThrowIfNull(composition);
        return MostAccurateMixture.Create(
            [.. names.Select(FluidLibrary.Shipped.Find)], composition, options ?? MixtureOptions.Default, FluidLibrary.Shipped);
    }

    /// <summary>
    /// Returns the data file of a pure fluid as JSON text, for example to change it and to load it again with
    /// <see cref="CoolProp.AddFluids"/>. It contains all coefficients.
    /// </summary>
    /// <param name="name">Name, alias or CAS number.</param>
    /// <exception cref="UnknownFluidException">There is no such fluid.</exception>
    public static string DataFileOf(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return FluidLibrary.Shipped.FindJson(name);
    }
}
