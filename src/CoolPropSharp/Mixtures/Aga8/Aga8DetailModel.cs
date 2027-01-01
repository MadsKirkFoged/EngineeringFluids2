using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Mixtures;
using CoolPropSharp.Mixtures.Aga8;
using CoolPropSharp.Mixtures.Equilibrium;
using CoolPropSharp.Mixtures.Gerg;
using CoolPropSharp.PureFluids;

namespace CoolPropSharp;

/// <summary>A natural gas described by the DETAIL equation of AGA Report No. 8, Part 1.</summary>
/// <remarks>
/// <para>
/// Use it where a contract or a standard demands it. <see cref="GergModel"/> has the same 21 components, is more accurate and
/// also valid for liquids. AGA 8 itself recommends it. For most pipeline gases both densities agree within 0.1 %.
/// </para>
/// <para>
/// The equation is only for gases. Whether a mixture is one is found with GERG-2008, and liquids and mixtures of liquid and vapour
/// are refused. This takes most of the time: usually some milliseconds, but about a second for the first dense state of a mixture.
/// If it is known that there is a gas, impose <see cref="Phase.Gas"/>, which skips it.
/// </para>
/// <para>
/// States outside of -130 °C to 200 °C or above 140 MPa are refused. The composition is not limited, but
/// <see cref="LimitsExceeded"/> tells what lies outside of a range with a known accuracy. A density that differs by more than 10 %
/// from that of GERG-2008 is refused, except near a critical point, where a tiny change of pressure has this effect. It happens
/// mostly for cold and dense gases with some percent of heavy hydrocarbons, and for dense helium.
/// </para>
/// <para>
/// Enthalpy and entropy of each component are zero for the ideal gas at 25 °C and 101325 Pa. Transport properties, critical points
/// and phase envelopes are not part of the publication.
/// </para>
/// </remarks>
public sealed class Aga8DetailModel : MixtureModel
{
    /// <summary>
    /// The largest relative difference from the density of GERG-2008. For usual natural gases it is about 0.01 at most. If it is
    /// larger than this, the equation often has a thin gas where the real one is dense.
    /// </summary>
    private const double LargestDensityDifference = 0.1;

    /// <summary>
    /// If the pressures at the same density agree within this part, the density is not wrong, but very sensitive to the pressure.
    /// </summary>
    private const double SmallPressureDifference = 0.01;

    private readonly ImmutableArray<DetailComponent> _substances;
    private readonly HelmholtzMixture _mixture;
    private readonly MixtureOptions _options;
    private readonly Lazy<Aga8GasTest> _gasTest;

    private Aga8DetailModel(
        ImmutableArray<DetailComponent> substances, HelmholtzMixture mixture, MixtureOptions options)
    {
        _substances = substances;
        _mixture = mixture;
        _options = options;
        Components = [.. substances.Select(component => component.Name)];
        Description = FluidDescriptionFactory.Create(GergTables.Of(GergEdition.Gerg2008).Find(Components[0])) with
        {
            IsPure = false,
            References = new FluidReferences { EquationOfState = "AGA8-DETAIL-2017" },
        };
        _gasTest = new Lazy<Aga8GasTest>(() => new Aga8GasTest(Components, Composition));
    }

    /// <summary>Creates a mixture.</summary>
    /// <param name="names">
    /// One or more components, for example "methane" and "n-butane". Every name of the same fluid in the general library is
    /// understood as well.
    /// </param>
    /// <param name="composition">Their mole fractions.</param>
    /// <param name="options">
    /// Settings, or null for the usual ones. Only <see cref="MixtureOptions.CheckLimits"/> has an effect.
    /// </param>
    /// <exception cref="UnknownFluidException">A fluid does not exist, it is not a component, or it is named twice.</exception>
    public static Aga8DetailModel Create(
        IReadOnlyList<string> names, Composition composition, MixtureOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(names);
        ArgumentNullException.ThrowIfNull(composition);
        return Create(Aga8Tables.Published.FindAll(names), composition, options ?? MixtureOptions.Default);
    }

