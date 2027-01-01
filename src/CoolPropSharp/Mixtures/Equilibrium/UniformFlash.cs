using CoolPropSharp.Numerics;

namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>
/// Finds states of a mixture that is assumed to be uniform. Whether it would rather split into two phases is not tested.
/// </summary>
/// <param name="mixture">The equation for the composition of the mixture.</param>
/// <param name="usualTemperature">In K. A temperature at which the mixture is certainly a fluid.</param>
internal sealed class UniformFlash(IMixtureAtComposition mixture, double usualTemperature)
{
    /// <summary>
    /// The largest error of an energy, relative to its value plus 1 J/mol or 1 J/(mol·K). At a jump of the density, a search
    /// ends with a larger one.
    /// </summary>
    private const double Tolerance = 1e-8;

    /// <summary>In mol/m³. Energies do not change any more in an even thinner gas.</summary>
    private const double ThinnestGas = 1e-10;

    /// <summary>
    /// The lowest temperature in K at which a state is searched. A mixture can be liquid far below the average of the triple
    /// points.
    /// </summary>
    public double LowestTemperature { get; } =
        mixture.Equation.EndOfPositiveHeatCapacity(usualTemperature, 0.7 * mixture.Limits.MinimumTemperature);

    /// <summary>
    /// The highest temperature in K at which a state is searched. The equations often give reasonable values far above their
    /// range.
    /// </summary>
    public double HighestTemperature { get; } =
        mixture.Equation.EndOfPositiveHeatCapacity(usualTemperature, 1.5 * mixture.Limits.MaximumTemperature);

    /// <param name="equation">The equation of the components.</param>
    /// <param name="composition">The composition of the mixture.</param>
    public static UniformFlash Create(IMixtureEquation equation, Composition composition) => new(
        equation.At(composition), composition.Average(i => equation.Components[i].CriticalTemperature));

    /// <summary>Finds the states with a given temperature and one more property.</summary>
    /// <param name="temperature">In K.</param>
    /// <param name="property">Molar density, enthalpy, entropy or internal energy.</param>
    /// <param name="value">Its value.</param>
    /// <returns>At most two states, a gas and a liquid, in the order of their pressures.</returns>
    /// <remarks>
    /// Enthalpy and internal energy of a liquid fall and then rise with pressure. So two liquids can have the same value. The
    /// one with the lower pressure is returned.
    /// </remarks>
    public IEnumerable<UniformPhase> AtTemperature(double temperature, Property property, double value)
    {
        if (property == Property.MolarDensity)
        {
            return IsPossible(temperature, value) ? [CreatePhase(temperature, value)] : [];
        }

        var search = new RootSearch(
            density => ValueAt(temperature, density, property) - value,
            (density, _) => IsPossible(temperature, density));
        double middle = mixture.DensityBetweenGasAndLiquid;
        return new[] { search.Among(Spread(ThinnestGas, middle)), search.Among(Spread(middle, mixture.HighestDensity)) }
            .OfType<double>()
            .Select(density => CreatePhase(temperature, density));
    }

    /// <summary>
    /// Finds all states with a given temperature and one more property. This takes longer than <see cref="AtTemperature"/>, which
    /// looks for one gas and one liquid only. Below the critical temperature, the curve of a liquid can cross the value twice
    /// within a small range of densities, or once more at a density between gas and liquid where the state means nothing.
    /// </summary>
    /// <param name="temperature">In K.</param>
    /// <param name="property">Molar enthalpy, entropy or internal energy.</param>
    /// <param name="value">Its value.</param>
    /// <returns>The states in the order of their densities. They can lie where a uniform mixture is not stable.</returns>
    public IEnumerable<UniformPhase> AllAtTemperature(double temperature, Property property, double value) =>
        new RootSearch(density => ValueAt(temperature, density, property) - value)
            .AllAmong(DensitiesFrom(ThinnestGas))
            .Where(density => IsPossible(temperature, density))
            .Select(density => CreatePhase(temperature, density));

