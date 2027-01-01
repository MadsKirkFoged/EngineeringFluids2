namespace CoolPropSharp.Tests.Api;

/// <summary>
/// A stand-in for a real model: an ideal gas with round numbers, so that expected values can be checked by hand.
/// </summary>
/// <remarks>
/// It accepts pressure with temperature, and quality with temperature. It counts how often a state was calculated.
/// </remarks>
internal sealed class FakeGas : FluidModel
{
    public const double GasConstant = 8;
    public const double CriticalTemperature = 500;

    public int StateCount { get; private set; }

    public Phase? LastImposedPhase { get; private set; }

    public override string Name => "FakeGas";

    public override double MolarMass => 0.02;

    public override FluidState StateAt(
        Property first, double firstValue, Property second, double secondValue, Phase? imposedPhase = null)
    {
        StateCount++;
        LastImposedPhase = imposedPhase;

        var given = new Dictionary<Property, double> { [first] = firstValue, [second] = secondValue };
        if (!given.TryGetValue(Property.Temperature, out double temperature))
        {
            throw new UnsupportedInputException("The fake gas needs a temperature.");
        }

        if (temperature <= 0)
        {
            throw new OutOfRangeException($"The temperature {temperature} K is not positive.");
        }

        return given.TryGetValue(Property.Pressure, out double pressure)
            ? new State(this, temperature, pressure, quality: null)
            : new State(this, temperature, pressure: 1_000, given[Property.MolarQuality]);
    }

    public override double Constant(Property property) => property switch
    {
        Property.MolarMass => MolarMass,
        Property.CriticalTemperature => CriticalTemperature,
        _ => throw new PropertyNotAvailableException($"The fake gas has no {property}."),
    };

    private sealed class State(FakeGas model, double temperature, double pressure, double? quality) : FluidState
    {
        public override FluidModel Model => model;

        public override double Temperature => temperature;

        public override double Pressure => pressure;

        public override double MolarDensity => pressure / (GasConstant * temperature);

        public override double? VapourQuality => quality;

        public override Phase Phase => quality is null ? Phase.Gas : Phase.TwoPhase;

        public override double this[Property property] => property switch
        {
            Property.Temperature => Temperature,
            Property.Pressure => Pressure,
            Property.MolarDensity => MolarDensity,
            Property.MassDensity => MassDensity,
            Property.Phase => (double)Phase,
            _ => throw new PropertyNotAvailableException($"The fake gas has no {property}."),
        };

        /// <summary>Knows only (dp/dT) at constant density, which is rho R.</summary>
        public override double PartialDerivative(Property of, Property withRespectTo, Property heldConstant) =>
            (of, withRespectTo, heldConstant) == (Property.Pressure, Property.Temperature, Property.MolarDensity)
                ? MolarDensity * GasConstant
                : base.PartialDerivative(of, withRespectTo, heldConstant);

        /// <summary>Knows only d/drho of (dp/dT) at constant density, which is R.</summary>
        public override double SecondPartialDerivative(
            Property of, Property withRespectTo, Property heldConstant,
            Property thenWithRespectTo, Property thenHeldConstant) =>
            (of, withRespectTo, heldConstant, thenWithRespectTo, thenHeldConstant)
            == (Property.Pressure, Property.Temperature, Property.MolarDensity,
                Property.MolarDensity, Property.Temperature)
                ? GasConstant
                : base.SecondPartialDerivative(of, withRespectTo, heldConstant, thenWithRespectTo, thenHeldConstant);

        /// <summary>Pretends that the vapour pressure rises by 7 Pa/K.</summary>
        public override double SaturationDerivative(Property of, Property withRespectTo) =>
            (of, withRespectTo) == (Property.Pressure, Property.Temperature)
                ? 7
                : base.SaturationDerivative(of, withRespectTo);
    }
}
