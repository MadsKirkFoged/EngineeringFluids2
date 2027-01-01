namespace CoolPropSharp.Saturation;

/// <summary>
/// The melting equation p = p0 + a ln(T / T0). It says that the melting temperature rises exponentially with pressure.
/// </summary>
internal sealed class LogarithmicMeltingPart(
    double referenceTemperature, double referencePressure, double coefficient, double startTemperature, double endTemperature)
    : MeltingLinePart(startTemperature, endTemperature)
{
    /// <inheritdoc/>
    public override double PressureAt(double temperature) =>
        referencePressure + (coefficient * Math.Log(temperature / referenceTemperature));
}
