namespace CoolPropSharp.Tables.Surfaces;

/// <summary>Asks a model for each saturated state.</summary>
internal sealed class ModelSaturation(FluidModel model) : ISaturation
{
    /// <inheritdoc/>
    public SaturatedPair? AtPressure(double pressure) => Find(Property.Pressure, pressure);

    /// <inheritdoc/>
    public SaturatedPair? AtTemperature(double temperature) => Find(Property.Temperature, temperature);


    private SaturatedPair? Find(Property property, double value)
    {
        try
        {
            FluidState liquid = model.StateAt(property, value, Property.MassQuality, 0);
            FluidState vapour = model.StateAt(property, value, Property.MassQuality, 1);
            return new SaturatedPair(SaturatedPhase.Of(liquid), SaturatedPhase.Of(vapour));
        }
        catch (FluidPropertyException)
        {
            return null;
        }
    }
}
