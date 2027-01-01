using System.Collections.Immutable;

namespace CoolPropSharp.Tables.Surfaces;

/// <summary>
/// A pair of properties from which tables find all others. All are per kilogram.
/// </summary>
/// <param name="Name">For file names and messages.</param>
/// <param name="Primary">The first coordinate. The borders of all regions are functions of it.</param>
/// <param name="Secondary">The second coordinate.</param>
/// <param name="Tabulated">
/// The properties that have a table. When the source cannot give one of them at a node, it is not asked for those that
/// follow, so the order matters.
/// </param>
internal sealed record SurfaceKind(
    string Name, Property Primary, Property Secondary, ImmutableArray<Property> Tabulated)
{
    /// <summary>The properties at the end of each list. Not every fluid has the last two.</summary>
    private static readonly ImmutableArray<Property> s_common =
        [Property.MassInternalEnergy, Property.SpeedOfSound, Property.Viscosity, Property.ThermalConductivity];

    /// <summary>For states given by pressure and temperature.</summary>
    public static SurfaceKind PressureTemperature { get; } = new(
        nameof(PressureTemperature), Property.Pressure, Property.Temperature,
        [Property.MassDensity, Property.MassEnthalpy, Property.MassEntropy, .. s_common]);

    /// <summary>For states given by pressure and enthalpy.</summary>
    public static SurfaceKind PressureEnthalpy { get; } = new(
        nameof(PressureEnthalpy), Property.Pressure, Property.MassEnthalpy,
        [Property.MassDensity, Property.Temperature, Property.MassEntropy, .. s_common]);

    /// <summary>For states given by pressure and entropy.</summary>
    public static SurfaceKind PressureEntropy { get; } = new(
        nameof(PressureEntropy), Property.Pressure, Property.MassEntropy,
        [Property.MassDensity, Property.Temperature, Property.MassEnthalpy, .. s_common]);

    /// <summary>For states given by temperature and density.</summary>
    public static SurfaceKind TemperatureDensity { get; } = new(
        nameof(TemperatureDensity), Property.Temperature, Property.MassDensity,
        [Property.Pressure, Property.MassEnthalpy, Property.MassEntropy, .. s_common]);

    /// <summary>All kinds.</summary>
    public static ImmutableArray<SurfaceKind> All { get; } =
        [PressureTemperature, PressureEnthalpy, PressureEntropy, TemperatureDensity];

    /// <summary>
    /// Whether the logarithm of a property is tabulated. These properties span several decades.
    /// </summary>
    public static bool IsLogarithmic(Property property) =>
        property is Property.MassDensity or Property.Pressure or Property.Viscosity or Property.ThermalConductivity;

    /// <summary>Returns the kind that a pair of properties belongs to, or null.</summary>
    public static SurfaceKind? Find(Property a, Property b) => All.FirstOrDefault(
        kind => (kind.Primary, kind.Secondary) == (a, b) || (kind.Primary, kind.Secondary) == (b, a));

    /// <summary>Its name.</summary>
    public override string ToString() => Name;
}
