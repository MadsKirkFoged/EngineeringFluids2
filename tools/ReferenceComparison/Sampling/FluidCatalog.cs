using ReferenceComparison.Libraries;
using ReferenceComparison.Suites;

namespace ReferenceComparison.Sampling;

/// <summary>
/// The names of everything that can be compared. The name tells which suites have questions about a fluid.
/// </summary>
internal static class FluidCatalog
{
    /// <summary>
    /// Stands for humid air, which has a function of its own instead of a name. Questions about it need a pressure in
    /// addition to two other inputs.
    /// </summary>
    public const string HumidAir = "HumidAir";

    /// <summary>The two special models of water are compared when water is, so they are not listed here.</summary>
    public const string Water = "Water";

    private const string LiquidPrefix = "INCOMP::";

    private static readonly string[] s_pureLiquids = Names("incompressible_list_pure");

    /// <summary>
    /// All pure fluids and blends, all incompressible liquids, humid air, and everything that PC-SAFT describes.
    /// </summary>
    public static string[] All =>
    [
        .. Names("FluidsList"),
        .. s_pureLiquids.Concat(Names("incompressible_list_solution")).Select(name => LiquidPrefix + name),
        HumidAir,
        .. PcSaftSuite.Names,
    ];

    /// <summary>Whether a name, with or without a concentration, belongs to an incompressible liquid.</summary>
    public static bool IsLiquid(string name) => name.StartsWith(LiquidPrefix, StringComparison.Ordinal);

    /// <summary>Whether a liquid has no concentration.</summary>
    public static bool IsPureLiquid(string name) => s_pureLiquids.Contains(name[LiquidPrefix.Length..]);

    public static bool IsHumidAir(string name) => name == HumidAir;

    public static bool IsWater(string name) => name == Water;

    /// <summary>Whether a fluid is described by an equation of state for all its phases.</summary>
    public static bool IsOrdinary(string name) => !IsLiquid(name) && !IsHumidAir(name) && !PcSaftSuite.Covers(name);

    /// <exception cref="OriginalCoolPropException">The original does not know the limits of the fluid.</exception>
    public static FluidUnderTest Load(string name) =>
        IsLiquid(name) ? LoadLiquid(name)
        : IsHumidAir(name) ? HumidAirUnderTest
        : PcSaftSuite.Covers(name) ? PcSaftSuite.Load(name)
        : FluidUnderTest.Load(name);

    /// <summary>Humid air is judged on its own. Only its range matters.</summary>
    private static FluidUnderTest HumidAirUnderTest => FluidUnderTest.Load("Air") with
    {
        Name = HumidAir,
        MinimumTemperature = 130,
        MaximumTemperature = 623.15,
        MaximumPressure = 1e7,
    };

    /// <summary>
    /// These liquids have no molar mass and no critical point, so the values for them are only typical sizes: with
    /// them, an energy close to zero is compared with 600 kJ/kg, and an entropy with 2 kJ/(kg K).
    /// </summary>
    private static FluidUnderTest LoadLiquid(string name) => new()
    {
        Name = name,
        IsPseudoPure = false,
        MolarMass = 1,
        GasConstant = 2000,
        CriticalTemperature = 300,
        CriticalPressure = 1e7,
        CriticalMolarDensity = 1000,
        MinimumTemperature = OriginalCoolProp.Props1SI(name, "T_min"),
        MaximumTemperature = OriginalCoolProp.Props1SI(name, "T_max"),
        MaximumPressure = 1e8,
    };

    private static string[] Names(string list) => OriginalCoolProp.GlobalInformation(list).Split(',');
}
