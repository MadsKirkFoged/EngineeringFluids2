using CoolPropSharp.Data;
using CoolPropSharp.Dielectric;
using CoolPropSharp.IdealCurves;
using CoolPropSharp.PureFluids;
using CoolPropSharp.PureFluids.Equilibrium;
using CoolPropSharp.PureFluids.Flashes;
using CoolPropSharp.Saturation;
using CoolPropSharp.Transport;
using CoolPropSharp.Transport.CorrespondingStates;

namespace CoolPropSharp;

/// <summary>
/// A pure fluid, or a blend with fixed composition that is treated like one, described by an equation of state for the
/// Helmholtz energy.
/// </summary>
/// <remarks>
/// These are the most accurate equations for a single fluid. Load a model with <see cref="Fluid.LoadPure"/>.
/// </remarks>
public sealed class PureFluidModel : FluidModel
{
    private readonly FluidLibrary _library;
    private readonly FluidConstants _constants;

    private readonly PressureTemperatureFlash _pressureTemperature;
    private readonly PressureDensityFlash _pressureDensity;
    private readonly PressureEnergyFlash _pressureEnergy;
    private readonly TemperatureFlash _temperature;
    private readonly DensityEnergyFlash _densityEnergy;
    private readonly EnthalpyEntropyFlash _enthalpyEntropy;
    private readonly QualityFlash _quality;

    private readonly Lazy<SurfaceTensionCurve?> _surfaceTension;
    private readonly Lazy<IDielectricEquation?> _dielectricConstant;
    private readonly Lazy<FluidDescription> _description;
    private readonly SolidLimits _solid;

    /// <param name="data">The coefficients of the fluid.</param>
    /// <param name="options">How to calculate.</param>
    /// <param name="library">
    /// Other fluids. Some transport properties are calculated from those of a reference fluid.
    /// </param>
    internal PureFluidModel(FluidData data, PureFluidOptions options, FluidLibrary library)
    {
        Data = data;
        Options = options;
        _library = library;
        Equations = new PureFluidEquations(data, options);
        _constants = new FluidConstants(data, Equations.Limits);
        _solid = new SolidLimits(data, Equations.MeltingLine, Equations.Limits);

        _pressureTemperature = new PressureTemperatureFlash(Equations);
        _pressureDensity = new PressureDensityFlash(Equations);
        _pressureEnergy = new PressureEnergyFlash(Equations);
        _temperature = new TemperatureFlash(Equations);
        _densityEnergy = new DensityEnergyFlash(Equations, _temperature);
        _enthalpyEntropy = new EnthalpyEntropyFlash(Equations, _densityEnergy);
        _quality = new QualityFlash(Equations);

        var choice = new ModelChoice(data, preferAdded: options.UseNewerTransportModels);
        Transport = new TransportEquations(
            choice, DescribeForTransport(), FindReferenceFluid, options.DiluteGasEstimate);
        _surfaceTension = new(
            () => choice.SurfaceTension is { } surfaceTension ? new SurfaceTensionCurve(surfaceTension) : null);
        _dielectricConstant = new(() => DielectricEquations.Find(data));
        _description = new(() => FluidDescriptionFactory.Create(data, choice));
    }

    /// <inheritdoc/>
    public override string Name => Data.Identity.Name;

    /// <inheritdoc/>
    public override double MolarMass => Data.EquationOfState.MolarMass;

    /// <inheritdoc/>
    public override FluidDescription Description => _description.Value;

    /// <summary>How this model calculates.</summary>
    internal PureFluidOptions Options { get; }

    /// <summary>The coefficients this model was made from.</summary>
    internal FluidData Data { get; }

    /// <summary>The equations, ready to be evaluated.</summary>
    internal PureFluidEquations Equations { get; }

    /// <summary>Viscosity and thermal conductivity.</summary>
    internal TransportEquations Transport { get; }

    /// <summary>Surface tension, or null when there is no equation for this fluid.</summary>
    internal SurfaceTensionCurve? SurfaceTension => _surfaceTension.Value;

    /// <inheritdoc/>
    public override double Constant(Property property) => _constants[property];

    /// <inheritdoc/>
    /// <remarks>
    /// An imposed phase has an effect when temperature is one of the inputs, because several densities can belong to
    /// one temperature. All other pairs of inputs lead to a single state, and the phase of the result is that of this
    /// state, whatever was imposed. The original differs for pressure with enthalpy, entropy or internal energy: above
    /// the critical pressure it refuses most imposed phases. See 03-12.4 in docs/DIFFERENCES.md.
    /// </remarks>
    public override PureFluidState StateAt(
        Property first, double firstValue, Property second, double secondValue, Phase? imposedPhase = null) =>
        StateNear(new StartingGuess(), first, firstValue, second, secondValue, imposedPhase);