    /// <summary>Finds the state with a given pressure and one more property.</summary>
    /// <param name="pressure">In Pa.</param>
    /// <param name="property">
    /// Molar density, enthalpy, entropy or internal energy. The density falls with temperature, and the others rise.
    /// </param>
    /// <param name="value">Its value.</param>
    /// <param name="phase">The phase. If it is null, the more stable one of gas and liquid is taken.</param>
    /// <returns>The state, or null if the value lies between that of the liquid and of the gas, or outside of all.</returns>
    public UniformPhase? AtPressure(double pressure, Property property, double value, Phase? phase = null)
    {
        var search = new RootSearch(
            temperature => ValueAt(temperature, DensityAt(temperature), property) - value,
            (_, difference) => Math.Abs(difference) <= Tolerance * (Math.Abs(value) + 1));
        double? found = phase is not null ? search.Among(Spread(HighestTemperature, LowestTemperature))
            : RangeWithoutJump(pressure, property, value) is { } range ? search.Between(range.Cold, range.Warm)
            : null;
        return found is { } root ? new UniformPhase(mixture, root, pressure, DensityAt(root)) : null;

        double DensityAt(double temperature)
        {
            var isotherm = new Isotherm(mixture, temperature);
            return phase is { } imposed ? isotherm.DensityAt(pressure, imposed) : isotherm.StableDensityAt(pressure);
        }
    }

    /// <summary>
    /// Narrows the range of temperatures for a search at constant pressure, until it contains only gas or only liquid. The
    /// property jumps where liquid changes to gas, and a search for a value within this jump would take long.
    /// </summary>
    /// <returns>Two temperatures in K, or null if the value lies within the jump.</returns>
    private (double Cold, double Warm)? RangeWithoutJump(double pressure, Property property, double value)
    {
        const double NarrowRange = 1.001;
        int direction = property == Property.MolarDensity ? -1 : 1;
        (double cold, double warm) = (LowestTemperature, HighestTemperature);
        double? liquid = null; // The densities at both ends, as soon as they are known.
        double? gas = null;
        while (warm / cold > NarrowRange)
        {
            double middle = Math.Sqrt(cold * warm);
            double? density = new Isotherm(mixture, middle).FindStableDensity(pressure);

            // Where the equation has no density for the pressure, the mixture is too cold.
            bool isTooCold = density is not { } known || direction * (ValueAt(middle, known, property) - value) < 0;
            (cold, warm) = isTooCold ? (middle, warm) : (cold, middle);
            (liquid, gas) = isTooCold ? (density, gas) : (liquid, density);
            if (liquid < mixture.DensityBetweenGasAndLiquid || gas > mixture.DensityBetweenGasAndLiquid)
            {
                return (cold, warm);
            }
        }

        // Even the warmer liquid has less than the value, and even the colder gas has more. For the density it is opposite.
        bool isInJump = liquid is { } dense && gas is { } thin
            && direction * (ValueNear(warm, dense) - value) < 0 && direction * (ValueNear(cold, thin) - value) > 0;
        return isInJump ? null : (cold, warm);

        double? ValueNear(double temperature, double guess) =>
            new Isotherm(mixture, temperature).DensityNear(pressure, guess) is { } density
                ? ValueAt(temperature, density, property)
                : null;
    }

    /// <summary>
    /// Finds the state from two properties, neither of which is temperature or pressure. On the way every temperature is
    /// combined with the first property, which is a density or an entropy, because this gives a single density.
    /// </summary>
    /// <param name="first">Molar density or entropy.</param>
    /// <param name="firstValue">Its value.</param>
    /// <param name="second">Molar enthalpy, entropy or internal energy.</param>
    /// <param name="secondValue">Its value.</param>
    /// <returns>The state, or null. It can lie where a uniform mixture is not stable.</returns>
    public UniformPhase? WithoutTemperature(Property first, double firstValue, Property second, double secondValue)
    {
        // At one temperature, several densities can have the same entropy. Where DensityAt changes from one to another, there is a
        // jump instead of a root. The internal energy of a liquid hardly changes at constant entropy, so only a very small
        // tolerance tells such a jump from a root.
        const double RoundingError = 1e-11;
        double tolerance = (first, second) is (Property.MolarEntropy, Property.MolarInternalEnergy) ? RoundingError : Tolerance;
        var search = new RootSearch(
            temperature => ValueAt(temperature, DensityAt(temperature), second) - secondValue,
            (_, difference) => Math.Abs(difference) <= tolerance * (Math.Abs(secondValue) + 1));
        return search.Among(Spread(HighestTemperature, LowestTemperature)) is { } root
            ? CreatePhase(root, DensityAt(root))
            : null;

        double DensityAt(double temperature) => first == Property.MolarDensity
            ? firstValue
            : BracketedRoot.Brent(
                density => ValueAt(temperature, density, first) - firstValue, ThinnestGas, mixture.HighestDensity).Root;
    }

