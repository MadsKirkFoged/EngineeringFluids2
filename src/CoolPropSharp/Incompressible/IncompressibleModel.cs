using CoolPropSharp.Incompressible;

namespace CoolPropSharp;

/// <summary>An incompressible liquid with a fixed composition.</summary>
/// <remarks>
/// <para>
/// Create a model with <see cref="IncompressibleLiquid.CreateModel"/> or by a text such as "INCOMP::MEG[0.3]" or
/// "INCOMP::MEG-30%". The fits are described by I. H. Bell, J. Wronski, S. Quoilin and V. Lemort, Ind. Eng. Chem. Res.
/// 53 (2014) 2498.
/// </para>
/// <para>
/// The molar mass of these liquids is not known, so all quantities are per kilogram. Enthalpy and entropy are zero at
/// 20 °C and one atmosphere for every composition. Because of that, those of different compositions cannot be compared,
/// and there is no heat of mixing.
/// </para>
/// </remarks>
public sealed class IncompressibleModel : FluidModel
{
    private readonly LiquidData _data;
    private readonly IncompressibleOptions _options;

    /// <summary>How messages call the liquid, for example "MEG with 30 % by mass".</summary>
    private readonly string _label;

    /// <summary>Null when the composition is not allowed, so that there are no equations.</summary>
    private readonly LiquidEquations? _equations;

    /// <remarks>
    /// The concentration is not checked here, because a text such as "INCOMP::MEG" is enough to ask for the limits of a
    /// solution. A model with an impossible concentration refuses to calculate states.
    /// </remarks>
    internal IncompressibleModel(
        IncompressibleLiquid liquid,
        LiquidData data,
        double fraction,
        IncompressibleOptions options,
        ReferencePoint reference)
    {
        Liquid = liquid;
        Fraction = liquid.IsSolution ? fraction : null;
        _data = data;
        _options = options;
        _label = liquid.IsSolution switch
        {
            false => Name,
            true when double.IsNaN(fraction) => $"{Name} without a concentration",
            true => $"{Name} with {Percent(fraction)} by {BasisName}",
        };

        if (!liquid.IsSolution)
        {
            const double AnyFraction = 1; // The fits of a pure liquid do not depend on it.
            _equations = new LiquidEquations(data, _label, AnyFraction, options, reference);
        }
        else if (IsAllowed(fraction))
        {
            _equations = new LiquidEquations(data, _label, fraction, options, reference);
        }
    }

    /// <summary>Names, sources and limits of the liquid.</summary>
    public IncompressibleLiquid Liquid { get; }

    /// <summary>
    /// The concentration of a solution between 0 and 1, by mass, volume or mole as
    /// <see cref="IncompressibleLiquid.Basis"/> says. It is null for a pure liquid.
    /// </summary>
    public double? Fraction { get; }

    /// <summary>Name of the liquid without its concentration, for example "MEG".</summary>
    public override string Name => Liquid.Name;

    /// <summary>Not available. Everything is calculated per kilogram.</summary>
    /// <exception cref="PropertyNotAvailableException">Always.</exception>
    public override double MolarMass => throw new PropertyNotAvailableException(
        $"The molar mass of {Name} is not known. Use quantities per kilogram instead of molar ones.");

    /// <inheritdoc/>
    public override FluidDescription Description => new()
    {
        Name = Name,
        IsPure = !Liquid.IsSolution,
        References = new FluidReferences { EquationOfState = Liquid.Reference },
    };

    /// <summary>
    /// Finds the state from pressure and one of temperature, mass density, specific enthalpy or specific entropy, or
    /// from temperature and a vapour quality of 0.
    /// </summary>
    /// <param name="first">The first known property.</param>
    /// <param name="firstValue">Its value in SI units.</param>
    /// <param name="second">The second known property.</param>
    /// <param name="secondValue">Its value in SI units.</param>
    /// <param name="imposedPhase">Must be null, because these fluids are always liquid.</param>
    /// <exception cref="UnsupportedInputException">
    /// A state cannot be calculated from these two properties, or a phase was imposed.
    /// </exception>
    /// <exception cref="OutOfRangeException">
    /// The liquid would be frozen, boiling, too hot or too cold, or its composition is not allowed.
    /// </exception>
    /// <exception cref="PropertyNotAvailableException">
    /// The quality was given, but the vapour pressure is not known.
    /// </exception>
    public override IncompressibleState StateAt(
        Property first, double firstValue, Property second, double secondValue, Phase? imposedPhase = null)
    {
        if (imposedPhase is not null)
        {
            throw new UnsupportedInputException($"{Name} is always liquid, so no phase can be imposed.");
        }

        LiquidEquations equations = RequireEquations();
        (KnownProperty a, KnownProperty b) = KnownProperty.Sort(
            KnownProperty.Finite(first, firstValue), KnownProperty.Finite(second, secondValue));
        (double temperature, double pressure) = Solve(equations, a, b);
        if (equations.Range.FindProblem(temperature, pressure) is { } problem)
        {
            throw new OutOfRangeException(problem);
        }

        return new IncompressibleState(
            this, equations, temperature, pressure, isSaturated: b.Property == Property.MolarQuality);
    }

