using CoolPropSharp.Incompressible;

namespace CoolPropSharp;

/// <summary>
/// A liquid whose density does not depend on pressure: a heat transfer fluid, or a solution such as a brine. This is
/// the entry in the list of liquids. <see cref="CreateModel"/> makes a model that calculates properties.
/// </summary>
/// <remarks>
/// <code>
/// foreach (IncompressibleLiquid liquid in IncompressibleLiquid.All)
/// {
///     Console.WriteLine($"{liquid}, {liquid.MinimumTemperature} to {liquid.MaximumTemperature} K");
/// }
///
/// IncompressibleModel brine = IncompressibleLiquid.Find("MEG").CreateModel(fraction: 0.3);
/// </code>
/// </remarks>
public sealed class IncompressibleLiquid
{
    private readonly LiquidData _data;

    internal IncompressibleLiquid(LiquidData data) => _data = data;

    /// <summary>The 75 pure liquids and 52 solutions that come with the library, in alphabetical order.</summary>
    public static IReadOnlyList<IncompressibleLiquid> All => AllShipped.List;

    /// <summary>Short name, for example "MEG". <see cref="Find"/> knows the liquid by it.</summary>
    public string Name => _data.Name;

    /// <summary>What the liquid is, for example "Ethylene Glycol - aq", a solution in water.</summary>
    public string Description => _data.Description;

    /// <summary>
    /// Where the data come from. Most entries are keys of the BibTeX library of CoolProp, such as "Melinder2010".
    /// </summary>
    public string Reference => _data.Reference;

    /// <summary>Whether the properties depend on a concentration. Pure liquids include ready-made mixtures.</summary>
    public bool IsSolution => _data.Basis is not null;

    /// <summary>What the fraction of a solution refers to, or null for a pure liquid.</summary>
    public CompositionBasis? Basis => _data.Basis;

    /// <summary>Lowest fraction of a solution, between 0 and 1. It has no meaning for a pure liquid.</summary>
    public double MinimumFraction => _data.MinimumFraction;

    /// <summary>Highest fraction of a solution, between 0 and 1. It has no meaning for a pure liquid.</summary>
    public double MaximumFraction => _data.MaximumFraction;

    /// <summary>Lowest temperature of the data in K. A solution may freeze above it.</summary>
    public double MinimumTemperature => _data.MinimumTemperature;

    /// <summary>Highest temperature of the data in K.</summary>
    public double MaximumTemperature => _data.MaximumTemperature;

    /// <summary>
    /// A possible concentration in the way it follows the name in a fluid string, for example "[0.3]". It is empty for a
    /// pure liquid.
    /// </summary>
    internal string ExampleFraction => IsSolution ? InvariantText.Of($"[{(MinimumFraction + MaximumFraction) / 2:0.##}]") : "";

    /// <summary>Whether the viscosity is known.</summary>
    public bool HasViscosity => _data.Viscosity is not null;

    /// <summary>Whether the thermal conductivity is known.</summary>
    public bool HasThermalConductivity => _data.ThermalConductivity is not null;

    /// <summary>
    /// Whether the vapour pressure is known, at least at high temperatures. Only then is a state refused because the
    /// liquid boils.
    /// </summary>
    public bool HasVapourPressure => _data.VapourPressure is not null;

    /// <summary>
    /// Whether the freezing temperature is known. Only then is a state refused because the liquid is frozen.
    /// </summary>
    public bool HasFreezingTemperature => _data.FreezingTemperature is not null;

    /// <summary>Returns the liquid with a name. Upper and lower case matter.</summary>
    /// <param name="name">For example "MEG".</param>
    /// <exception cref="UnknownFluidException">There is no such liquid.</exception>
    public static IncompressibleLiquid Find(string name) => LiquidLibrary.Shipped.Find(name);

    /// <summary>Reads liquids of your own.</summary>
    /// <param name="json">One liquid or a list, in the format of the incompressible fluids of CoolProp.</param>
    /// <exception cref="InvalidFluidDataException">The text cannot be read; the message says where.</exception>
    public static IReadOnlyList<IncompressibleLiquid> Read(string json) => LiquidLibrary.Read(json);

    /// <summary>Creates a model of the liquid with a fixed composition.</summary>
    /// <param name="fraction">
    /// The concentration of a solution, by mass, volume or mole as <see cref="Basis"/> says. It must be between
    /// <see cref="MinimumFraction"/> and <see cref="MaximumFraction"/>. A pure liquid needs none and ignores it.
    /// </param>
    /// <param name="options">Settings, or null for those of CoolProp 8.1.0.</param>
    /// <exception cref="OutOfRangeException">
    /// The concentration of a solution is missing or outside of its range.
    /// </exception>
    public IncompressibleModel CreateModel(double? fraction = null, IncompressibleOptions? options = null)
    {
        IncompressibleModel model = CreateModelUnchecked(fraction ?? double.NaN, options);
        model.RequireEquations();
        return model;
    }

    /// <summary>
    /// Creates a model that may have an impossible concentration. It knows the limits of the solution, but refuses to
    /// calculate states.
    /// </summary>
    internal IncompressibleModel CreateModelUnchecked(double fraction, IncompressibleOptions? options = null) =>
        new(this, _data, fraction, options ?? IncompressibleOptions.Default, ReferencePoint.Default);

    /// <summary>Name and description.</summary>
    public override string ToString() => $"{Name}: {Description}";

    /// <summary>A class of its own, so that the files are not read before the list is needed.</summary>
    private static class AllShipped
    {
        public static readonly IReadOnlyList<IncompressibleLiquid> List =
            Array.AsReadOnly(LiquidLibrary.Shipped.All.ToArray());
    }
}