    private static Aga8DetailModel Create(
        ImmutableArray<DetailComponent> substances, Composition composition, MixtureOptions options) =>
        new(substances, new HelmholtzMixture(new DetailEquation(substances, Aga8Tables.Published), composition, options), options);

    /// <summary>The names of all 21 components, in the order of the publication.</summary>
    public static IReadOnlyList<string> AllComponents => Aga8Tables.Published.Names;

    /// <inheritdoc/>
    public override IReadOnlyList<string> Components { get; }

    /// <inheritdoc/>
    public override Composition Composition => _mixture.Composition;

    /// <inheritdoc/>
    public override double MolarMass => _mixture.Equation.MolarMass;

    /// <inheritdoc/>
    public override FluidDescription Description { get; }

    /// <inheritdoc/>
    public override double Constant(Property property) => property is
        Property.CriticalTemperature or Property.CriticalPressure
        or Property.CriticalMolarDensity or Property.CriticalMassDensity
        or Property.TriplePointTemperature or Property.TriplePointPressure or Property.MinimumPressure
            ? throw new PropertyNotAvailableException(
                $"The equations of AGA 8 are only for gases and have no {property}. GERG-2008 may have it.")
            : _mixture.Constant(property) ?? throw HelmholtzMixture.NotKnown(property, Name);

    /// <summary>
    /// Says in one sentence each why a gas lies outside of a range in which the accuracy is known. The list is empty if it lies
    /// within the range.
    /// </summary>
    /// <param name="range">The range.</param>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    public IReadOnlyList<string> LimitsExceeded(Aga8Range range, double temperature, double pressure) =>
        [.. Aga8Ranges.Published.ProblemsOf(range, Fractions(), temperature, pressure)];

    /// <summary>
    /// The relative uncertainty of the density that AGA 8 of 1992 states for gases within the compositions of
    /// <see cref="Aga8Range.Normal"/>: 0.001 to 0.01.
    /// </summary>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    /// <exception cref="OutOfRangeException">The conditions are outside of the range of the equation.</exception>
    public static double UncertaintyOfDensity(double temperature, double pressure) =>
        Aga8Ranges.Published.UncertaintyAt(temperature, pressure)
        ?? throw new OutOfRangeException(
            $"AGA 8 states no uncertainty at {temperature} K and {pressure} Pa. It ends at 473.15 K and 140 MPa and begins at 143.15 K.");

    /// <inheritdoc/>
    /// <remarks>
    /// Possible are all pairs of properties that <see cref="GergModel"/> accepts, except for a vapour quality. As a phase, only
    /// a gas can be imposed.
    /// </remarks>
    public override MixtureState StateAt(
        Property first, double firstValue, Property second, double secondValue, Phase? imposedPhase = null)
    {
        ThrowIfNotForGas(first, second, imposedPhase);
        if (imposedPhase is null && first is Property.Temperature && second is Property.Pressure)
        {
            return GasAt(firstValue, secondValue);
        }

        if (imposedPhase is null && first is Property.Pressure && second is Property.Temperature)
        {
            return GasAt(secondValue, firstValue);
        }

        MixtureFlashResult result = Solve(first, firstValue, second, secondValue);
        if (imposedPhase is null)
        {
            ThrowIfNotGas(result.Overall);
        }

        return new HelmholtzMixtureState(this, _mixture, result);
    }

    /// <inheritdoc/>
    public override Aga8DetailModel WithComposition(Composition composition) =>
        new(_substances, _mixture.With(composition), _options);

    /// <inheritdoc/>
    /// <remarks>
    /// Only <see cref="ReferenceState.Custom"/> and <see cref="ReferenceState.Default"/> are possible. The others need a boiling
    /// liquid.
    /// </remarks>
    public override Aga8DetailModel WithReferenceState(ReferenceState reference)
    {
        CaloricShift? change = reference.ShiftFor(this);
        return Create(
            [.. _substances.Select(component => component with
            {
                CaloricShift = ComponentReference.ShiftOf(component.MolarMass, component.CaloricShift, change, this),
            })],
            Composition,
            _options);
    }