    /// <summary>
    /// Finds all states with a given enthalpy and internal energy. The right densities are those at which p/rho is the difference
    /// of both energies.
    /// </summary>
    /// <param name="enthalpy">In J/mol.</param>
    /// <param name="internalEnergy">In J/mol.</param>
    /// <returns>The states in the order of their densities. They can lie where a uniform mixture is not stable.</returns>
    public IEnumerable<UniformPhase> WithEnergies(double enthalpy, double internalEnergy)
    {
        const double ThinGas = 1e-3; // mol/m³. In an even thinner one, both energies depend on the temperature only.
        double wanted = enthalpy - internalEnergy;
        var search = new RootSearch(
            density => PressureWith(Property.MolarInternalEnergy, internalEnergy, density) / density - wanted,
            (_, difference) => Math.Abs(difference) <= Tolerance * (Math.Abs(enthalpy) + 1));
        return PossiblePhases(Property.MolarInternalEnergy, internalEnergy, search.AllAmong(DensitiesFrom(ThinGas)));
    }

    /// <summary>
    /// Finds all states with a given entropy and internal energy. At constant internal energy, the entropy changes with density in
    /// proportion to the pressure: it falls where the pressure is positive, and rises where it is negative. A cold liquid has almost
    /// no pressure and lies next to such a turn. With these densities among the points, no state is missed between two of them.
    /// </summary>
    /// <param name="entropy">In J/(mol·K).</param>
    /// <param name="internalEnergy">In J/mol.</param>
    /// <returns>The states in the order of their densities. They can lie where a uniform mixture is not stable.</returns>
    public IEnumerable<UniformPhase> WithEntropyAndInternalEnergy(double entropy, double internalEnergy) =>
        Follow(Property.MolarInternalEnergy, internalEnergy, Property.MolarEntropy, entropy);

    /// <summary>
    /// Finds all states with a given entropy and enthalpy. At constant entropy, the enthalpy rises with the density wherever the
    /// mixture resists a fast compression. That holds for each of gas and liquid, but not between them.
    /// </summary>
    /// <param name="entropy">In J/(mol·K).</param>
    /// <param name="enthalpy">In J/mol.</param>
    /// <returns>The states in the order of their densities. They can lie where a uniform mixture is not stable.</returns>
    public IEnumerable<UniformPhase> WithEntropyAndEnthalpy(double entropy, double enthalpy) =>
        Follow(Property.MolarEntropy, entropy, Property.MolarEnthalpy, enthalpy);

    /// <summary>
    /// Keeps one property constant, and follows another one along the density. The densities without pressure are among the points,
    /// because the states of a cold liquid lie close to them.
    /// </summary>
    /// <param name="constant">Molar entropy or internal energy.</param>
    /// <param name="constantValue">Its value.</param>
    /// <param name="wanted">The other property.</param>
    /// <param name="wantedValue">Its value.</param>
    private IEnumerable<UniformPhase> Follow(
        Property constant, double constantValue, Property wanted, double wantedValue)
    {
        double[] densities = [.. DensitiesFrom(ThinnestGas)];
        IEnumerable<double> turns = new RootSearch(density => PressureWith(constant, constantValue, density)).AllAmong(densities);
        var search = new RootSearch(
            density => ValueAt(TemperatureWith(constant, constantValue, density), density, wanted) - wantedValue,
            (_, difference) => Math.Abs(difference) <= Tolerance * (Math.Abs(wantedValue) + 1));
        return PossiblePhases(constant, constantValue, search.AllAmong(densities.Concat(turns).Order()));
    }