    /// <summary>
    /// Like <see cref="StateAt"/>, but uses what is already known about the state. This selects one of several
    /// solutions, or makes the search shorter.
    /// </summary>
    /// <param name="guess">The first guess.</param>
    /// <param name="first">The first known property.</param>
    /// <param name="firstValue">Its value in SI units.</param>
    /// <param name="second">The second known property.</param>
    /// <param name="secondValue">Its value in SI units.</param>
    /// <param name="imposedPhase">The phase, only when it is known.</param>
    /// <inheritdoc cref="StateAt" path="/exception"/>
    public PureFluidState StateNear(
        StartingGuess guess,
        Property first,
        double firstValue,
        Property second,
        double secondValue,
        Phase? imposedPhase = null)
    {
        ArgumentNullException.ThrowIfNull(guess);
        (KnownProperty a, KnownProperty b) = KnownProperty.Sort(
            MolarInput.Create(first, firstValue, MolarMass), MolarInput.Create(second, secondValue, MolarMass));
        FlashResult result = Solve(a, b, imposedPhase, guess);
        if (double.IsFinite(result.Pressure))
        {
            return new PureFluidState(this, result);
        }

        string reason = result.Density > Equations.Limits.HighestDensity
            ? "The density is too high."
            : "This is far outside of the range of the equation.";
        throw new OutOfRangeException(
            $"The equation of state of {Name} gives no pressure at {result.Temperature} K and {result.Density} mol/m³. {reason}");
    }

    /// <summary>
    /// Returns the same fluid with another zero of enthalpy and entropy. This model is not changed.
    /// </summary>
    /// <exception cref="OutOfRangeException">The fluid has no such state.</exception>
    public PureFluidModel WithReferenceState(ReferenceState reference)
    {
        ArgumentNullException.ThrowIfNull(reference);
        CaloricShift shift = reference.ShiftFor(this) is { } change
            ? Data.EquationOfState.CaloricShift + change
            : default;
        return new PureFluidModel(Data.WithCaloricShift(shift), Options, _library);
    }

    /// <summary>Returns a model with other data and the same settings, for example with a replaced equation.</summary>
    internal PureFluidModel WithData(FluidData data) => new(data, Options, _library);

    /// <summary>Returns the same fluid with another use of estimates for viscosity and conductivity.</summary>
    internal PureFluidModel With(DiluteGasEstimate estimate) =>
        new(Data, Options with { DiluteGasEstimate = estimate }, _library);

    /// <summary>
    /// Returns a saturation property from a simple fitted equation. This is fast, but only accurate to about 0.01 to
    /// 1 %. For accurate values use <see cref="StateAt"/> with a vapour quality.
    /// </summary>
    /// <param name="output">Pressure, molar density, surface tension or temperature.</param>
    /// <param name="quality">
    /// 0 for the saturated liquid or 1 for the saturated vapour. It has no meaning for the surface tension.
    /// </param>
    /// <param name="input">Temperature, or pressure or molar density to find a temperature.</param>
    /// <param name="value">Value of the input in SI units.</param>
    /// <exception cref="UnsupportedInputException">There is no such equation.</exception>
    public double SaturationAncillary(Property output, double quality, Property input, double value) =>
        (output, input) == (Property.SurfaceTension, Property.Temperature)
            ? SurfaceTensionAt(value)
            : Equations.Ancillaries.Evaluate(output, quality, input, value);

    /// <inheritdoc/>
    public override IReadOnlyList<IdealCurvePoint> CalculateIdealCurve(IdealCurve curve)
    {
        FluidLimits limits = Equations.Limits;
        double highestBoiling = Math.Max(limits.CriticalTemperature, limits.HighestSaturationTemperature);
        var range = new IdealCurveRange
        {
            CriticalTemperature = highestBoiling,
            CriticalPressure = limits.CriticalPressure,
            MinimumTemperature = limits.TripleTemperature,
            MaximumDensity = limits.SearchDensity,
            IsUniform = point => IdealCurveRange.IsUniformIn(this, highestBoiling, point),
        };
        return new IdealCurveTracer(Equations.Equation, range, curve).Trace();
    }

