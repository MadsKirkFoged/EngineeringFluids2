namespace CoolPropSharp;

/// <summary>Base class of every error this library reports about a property calculation.</summary>
public abstract class FluidPropertyException(string message, Exception? cause = null) : Exception(message, cause);

/// <summary>
/// There is no fluid, mixture or model with the requested name, or the fluid string cannot be read.
/// </summary>
public sealed class UnknownFluidException(string message) : FluidPropertyException(message)
{
    internal UnknownFluidException(InvariantText message)
        : this(message.ToString())
    {
    }
}

/// <summary>
/// The kind of model that a fluid string or a program asks for does not exist here, or it cannot do what is wanted. Examples are
/// "REFPROP::Water", tables of a mixture, and the reference state of an incompressible liquid.
/// </summary>
public sealed class UnsupportedModelException(string message) : FluidPropertyException(message)
{
    internal UnsupportedModelException(InvariantText message)
        : this(message.ToString())
    {
    }
}

/// <summary>The model cannot calculate a state from the two properties that were given.</summary>
public sealed class UnsupportedInputException(string message) : FluidPropertyException(message)
{
    internal UnsupportedInputException(InvariantText message)
        : this(message.ToString())
    {
    }
}

/// <summary>An input lies outside the range in which the equations are valid.</summary>
public sealed class OutOfRangeException(string message) : FluidPropertyException(message)
{
    internal OutOfRangeException(InvariantText message)
        : this(message.ToString())
    {
    }
}

/// <summary>The model does not provide the property, or the property has no meaning in this state.</summary>
public sealed class PropertyNotAvailableException(string message) : FluidPropertyException(message)
{
    internal PropertyNotAvailableException(InvariantText message)
        : this(message.ToString())
    {
    }
}

/// <summary>The input is valid, but no state with these properties could be found.</summary>
public class SolutionNotFoundException(string message, Exception? cause = null)
    : FluidPropertyException(message, cause)
{
    internal SolutionNotFoundException(InvariantText message, Exception? cause = null)
        : this(message.ToString(), cause)
    {
    }
}

/// <summary>
/// Several states match the input, for example two temperatures with the same saturated-vapour enthalpy.
/// </summary>
public sealed class AmbiguousStateException(string message) : SolutionNotFoundException(message)
{
    internal AmbiguousStateException(InvariantText message)
        : this(message.ToString())
    {
    }
}
