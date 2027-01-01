namespace CoolPropSharp;

/// <summary>A fluid data file, or a fluid added by the user, is incomplete or contradicts itself.</summary>
public sealed class InvalidFluidDataException(string message, Exception? cause = null)
    : FluidPropertyException(message, cause);