    /// <summary>
    /// Returns the limits of stability at a temperature: how far the vapour can be compressed without condensing, and how far the
    /// liquid can be expanded without boiling, if nothing disturbs them. The pressure of a stretched liquid can be negative.
    /// </summary>
    /// <remarks>
    /// Between its saturated state and this limit, a phase is metastable: a small bubble or droplet makes it fall apart. The
    /// equations were fitted to stable states, so the limits are extrapolations, and different equations for the same fluid disagree
    /// about them. For a blend that is treated like a pure fluid, they are the limits of this simplified fluid.
    /// </remarks>
    /// <param name="temperature">In K, from the triple point to the critical point.</param>
    /// <exception cref="OutOfRangeException">There are no two phases at this temperature.</exception>
    /// <exception cref="SolutionNotFoundException">
    /// The equation has no unstable range between vapour and liquid. This happens very close to the critical point, and for some
    /// blends that are treated like a pure fluid already a few kelvin below it.
    /// </exception>
    public (SpinodalPoint Vapour, SpinodalPoint Liquid) SpinodalAt(double temperature)
    {
        double Saturated(double quality) =>
            StateAt(Property.Temperature, temperature, Property.MolarQuality, quality).MolarDensity;
        (double vapour, double liquid) =
            SpinodalDensities.Find(Equations.Equation, temperature, Saturated(1), Saturated(0))
            ?? throw new SolutionNotFoundException(
                $"{Name} has no limits of stability at {temperature} K, because its equation has no unstable range between vapour and "
                + $"liquid. This happens close to the critical point.");
        SpinodalPoint PointAt(double density) =>
            new(temperature, Equations.Equation.PressureAt(temperature, density).Pressure, density);
        return (PointAt(vapour), PointAt(liquid));
    }

    /// <summary>Whether the fluid has an equation for the melting line. 35 fluids do.</summary>
    /// <remarks>
    /// Where the melting line comes from the data file of the fluid, it is also a limit: a state beyond it is refused. The lines of
    /// ammonia, sulfur hexafluoride and xenon come from other sources and limit nothing. Ask <see cref="IsSolidAt"/> about them.
    /// </remarks>
    public bool HasMeltingLine => _solid.MeltingLine is not null;

    /// <summary>Returns the temperature in K at which the fluid melts or freezes.</summary>
    /// <param name="pressure">In Pa.</param>
    /// <exception cref="OutOfRangeException">The melting line does not reach this pressure.</exception>
    /// <exception cref="PropertyNotAvailableException">There is no equation for this fluid.</exception>
    public double MeltingTemperatureAt(double pressure) => MeltingLine.TemperatureAt(pressure);

    /// <summary>Returns the pressure in Pa at which the fluid melts or freezes.</summary>
    /// <param name="temperature">In K.</param>
    /// <remarks>
    /// Water has two melting pressures below its triple point, one of ordinary ice and one of a denser form of ice.
    /// This method returns the higher one. The same holds for heavy water.
    /// </remarks>
    /// <exception cref="OutOfRangeException">The melting line does not reach this temperature.</exception>
    /// <exception cref="PropertyNotAvailableException">There is no equation for this fluid.</exception>
    public double MeltingPressureAt(double temperature) => MeltingLine.PressureAt(temperature);

    /// <summary>
    /// Whether the fluid has an equation for the sublimation line, on which solid and vapour are in equilibrium. 17 fluids do.
    /// </summary>
    public bool HasSublimationLine => _solid.SublimationLine is not null;

    /// <summary>Returns the temperature in K at which the solid and its vapour are in equilibrium.</summary>
    /// <param name="pressure">In Pa, not above that of the triple point.</param>
    /// <exception cref="OutOfRangeException">The sublimation line does not reach this pressure.</exception>
    /// <exception cref="PropertyNotAvailableException">There is no equation for this fluid.</exception>
    public double SublimationTemperatureAt(double pressure)
    {
        // The line can end just below the triple point of the equation of state. In between, its end is the answer.
        SublimationLine line = SublimationLine;
        return pressure <= Equations.Limits.TriplePressure && pressure > line.HighestPressure
            ? line.HighestTemperature
            : line.TemperatureAt(pressure);
    }

    /// <summary>Returns the pressure in Pa at which the solid and its vapour are in equilibrium.</summary>
    /// <param name="temperature">In K, not above that of the triple point.</param>
    /// <remarks>
    /// The equations come from other publications than the equations of state. At the triple point they differ from its pressure
    /// by 0.8 % or less, for methane by 1.6 %, for ammonia by 1.8 % and for nitrogen by 2.8 %.
    /// </remarks>
    /// <exception cref="OutOfRangeException">The sublimation line does not reach this temperature.</exception>
    /// <exception cref="PropertyNotAvailableException">There is no equation for this fluid.</exception>
    public double SublimationPressureAt(double temperature)
    {
        // As in SublimationTemperatureAt.
        SublimationLine line = SublimationLine;
        return temperature <= Equations.Limits.TripleTemperature && temperature > line.HighestTemperature
            ? line.HighestPressure
            : line.PressureAt(temperature);
    }