    /// <summary>
    /// Returns the limits of temperature and fraction, or the freezing temperature. Other constants are not known.
    /// </summary>
    /// <param name="property">The wanted constant.</param>
    /// <exception cref="PropertyNotAvailableException">The value is not known for this liquid.</exception>
    /// <exception cref="OutOfRangeException">
    /// The freezing temperature was requested, but the composition is not allowed.
    /// </exception>
    public override double Constant(Property property) => property switch
    {
        Property.MinimumTemperature => Liquid.MinimumTemperature,
        Property.MaximumTemperature => Liquid.MaximumTemperature,
        Property.MinimumFraction => Liquid.MinimumFraction,
        Property.MaximumFraction => Liquid.MaximumFraction,
        Property.FreezingTemperature when Liquid.HasFreezingTemperature =>
            RequireEquations().Range.FreezingTemperature!.Value,
        Property.MolarMass => MolarMass,
        _ => throw new PropertyNotAvailableException($"The value {property} is not known for {Name}."),
    };

    /// <summary>
    /// Returns the same liquid with another zero of enthalpy and entropy. This model is not changed.
    /// </summary>
    /// <param name="temperature">
    /// Temperature of the reference state in K. Outside of the range of the liquid the fits are extrapolated.
    /// </param>
    /// <param name="pressure">Pressure of the reference state in Pa.</param>
    /// <param name="massEnthalpy">Enthalpy at this state in J/kg.</param>
    /// <param name="massEntropy">Entropy at this state in J/(kg·K).</param>
    /// <exception cref="OutOfRangeException">
    /// The temperature or the pressure is impossible, or the enthalpy or the entropy is not finite.
    /// </exception>
    public IncompressibleModel WithReferenceState(
        double temperature, double pressure, double massEnthalpy = 0, double massEntropy = 0)
    {
        if (!(temperature > 0 && pressure >= 0 && double.IsFinite(temperature + pressure)))
        {
            throw new OutOfRangeException($"{temperature} K and {pressure} Pa cannot be a reference state.");
        }

        if (!double.IsFinite(massEnthalpy) || !double.IsFinite(massEntropy))
        {
            throw new OutOfRangeException(
                $"A reference state cannot have the enthalpy {massEnthalpy} J/kg and the entropy {massEntropy} J/(kg·K).");
        }

        var reference = new ReferencePoint(temperature, pressure, massEnthalpy, massEntropy);
        return new IncompressibleModel(Liquid, _data, Fraction ?? double.NaN, _options, reference);
    }

    /// <summary>Name and composition, for example "MEG with 30 % by mass".</summary>
    public override string ToString() => _label;

    private string BasisName => Liquid.Basis switch
    {
        CompositionBasis.Volume => "volume",
        CompositionBasis.Mole => "mole",
        _ => "mass",
    };

    /// <summary>The limits themselves are allowed, also when they were rounded.</summary>
    private bool IsAllowed(double fraction)
    {
        const double Rounding = 1e-14;
        return fraction >= Liquid.MinimumFraction * (1 - Rounding)
            && fraction <= Liquid.MaximumFraction * (1 + Rounding)
            && fraction is >= 0 and <= 1;
    }

    /// <summary>Returns the equations of the liquid.</summary>
    /// <exception cref="OutOfRangeException">The concentration is missing or not allowed.</exception>
    internal LiquidEquations RequireEquations() => _equations switch
    {
        null => throw new OutOfRangeException(
            $"There are no data of {_label}. The concentration must be between {Percent(Liquid.MinimumFraction)} and "
            + $"{Percent(Liquid.MaximumFraction)}, for example 'INCOMP::{Name}{Liquid.ExampleFraction}'."
            + (Fraction == 1 ? $" The text 'INCOMP::{Name}' means 100 %." : "")),
        { Problem: { } problem } => throw new OutOfRangeException(problem),
        _ => _equations,
    };

    private static string Percent(double fraction) => InvariantText.Of($"{100 * fraction:G8} %");

    /// <summary>Finds temperature and pressure from two properties, in the order of the enumeration.</summary>
    private (double Temperature, double Pressure) Solve(LiquidEquations equations, KnownProperty a, KnownProperty b) =>
        (a.Property, b.Property) switch
        {
            (Property.Temperature, Property.Pressure) => (a.Value, b.Value),
            (Property.Pressure, Property.MassDensity) => (equations.Search.FromDensity(b.Value, a.Value), a.Value),
            (Property.Pressure, Property.MassEnthalpy) => (equations.Search.FromEnthalpy(b.Value, a.Value), a.Value),
            (Property.Pressure, Property.MassEntropy) => (equations.Search.FromEntropy(b.Value, a.Value), a.Value),
            (Property.Temperature, Property.MolarQuality) => b.Value == 0
                ? (a.Value, equations.Range.VapourPressureAt(a.Value))
                : throw new UnsupportedInputException(
                    $"{Name} is always liquid. The vapour quality can only be 0, not {b.Value}."),
            _ => throw new UnsupportedInputException(
                $"The state of {Name} cannot be calculated from {a.Property} and {b.Property}. An incompressible liquid "
                + $"needs the pressure and one of temperature, mass density, specific enthalpy or specific entropy, "
                + $"or the temperature and a vapour quality of 0."),
        };
}