    /// <summary>Creates phases with the same entropy or internal energy where a uniform mixture can exist in the range of the equation.</summary>
    private IEnumerable<UniformPhase> PossiblePhases(
        Property constant, double value, IEnumerable<double> densities) => densities
        .Select(density => (Temperature: TemperatureWith(constant, value, density), Density: density))
        .Where(state => IsPossible(state.Temperature, state.Density))
        .Select(state => CreatePhase(state.Temperature, state.Density))
        .Where(phase => phase.Point.Pressure <= mixture.Limits.MaximumPressure);

    /// <summary>
    /// The temperature in K for a density and an entropy or internal energy, or NaN. At constant density, both rise with
    /// temperature. Where a uniform mixture is far from stable, equations have more such temperatures. They are colder.
    /// </summary>
    private double TemperatureWith(Property property, double value, double density) =>
        new RootSearch(temperature => ValueAt(temperature, density, property) - value)
            .AmongSteady(Spread(HighestTemperature, LowestTemperature)) ?? double.NaN;

    private double PressureWith(Property property, double value, double density) =>
        mixture.Equation.PressureAt(TemperatureWith(property, value, density), density).Pressure;

    /// <summary>
    /// Densities in small steps, up to the highest possible one: with a cubic equation, a cold liquid is denser than the usual
    /// searches allow.
    /// </summary>
    private IEnumerable<double> DensitiesFrom(double lowest)
    {
        const double StepsPerDecade = 20;
        double ratio = mixture.HighestPossibleDensity / lowest;
        int steps = (int)Math.Ceiling(StepsPerDecade * Math.Log10(ratio));
        return Enumerable.Range(0, steps + 1).Select(i => lowest * Math.Pow(ratio, (double)i / steps));
    }

    /// <summary>
    /// The error for two properties to which neither a uniform state nor one with two phases belongs. All searches have the same
    /// limits.
    /// </summary>
    /// <param name="first">One property and its value.</param>
    /// <param name="second">The other one.</param>
    public FluidPropertyException NotFound((Property Property, double Value) first, (Property Property, double Value) second)
    {
        (Property Property, double Value)[] inputs = [first, second];
        double density = inputs.FirstOrDefault(input => input.Property == Property.MolarDensity).Value;
        string otherReason = inputs.Any(input => input.Property == Property.Temperature)
            ? ""
            : InvariantText.Of($", or be colder than {LowestTemperature:G5} K, where the search ends");
        return density > mixture.HighestDensity
            ? new OutOfRangeException(
                $"The density {density} mol/m³ is too high. The equation is used up to {mixture.HighestDensity} mol/m³.")
            : new SolutionNotFoundException(
                $"No stable state of the mixture with {first.Property} = {first.Value} and {second.Property} = {second.Value} "
                + $"was found. It may consist of more than two phases, which cannot be calculated{otherReason}.");
    }

    private double ValueAt(double temperature, double density, Property property) =>
        mixture.Equation.At(temperature, density)[property];

    /// <summary>Whether a phase that was found resists a pressure from outside. Otherwise it falls apart at once.</summary>
    public bool IsPossible(UniformPhase phase) => IsPossible(phase.Point.Temperature, phase.Density);

    /// <summary>Whether a uniform mixture resists a pressure from outside.</summary>
    private bool IsPossible(double temperature, double density) =>
        mixture.Equation.PressureAt(temperature, density) is { Pressure: > 0, First: > 0 };

    private UniformPhase CreatePhase(double temperature, double density) =>
        new(mixture, temperature, mixture.Equation.PressureAt(temperature, density).Pressure, density);

    /// <summary>Numbers from one to another with the same ratio between neighbours.</summary>
    private static IEnumerable<double> Spread(double from, double to)
    {
        const int Steps = 40;
        return Enumerable.Range(0, Steps + 1).Select(i => from * Math.Pow(to / from, (double)i / Steps));
    }
}
