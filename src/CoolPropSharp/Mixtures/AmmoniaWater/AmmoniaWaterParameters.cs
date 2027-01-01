using System.Collections.Immutable;
using CoolPropSharp.Helmholtz;
using CoolPropSharp.Mixtures.MultiFluid;

namespace CoolPropSharp.Mixtures.AmmoniaWater;

/// <summary>The numbers in the <see cref="AmmoniaWaterEquation"/>, with the symbols of its publication.</summary>
internal sealed record AmmoniaWaterParameters
{
    private static readonly Lazy<AmmoniaWaterParameters> s_published = new(AmmoniaWaterReader.Read);

    /// <summary>The published values.</summary>
    public static AmmoniaWaterParameters Published => s_published.Value;

    /// <summary>The equation of pure water.</summary>
    public required MultiFluidComponent Water { get; init; }

    /// <summary>The equation of pure ammonia.</summary>
    public required MultiFluidComponent Ammonia { get; init; }

    /// <summary>alphar_1, alphar_2 and alphar_3, each with the function of the composition that multiplies it.</summary>
    public required ImmutableArray<(MixingFunction Factor, HelmholtzEnergy Energy)> Departures { get; init; }

    /// <summary>k_T.</summary>
    public required double TemperatureFactor { get; init; }

    /// <summary>x·(1 - x^alpha).</summary>
    public required MixingFunction TemperatureFunction { get; init; }

    /// <summary>k_V.</summary>
    public required double VolumeFactor { get; init; }

    /// <summary>x·(1 - x^beta).</summary>
    public required MixingFunction VolumeFunction { get; init; }

    /// <summary>
    /// The end of the range for which the equation was made, in Pa. Searches go further, up to the limit of the pure components.
    /// While they vary the temperature at a constant density, they often pass states with a much higher pressure.
    /// </summary>
    public required double HighestPressure { get; init; }
}
