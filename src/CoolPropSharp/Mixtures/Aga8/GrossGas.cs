namespace CoolPropSharp.Mixtures.Aga8;

/// <summary>
/// A natural gas as the GROSS equation sees it: nitrogen, carbon dioxide and one equivalent hydrocarbon, which stands for
/// everything else.
/// </summary>
/// <remarks>Units are those of the publication: L, mol, K, kPa, g and kJ.</remarks>
/// <param name="HeatingValue">Gross heating value of the equivalent hydrocarbon as an ideal gas at 25 °C, in kJ/mol.</param>
/// <param name="Nitrogen">Mole fraction.</param>
/// <param name="CarbonDioxide">Mole fraction.</param>
/// <param name="MolarMass">Of the whole gas, in g/mol.</param>
internal sealed record GrossGas(double HeatingValue, double Nitrogen, double CarbonDioxide, double MolarMass)
{
    private const double TemperatureOfHeatingValues = 298.15;
    private const int MaximumIterations = 100;

    private static GrossTables Tables => GrossTables.Published;

    /// <summary>Mole fraction of the equivalent hydrocarbon.</summary>
    public double Hydrocarbon => 1 - Nitrogen - CarbonDioxide;

    /// <summary>The second virial coefficient in L/mol and the third in L²/mol².</summary>
    /// <param name="temperature">In K.</param>
    /// <exception cref="OutOfRangeException">The mixing rules cannot be used.</exception>
    public (double Second, double Third) VirialsAt(double temperature) => (SecondAt(temperature), ThirdAt(temperature));

    /// <summary>1 + B·p/(R·T), which is accurate at atmospheric pressure.</summary>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In kPa.</param>
    public double CompressibilityAtLowPressure(double temperature, double pressure) =>
        1 + SecondAt(temperature) * pressure / (Tables.GasConstant * temperature);

    /// <summary>Density divided by that of dry air at the same conditions.</summary>
    /// <param name="reference">The conditions at which it is measured.</param>
    public double RelativeDensityAt(ReferenceConditions reference)
    {
        (double temperature, double pressure) = Metering(reference);
        return MolarMass * CompressibilityOfAir(temperature, pressure)
            / (Tables.MolarMassOfAir * CompressibilityAtLowPressure(temperature, pressure));
    }

    /// <summary>Gross heating value of the real gas in MJ/m³.</summary>
    /// <param name="reference">The conditions to which it refers.</param>
    public double VolumetricHeatingValueAt(ReferenceConditions reference)
    {
        (double temperature, double pressure) = Metering(reference);
        return HeatingValue * Hydrocarbon * pressure
            / (CompressibilityAtLowPressure(temperature, pressure) * Tables.GasConstant * temperature
                * CombustionFactor(reference));
    }

    /// <summary>
    /// Method 1: finds the gas from its heating value and relative density. The nitrogen follows from the molar mass.
    /// </summary>
    /// <param name="volumetricHeatingValue">Gross heating value of the real gas in MJ/m³.</param>
    /// <param name="relativeDensity">Density divided by that of dry air.</param>
    /// <param name="carbonDioxide">Mole fraction.</param>
    /// <param name="reference">The conditions to which heating value and density refer.</param>
    /// <exception cref="OutOfRangeException">No gas has these properties.</exception>
    public static GrossGas FromHeatingValue(
        double volumetricHeatingValue, double relativeDensity, double carbonDioxide, ReferenceConditions reference)
    {
        (double temperature, double pressure) = Metering(reference);
        double perIdealMole = Tables.GasConstant * temperature / pressure * volumetricHeatingValue
            * CombustionFactor(reference);

        return FindGas(reference, relativeDensity, (molarMass, compressibility) =>
        {
            // The heating value per mole of the whole gas, and the balance of the masses of the three parts.
            double heatingValue = compressibility * perIdealMole;
            double hydrocarbon = (molarMass + (carbonDioxide - 1) * Tables.MolarMassOfNitrogen
                    - carbonDioxide * Tables.MolarMassOfCarbonDioxide - Tables.MolarMassPerHeatingValue * heatingValue)
                / (Tables.MolarMassOffset - Tables.MolarMassOfNitrogen);
            return new GrossGas(heatingValue / hydrocarbon, 1 - hydrocarbon - carbonDioxide, carbonDioxide, molarMass);
        });
    }

    /// <summary>Method 2: finds the gas from its relative density and its nitrogen and carbon dioxide.</summary>
    /// <param name="relativeDensity">Density divided by that of dry air.</param>
    /// <param name="nitrogen">Mole fraction.</param>
    /// <param name="carbonDioxide">Mole fraction.</param>
    /// <param name="reference">The conditions to which the density refers.</param>
    /// <exception cref="OutOfRangeException">No gas has these properties.</exception>
    public static GrossGas FromNitrogen(
        double relativeDensity, double nitrogen, double carbonDioxide, ReferenceConditions reference) =>
        FindGas(reference, relativeDensity, (molarMass, _) =>
        {
            double molarMassOfHydrocarbon =
                (molarMass - nitrogen * Tables.MolarMassOfNitrogen - carbonDioxide * Tables.MolarMassOfCarbonDioxide)
                / (1 - nitrogen - carbonDioxide);
            double heatingValue = (molarMassOfHydrocarbon - Tables.MolarMassOffset) / Tables.MolarMassPerHeatingValue;
            return new GrossGas(heatingValue, nitrogen, carbonDioxide, molarMass);
        });

