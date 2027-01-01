namespace CoolPropSharp.Tests.PureFluids;

/// <summary>
/// The usual symbols of thermodynamics as short names for properties. Tests with many states are easier to read with
/// them. All quantities are per mole.
/// </summary>
internal static class Symbols
{
    public const Property T = Property.Temperature;
    public const Property P = Property.Pressure;
    public const Property Q = Property.MolarQuality;
    public const Property Rho = Property.MolarDensity;
    public const Property H = Property.MolarEnthalpy;
    public const Property S = Property.MolarEntropy;
    public const Property U = Property.MolarInternalEnergy;
}