    /// <inheritdoc/>
    internal override FluidModel PureComponent(int component) =>
        Create([_substances[component]], new Composition(1), _options);

    /// <summary>Tests first whether there is a gas. Without one, no density may be found.</summary>
    private HelmholtzMixtureState GasAt(double temperature, double pressure)
    {
        ThrowIfOutOfRange(temperature, pressure);
        double expectedDensity = _gasTest.Value.DensityOfGas(temperature, pressure);
        MixtureFlashResult result = Solve(Property.Temperature, temperature, Property.Pressure, pressure);
        ThrowIfWrong(result.Overall, expectedDensity);
        return new HelmholtzMixtureState(this, _mixture, result);
    }

    private MixtureFlashResult Solve(Property first, double firstValue, Property second, double secondValue)
    {
        MixtureFlashResult result = _mixture.Solve(first, firstValue, second, secondValue, Phase.Gas);
        ThrowIfOutOfRange(result.Overall.Temperature, result.Overall.Pressure);
        return result;
    }

    /// <summary>
    /// A temperature and a density always give a pressure. But a gas of this pressure can have another density, when the given one
    /// belongs to a mixture that would split.
    /// </summary>
    private void ThrowIfNotGas(PhasePoint point)
    {
        const double Accuracy = 1e-6;
        double expectedDensity = _gasTest.Value.DensityOfGas(point.Temperature, point.Pressure);
        double? density = new Isotherm(_mixture.AtComposition, point.Temperature).GasDensityAt(point.Pressure);
        if (density is not { } gas || Math.Abs(gas / point.Density - 1) > Accuracy)
        {
            throw new OutOfRangeException(
                $"The equations of AGA 8 are only for gases, but the density {point.Density} mol/m³ does not belong to a gas at "
                + $"{point.Temperature} K.");
        }

        ThrowIfWrong(point, expectedDensity);
    }

    private void ThrowIfWrong(PhasePoint point, double expectedDensity)
    {
        if (_options.CheckLimits
            && Math.Abs(point.Density / expectedDensity - 1) > LargestDensityDifference
            && !HasPressureOfGerg(point))
        {
            throw new OutOfRangeException(
                $"The DETAIL equation cannot describe this gas at {point.Temperature} K and {point.Pressure} Pa. It gives "
                + $"{point.Density} mol/m³, but GERG-2008, which is more accurate, {expectedDensity} mol/m³.");
        }
    }

    private bool HasPressureOfGerg(PhasePoint point)
    {
        double expected = _gasTest.Value.PressureAt(point.Temperature, point.Density);
        return Math.Abs(point.Pressure / expected - 1) < SmallPressureDifference;
    }

    private void ThrowIfOutOfRange(double temperature, double pressure)
    {
        MixtureLimits limits = _mixture.AtComposition.Limits;
        if (_options.CheckLimits && (pressure > limits.MaximumPressure
            || temperature < limits.MinimumTemperature || temperature > limits.MaximumTemperature))
        {
            throw new OutOfRangeException(
                $"The equations of AGA 8 are valid from {limits.MinimumTemperature} K to {limits.MaximumTemperature} K and up to "
                + $"{limits.MaximumPressure} Pa, but the state has {temperature} K and {pressure} Pa.");
        }
    }

    private static void ThrowIfNotForGas(Property first, Property second, Phase? imposedPhase)
    {
        if (first is Property.MolarQuality or Property.MassQuality
            || second is Property.MolarQuality or Property.MassQuality)
        {
            throw new UnsupportedInputException(
                "The equations of AGA 8 are only for gases, so there is no vapour quality. Use GERG-2008.");
        }

        if (imposedPhase is Phase.Liquid or Phase.SupercriticalLiquid or Phase.TwoPhase)
        {
            throw new OutOfRangeException(
                $"The equations of AGA 8 are only for gases, but the phase {imposedPhase} was imposed. Use GERG-2008.");
        }
    }

    private Dictionary<string, double> Fractions() =>
        Components.Zip(Composition).ToDictionary(pair => pair.First, pair => pair.Second);
}
