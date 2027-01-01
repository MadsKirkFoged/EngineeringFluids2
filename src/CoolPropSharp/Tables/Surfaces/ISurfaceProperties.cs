namespace CoolPropSharp.Tables.Surfaces;

/// <summary>
/// The properties of the fluid at one condition. There is one implementation for each place they come from.
/// </summary>
internal interface ISurfaceProperties
{
    /// <summary>In K.</summary>
    double Temperature { get; }

    /// <summary>In Pa.</summary>
    double Pressure { get; }

    /// <summary>In kg/m³.</summary>
    double Density { get; }

    /// <summary>From 0 to 1, or null in a single phase.</summary>
    double? Quality { get; }

    Phase Phase { get; }

    /// <summary>Returns another property.</summary>
    /// <param name="property">A property per kilogram, if it exists in this form.</param>
    /// <exception cref="PropertyNotAvailableException">It is not known.</exception>
    double this[Property property] { get; }
}

/// <summary>A single phase, interpolated in tables.</summary>
/// <param name="source">The model behind the tables.</param>
/// <param name="kind">Says which two properties were given.</param>
/// <param name="primary">Value of the first one.</param>
/// <param name="secondary">Value of the second one.</param>
/// <param name="point">The point on the surface that belongs to them.</param>
/// <param name="knownPressure">The pressure in Pa where it is known better than from the tables, otherwise null.</param>
internal sealed class TabulatedProperties(
    SurfaceSource source,
    SurfaceKind kind,
    double primary,
    double secondary,
    SurfacePoint point,
    double? knownPressure) : ISurfaceProperties
{
    /// <inheritdoc/>
    public double Temperature => this[Property.Temperature];

    /// <inheritdoc/>
    public double Pressure => this[Property.Pressure];

    /// <inheritdoc/>
    public double Density => this[Property.MassDensity];

    /// <inheritdoc/>
    public double? Quality => null;

    /// <inheritdoc/>
    public Phase Phase => source.PhaseOf(Temperature, Pressure, Density);

    /// <inheritdoc/>
    public double this[Property property]
    {
        get
        {
            if (property == kind.Primary)
            {
                return primary;
            }

            if (property == kind.Secondary)
            {
                return secondary;
            }

            if (property == Property.Pressure && knownPressure is { } pressure)
            {
                return pressure;
            }

            return point.Has(property)
                ? point[property]
                : throw new PropertyNotAvailableException(
                    $"The tables of {source.Model.Name} do not contain {property}. The equations themselves may "
                    + $"provide it: use \"{source.Name}::{source.Model.Name}\".");
        }
    }
}

/// <summary>Liquid and vapour in equilibrium. No tables are needed for them.</summary>
/// <param name="pair">The two phases.</param>
/// <param name="quality">Mass of the vapour divided by the total mass.</param>
internal sealed class BoilingProperties(SaturatedPair pair, double quality) : ISurfaceProperties
{
    /// <inheritdoc/>
    public double Temperature => Mix(pair.Liquid.Temperature, pair.Vapour.Temperature);

    /// <inheritdoc/>
    public double Pressure => Mix(pair.Liquid.Pressure, pair.Vapour.Pressure);

    /// <inheritdoc/>
    public double Density => 1 / Mix(1 / pair.Liquid.Density, 1 / pair.Vapour.Density);

    /// <inheritdoc/>
    public double? Quality => quality;

    /// <inheritdoc/>
    public Phase Phase => Phase.TwoPhase;

    private double Enthalpy => Mix(pair.Liquid.Enthalpy, pair.Vapour.Enthalpy);

    /// <inheritdoc/>
    public double this[Property property] => property switch
    {
        Property.MassEnthalpy => Enthalpy,
        Property.MassEntropy => Mix(pair.Liquid.Entropy, pair.Vapour.Entropy),
        Property.MassInternalEnergy => Enthalpy - Pressure / Density,
        _ => throw new PropertyNotAvailableException(
            $"Tables do not provide {property} for a boiling fluid (vapour quality {quality}). They have only density, "
            + $"enthalpy, entropy and internal energy there."),
    };

    /// <summary>In this form a value that is the same for both phases is not changed by rounding.</summary>
    private double Mix(double liquid, double vapour) => liquid + quality * (vapour - liquid);
}

/// <summary>A state next to the critical point, calculated by a model.</summary>
/// <param name="state">The state of the model.</param>
internal sealed class ModelProperties(FluidState state) : ISurfaceProperties
{
    /// <inheritdoc/>
    public double Temperature => state.Temperature;

    /// <inheritdoc/>
    public double Pressure => state.Pressure;

    /// <inheritdoc/>
    public double Density => state.MassDensity;

    /// <inheritdoc/>
    public double? Quality => state.VapourQuality;

    /// <inheritdoc/>
    public Phase Phase => state.Phase;

    /// <inheritdoc/>
    public double this[Property property] => state[property];
}
