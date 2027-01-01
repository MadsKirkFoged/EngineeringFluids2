using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Data.Reading;
using CoolPropSharp.Helmholtz;
using CoolPropSharp.Helmholtz.Residual;
using CoolPropSharp.Mixtures.MultiFluid;

namespace CoolPropSharp.Mixtures.AmmoniaWater;

/// <summary>Reads <c>data/mixtures/ammonia_water.json</c>.</summary>
internal static class AmmoniaWaterReader
{
    /// <summary>
    /// In Pa. The equation has no lowest pressure, but <see cref="MixtureLimits"/> needs a positive one. Searches start at a higher
    /// pressure anyway.
    /// </summary>
    private const double LowestPressure = 1;

    public static AmmoniaWaterParameters Read()
    {
        const string File = "ammonia_water.json";
        DataNode node = DataNode.ParseAll(DataArchive.ReadText($"mixtures/{File}"), File).Single();
        DataNode ammonia = node.Child("ammonia");
        DataNode reducing = node.Child("reducing");
        FluidData water = FluidLibrary.Shipped.Find("Water");
        return new AmmoniaWaterParameters
        {
            // The equation of pure water is the one that is used everywhere here, IAPWS-95.
            Water = CreateComponent(water, node.Child("water"), node, water.EquationOfState.ResidualTerms),

            // That of ammonia is older than the one that is used elsewhere: Tillner-Roth, Harms-Watzenberg and Baehr, 1993.
            Ammonia = CreateComponent(
                FluidLibrary.Shipped.Find("Ammonia"),
                ammonia,
                node,
                HelmholtzTermReader.ReadResidualTerms(ammonia.Children("alphar"))),
            Departures = ReadDepartures(node.Child("departure")),
            TemperatureFactor = reducing.Number("k_T"),
            TemperatureFunction = new MixingFunction(1, reducing.Number("alpha")),
            VolumeFactor = reducing.Number("k_V"),
            VolumeFunction = new MixingFunction(1, reducing.Number("beta")),
            HighestPressure = node.Number("highest_pressure"),
        };
    }

    /// <summary>In the file, each term of the departure has the power of x that stands in front of it.</summary>
    private static ImmutableArray<(MixingFunction Factor, HelmholtzEnergy Energy)> ReadDepartures(DataNode node)
    {
        double gamma = node.Number("gamma");
        var terms = node.Rows(
            row => (PowerOfX: row["power_of_x"],
                Term: ExponentialCoefficients.WithDensityDecay(row["n"], row["d"], row["t"], row["l"])),
            "n", "d", "t", "l", "power_of_x");
        return
        [
            .. terms.GroupBy(term => term.PowerOfX).Select(group => (
                new MixingFunction(1 + group.Key, gamma),
                new HelmholtzEnergy([new ExponentialTerm([.. group.Select(term => term.Term)])]))),
        ];
    }

    private static MultiFluidComponent CreateComponent(
        FluidData fluid, DataNode component, DataNode mixture, ImmutableArray<HelmholtzTermData> residual)
    {
        double temperature = component.Number("critical_temperature");
        double molarMass = component.Number("molar_mass");
        double density = component.Number("critical_mass_density") / molarMass;
        var usual = MultiFluidComponent.Create(fluid);
        return usual with
        {
            // A mixture has no triple point but a line, see TripleLine. The average of both would be up to 80 K too high.
            Description = usual.Description with { MolarMass = molarMass, TripleTemperature = null, TriplePressure = null },
            GasConstant = mixture.Number("gas_constant"),
            ReducingTemperature = temperature,
            ReducingDensity = density,
            Residual = HelmholtzEnergyFactory.Create(residual, temperature),
            IdealGas = ReadIdealGas(component, mixture.Child("ideal_gas_reducing"), temperature, density),
            Limits = new MixtureLimits(
                usual.Limits.MinimumTemperature,
                mixture.Number("highest_temperature"),
                LowestPressure,
                usual.Limits.MaximumPressure),
        };
    }

    /// <summary>
    /// The published ideal-gas part of both substances depends on 500 K / T and rho / (15000 mol/m³). This makes it a
    /// function of the variables of the component.
    /// </summary>
    private static HelmholtzEnergy ReadIdealGas(DataNode component, DataNode reducing, double temperature, double density)
    {
        double commonTemperature = reducing.Number("temperature");
        HelmholtzEnergy published = HelmholtzEnergyFactory.Create(
            HelmholtzTermReader.ReadIdealGasTerms(component.Children("alpha0")), commonTemperature);
        return new HelmholtzEnergy([new RescaledTerm(
            published, 1, commonTemperature / temperature, density / reducing.Number("molar_density"))]);
    }
}