    /// <summary>
    /// Tells whether the substance is solid at a temperature and a pressure, according to its melting line and its sublimation
    /// line. On the lines themselves it is not.
    /// </summary>
    /// <remarks>
    /// The calculation of states does not use this answer. For fluids without a melting line in their data file, a state in the
    /// region of the solid is calculated as that of a subcooled liquid or of a vapour.
    /// </remarks>
    /// <param name="temperature">In K.</param>
    /// <param name="pressure">In Pa.</param>
    /// <exception cref="OutOfRangeException">The lines do not reach this state.</exception>
    /// <exception cref="PropertyNotAvailableException">The line that would decide is not known.</exception>
    public bool IsSolidAt(double temperature, double pressure) => _solid.IsSolidAt(temperature, pressure);

    private MeltingLine MeltingLine => _solid.MeltingLine
        ?? throw new PropertyNotAvailableException($"There is no equation for the melting line of {Name}.");

    private SublimationLine SublimationLine => _solid.SublimationLine
        ?? throw new PropertyNotAvailableException($"There is no equation for the sublimation line of {Name}.");

    /// <summary>Returns the surface tension in N/m between liquid and vapour.</summary>
    /// <param name="temperature">In K.</param>
    internal double SurfaceTensionAt(double temperature) => SurfaceTension is not null
        ? SurfaceTension.At(temperature)
        : throw new PropertyNotAvailableException($"There is no equation for the surface tension of {Name}.");

    /// <summary>Returns the static dielectric constant of one phase, which has no units.</summary>
    /// <param name="temperature">In K.</param>
    /// <param name="density">In mol/m³.</param>
    internal double DielectricConstantAt(double temperature, double density) => _dielectricConstant.Value is { } equation
        ? equation.At(temperature, density)
        : throw new PropertyNotAvailableException($"There is no equation for the dielectric constant of {Name}.");

    private TransportFluid DescribeForTransport() => new(
        Name,
        Equations.Equation,
        Data.EquationOfState.Reducing.Pressure,
        Equations.Limits.CriticalTemperature,
        Equations.Limits.CriticalDensity,
        Equations.Limits.TripleTemperature,
        Equations.Ancillaries.VapourDensity);

    /// <summary>
    /// The coefficients of corresponding states belong to certain models of the reference fluid, so a reference fluid never gets
    /// newer ones.
    /// </summary>
    private TransportEquations FindReferenceFluid(string name, TransportData? models)
    {
        FluidData fluid = _library.Find(name);
        FluidData reference = models is null ? fluid : fluid with { Transport = models };
        return new PureFluidModel(reference, Options with { UseNewerTransportModels = false }, _library).Transport;
    }

    private FlashResult Solve(KnownProperty a, KnownProperty b, Phase? imposedPhase, StartingGuess guess) =>
        (a.Property, b.Property) switch
        {
            (Property.Temperature, Property.Pressure) =>
                _pressureTemperature.Solve(b.Value, a.Value, imposedPhase, guess.MolarDensity),

            (Property.Temperature, Property.MolarQuality) => _quality.SolveWithTemperature(a.Value, b.Value),
            (Property.Pressure, Property.MolarQuality) => _quality.SolveWithPressure(a.Value, b.Value),
            (Property.MolarQuality, _) when b.IsMolarEnergy || b.Property == Property.MolarDensity =>
                _quality.Solve(b.Property, b.Value, a.Value, guess.Temperature),

            (Property.Temperature, Property.MolarDensity) =>
                _temperature.SolveWithDensity(a.Value, b.Value, imposedPhase),
            (Property.Temperature, _) when b.IsMolarEnergy =>
                _temperature.SolveWithEnergy(a.Value, b.Property, b.Value, imposedPhase),

            (Property.Pressure, Property.MolarDensity) => _pressureDensity.Solve(a.Value, b.Value),
            (Property.Pressure, _) when b.IsMolarEnergy => _pressureEnergy.Solve(a.Value, b.Property, b.Value),
            (Property.MolarDensity, _) when b.IsMolarEnergy => _densityEnergy.Solve(a.Value, b.Property, b.Value),
            (Property.MolarEnthalpy, Property.MolarEntropy) => _enthalpyEntropy.Solve(a.Value, b.Value),

            _ => throw new UnsupportedInputException(
                $"The state of {Name} cannot be calculated from {a.Property} and {b.Property}."),
        };
}
