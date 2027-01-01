namespace CoolPropSharp;

/// <summary>There is no property with the requested name, or the text of a derivative could not be read.</summary>
public sealed class UnknownPropertyException(string message) : FluidPropertyException(message);
