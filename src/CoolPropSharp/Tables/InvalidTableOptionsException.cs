namespace CoolPropSharp;

/// <summary>
/// The options of a table are wrong or cannot be read, or the folder for its files cannot be used. This has nothing to do with
/// the fluid.
/// </summary>
public sealed class InvalidTableOptionsException(string message, Exception? cause = null)
    : FluidPropertyException(message, cause)
{
    internal InvalidTableOptionsException(InvariantText message, Exception? cause = null)
        : this(message.ToString(), cause)
    {
    }
}
