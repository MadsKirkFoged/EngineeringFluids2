namespace CoolPropSharp.Mixtures.Transport;

/// <summary>A method that calculates the viscosity and the thermal conductivity of a mixture in one phase.</summary>
internal interface IMixtureTransport
{
    /// <summary>Returns the viscosity in Pa·s.</summary>
    /// <exception cref="PropertyNotAvailableException">Something that the method needs is not known for a component.</exception>
    double ViscosityAt(MixtureTransportState state);

    /// <summary>Returns the thermal conductivity in W/(m·K).</summary>
    /// <inheritdoc cref="ViscosityAt" path="/exception"/>
    double ConductivityAt(MixtureTransportState state);
}