    /// <summary>
    /// The relative density gives the molar mass, if the compressibility at the place of the measurement is known. This is
    /// close to 1, and repeating the calculation a few times finds it.
    /// </summary>
    private static GrossGas FindGas(
        ReferenceConditions reference, double relativeDensity, Func<double, double, GrossGas> gasOf)
    {
        const double Accuracy = 1e-14;
        (double temperature, double pressure) = Metering(reference);
        double massAtOne = relativeDensity * Tables.MolarMassOfAir / CompressibilityOfAir(temperature, pressure);

        double compressibility = 1;
        for (int i = 0; i < MaximumIterations; i++)
        {
            GrossGas gas = gasOf(massAtOne * compressibility, compressibility);
            ThrowIfImpossible(gas);
            double next = gas.CompressibilityAtLowPressure(temperature, pressure);
            if (Math.Abs(next - compressibility) <= Accuracy)
            {
                return gas;
            }

            compressibility = next;
        }

        throw new SolutionNotFoundException("No gas with this heating value and relative density was found.");
    }

    /// <summary>A comparison with "not", so that a NaN is refused as well.</summary>
    private static void ThrowIfImpossible(GrossGas gas)
    {
        if (!(gas is { Nitrogen: >= 0, CarbonDioxide: >= 0, Hydrocarbon: > 0, HeatingValue: > 0 }))
        {
            throw new OutOfRangeException(
                $"No natural gas has these properties. It would need mole fractions of {gas.Nitrogen} nitrogen, "
                + $"{gas.CarbonDioxide} carbon dioxide and {gas.Hydrocarbon} hydrocarbons with {gas.HeatingValue} kJ/mol.");
        }
    }

    private double SecondAt(double temperature)
    {
        double hydrocarbon = Tables.HydrocarbonSecond.At(temperature, HeatingValue);
        double nitrogen = Tables.NitrogenSecond.At(temperature);
        double carbonDioxide = Tables.CarbonDioxideSecond.At(temperature);

        // Equations of the publication for unlike molecules.
        double withNitrogen = (0.72 + 1.875e-5 * Square(320 - temperature)) * (hydrocarbon + nitrogen) / 2;
        double withCarbonDioxide = -0.865 * RootOf(hydrocarbon * carbonDioxide, temperature);
        return Square(Hydrocarbon) * hydrocarbon + Square(Nitrogen) * nitrogen + Square(CarbonDioxide) * carbonDioxide
            + 2 * Hydrocarbon * (Nitrogen * withNitrogen + CarbonDioxide * withCarbonDioxide)
            + 2 * Nitrogen * CarbonDioxide * Tables.NitrogenCarbonDioxideSecond.At(temperature);
    }

    private double ThirdAt(double temperature)
    {
        (double x, double y, double z) = (Hydrocarbon, Nitrogen, CarbonDioxide);
        double hydrocarbon = Tables.HydrocarbonThird.At(temperature, HeatingValue);
        double nitrogen = Tables.NitrogenThird.At(temperature);
        double carbonDioxide = Tables.CarbonDioxideThird.At(temperature);

        // Each is a geometric mean times a factor of the publication.
        double a = CubeRootOf(hydrocarbon, temperature);
        double b = CubeRootOf(nitrogen, temperature);
        double c = CubeRootOf(carbonDioxide, temperature);
        double nitrogenFactor = 0.92 + 0.0013 * (temperature - 270);
        return x * x * x * hydrocarbon + y * y * y * nitrogen + z * z * z * carbonDioxide
            + 3 * x * y * nitrogenFactor * a * b * (x * a + y * b)
            + 3 * x * z * 0.92 * a * c * (x * a + z * c)
            + 6 * x * y * z * 1.1 * a * b * c
            + 3 * y * y * z * Tables.NitrogenNitrogenCarbonDioxideThird.At(temperature)
            + 3 * y * z * z * Tables.NitrogenCarbonDioxideCarbonDioxideThird.At(temperature);
    }

    private double RootOf(double value, double temperature) => value >= 0 ? Math.Sqrt(value) : throw NotUsable(temperature);

    private double CubeRootOf(double value, double temperature) => value >= 0 ? Math.Cbrt(value) : throw NotUsable(temperature);

    private OutOfRangeException NotUsable(double temperature) => new(
        $"The GROSS equation cannot be used at {temperature} K for hydrocarbons with {HeatingValue} kJ/mol.");

    private static double CompressibilityOfAir(double temperature, double pressure) =>
        1 + Tables.AirSecond.At(temperature) * pressure / (Tables.GasConstant * temperature);

    /// <summary>The heating value at 25 °C divided by that at another temperature of the combustion.</summary>
    private static double CombustionFactor(ReferenceConditions reference) =>
        1 + Tables.HeatingValuePerTemperature * (reference.CombustionTemperature - TemperatureOfHeatingValues);

    /// <summary>Temperature in K and pressure in kPa.</summary>
    private static (double Temperature, double Pressure) Metering(ReferenceConditions reference) =>
        (reference.MeteringTemperature, reference.MeteringPressure / 1000);

    private static double Square(double x) => x * x;
}
