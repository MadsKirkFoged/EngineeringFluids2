namespace CoolPropSharp.Mixtures.AmmoniaWater;

/// <summary>
/// The temperature at which the first solid forms when a boiling mixture of ammonia and water is cooled. It is the lower limit
/// of the equation.
/// </summary>
/// <remarks>
/// IAPWS G4-01(2001), equation 9. The line has four parts, because four different solids can form: ice, two compounds of
/// ammonia and water, and solid ammonia.
/// </remarks>
internal static class TripleLine
{
    /// <summary>Returns the temperature in K for the mole fraction x of ammonia in the liquid.</summary>
    public static double TemperatureAt(double x) => x switch
    {
        <= 0.33367 => 273.16 * (1 - 0.3439823 * x - 1.3274271 * x * x - 274.973 * Math.Pow(x, 7)),
        <= 0.58396 => 193.549 * (1 - 4.987368 * Math.Pow(x - 0.5, 2)),
        <= 0.81473 => 194.380 * (1 - 4.886151 * Math.Pow(x - 2.0 / 3, 2) + 10.37298 * Math.Pow(x - 2.0 / 3, 3)),
        _ => 195.495 * (1 - 0.323998 * (1 - x) - 15.87560 * Math.Pow(1 - x, 4)),
    };
}
