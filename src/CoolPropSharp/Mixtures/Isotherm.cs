using CoolPropSharp.Helmholtz;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.Mixtures;

/// <summary>
/// The pressure of a mixture of one composition at one temperature as a function of its density. It answers the opposite
/// question: which density belongs to a pressure.
/// </summary>
/// <remarks>
/// <para>
/// When a thin gas is compressed, its pressure rises until the gas becomes unstable. When a dense liquid expands, its
/// pressure falls until the liquid becomes unstable. These two branches of the curve are the only ones with a meaning.
/// Multi-fluid equations can have more maxima and minima between them, which are artefacts of the equations. A density
/// found there is ignored, even if its Gibbs energy is lower.
/// </para>
/// <para>
/// Where the branches end is found once, when the first density is asked for. Keep the object while the pressure is varied.
/// </para>
/// </remarks>
internal sealed class Isotherm
{
    /// <summary>
    /// A pressure within this fraction of the wanted one is followed by a last Newton step, which leaves only rounding.
    /// </summary>
    private const double PressureTolerance = 1e-9;

    /// <summary>
    /// Rounding errors of the pressure of a liquid, as a fraction of the pressure that an ideal gas of its density would have.
    /// The pressure of a liquid is a small difference of large numbers, and the largest ones belong to cold water.
    /// </summary>
    private const double PressureRounding = 3e-11;

    private readonly IMixtureAtComposition _mixture;
    private readonly EquationOfState _equation;
    private readonly EquationAtTemperature _atTemperature;
    private readonly Lazy<Branches> _branches;

    /// <param name="mixture">The equation for the composition.</param>
    /// <param name="temperature">In K.</param>
    public Isotherm(IMixtureAtComposition mixture, double temperature)
    {
        _mixture = mixture;
        _equation = mixture.Equation;
        _atTemperature = mixture.Equation.AtTemperature(temperature);
        _branches = new Lazy<Branches>(FindBranches);
        Temperature = temperature;
    }

    /// <summary>In K.</summary>
    public double Temperature { get; }

    /// <summary>The equation at this temperature.</summary>
    public EquationAtTemperature Equation => _atTemperature;

    /// <summary>
    /// Whether gas and liquid can be told apart at this temperature. Otherwise the pressure rises steadily with density.
    /// </summary>
    public bool HasTwoBranches => _branches.Value.IsDivided;

    /// <summary>
    /// The density in mol/m³ at which the mixture is most stable if it stays uniform: of gas and liquid the one with the
    /// lower Gibbs energy. Whether it would rather split into both is another question.
    /// </summary>
    /// <param name="pressure">In Pa.</param>
    /// <exception cref="SolutionNotFoundException">No density leads to this pressure.</exception>
    public double StableDensityAt(double pressure) => FindStableDensity(pressure) ?? throw NotFound("density", pressure);

    /// <summary>The same as <see cref="StableDensityAt"/>, or null if no density leads to this pressure.</summary>
    public double? FindStableDensity(double pressure) =>
        MoreStableOf(GasDensityAt(pressure), LiquidDensityAt(pressure), pressure);

    /// <summary>
    /// The same as <see cref="FindStableDensity"/> when gas and liquid were found in another way. This does not look for the
    /// branches.
    /// </summary>
    /// <param name="gas">The density of the gas in mol/m³, or null if there is none at this pressure.</param>
    /// <param name="liquid">The density of the liquid in mol/m³, or null if there is none at this pressure.</param>
    /// <param name="pressure">In Pa.</param>
    public double? MostStableOf(double? gas, double? liquid, double pressure) =>
        MoreStableOf(gas is { } found && IsArtefactOfGas(found, pressure) ? null : gas, liquid, pressure);

    /// <summary>
    /// The pressures in Pa at which the gas ends and the liquid begins. Normally, a gas can be compressed to a pressure that is
    /// higher than that of a liquid that is about to boil. If a multi-fluid equation has another loop between them, it can be
    /// the other way round, and in between there is no uniform mixture at all.
    /// </summary>
    public (double EndOfGas, double StartOfLiquid) PressuresAtEnds =>
        (PressureAt(_branches.Value.Gas.Highest), PressureAt(_branches.Value.Liquid.Lowest));

    /// <summary>The density in mol/m³ of a phase that is known.</summary>
    /// <param name="pressure">In Pa.</param>
    /// <param name="phase">
    /// Gas or liquid. The names of supercritical phases stand for the side that they are closer to. If there is no such
    /// density, they also allow the other one.
    /// </param>
    /// <exception cref="SolutionNotFoundException">The phase cannot exist at this pressure.</exception>
    /// <exception cref="UnsupportedInputException">The phase is not a uniform one.</exception>
    public double DensityAt(double pressure, Phase phase)
    {
        double? density = phase switch
        {
            Phase.Gas => GasDensityAt(pressure),
            Phase.Liquid => LiquidDensityAt(pressure),
            Phase.Supercritical or Phase.SupercriticalGas or Phase.CriticalPoint =>
                GasDensityAt(pressure) ?? LiquidDensityAt(pressure),
            Phase.SupercriticalLiquid => LiquidDensityAt(pressure) ?? GasDensityAt(pressure),
            _ => throw new UnsupportedInputException(
                $"Pressure and temperature do not determine the density for the phase {phase}. Give the vapour quality "
                + $"together with one of them."),
        };
        return density ?? throw NotFound($"{phase}", pressure);
    }

    /// <summary>
    /// The density in mol/m³ of the gas, or null if a gas becomes unstable before it reaches the pressure. If gas and liquid
    /// cannot be told apart, both methods return the only density.
    /// </summary>
    /// <param name="pressure">In Pa.</param>
    public double? GasDensityAt(double pressure)
    {
        if (_mixture.SolveForDensities(Temperature, pressure) is { } densities)
        {
            return FirstStable(densities);
        }

        double? density = _branches.Value.Gas.DensityAt(pressure, this);
        return density is { } found && HasTwoBranches && IsArtefactOfGas(found, pressure) ? null : density;
    }

    /// <summary>
    /// Whether a state is a gas, because the pressure rises all the way from zero density. This asks the equation itself. In a thin gas,
    /// for example of water with 5 % methanol at 310 K, the polynomials can end the branch too early, and then
    /// <see cref="GasDensityAt"/> finds nothing.
    /// </summary>
    /// <param name="density">In mol/m³.</param>
    public bool IsGas(double density)
    {
        const int Steps = 30;
        const double Decades = 3; // In an even thinner gas the pressure is proportional to the density.
        return Enumerable.Range(0, Steps + 1).All(i => IsStable(density * Math.Pow(10, -Decades * i / Steps)))
            && !IsArtefactOfGas(density, _atTemperature.PressureAt(density).Pressure);
    }

    /// <summary>The density in mol/m³ of the liquid, or null if a liquid of this pressure is unstable.</summary>
    /// <param name="pressure">In Pa.</param>
    public double? LiquidDensityAt(double pressure) => _mixture.SolveForDensities(Temperature, pressure) is { } densities
        ? FirstStable(densities.Reverse())
        : _branches.Value.Liquid.DensityAt(pressure, this);

    /// <summary>
    /// Whether the equation has lost the liquid that must exist at this temperature. Normally, the liquid begins at a pressure
    /// that is lower than the highest one of the gas, and there is a range in which both are possible. Far below the freezing
    /// point, some equations let it begin at a very high pressure, or stretch it at any density. For water that happens below
    /// about 235 K.
    /// </summary>
    /// <param name="pressure">In Pa.</param>
    public bool IsLiquidMissingAt(double pressure)
    {
        if (_mixture.SolveForDensities(Temperature, pressure) is not null || !HasTwoBranches
            || LiquidDensityAt(pressure) is not null)
        {
            return false;
        }

        // The end of the gas itself is not reliable. In the cold, it can lie so close to zero density that the polynomials
        // miss it.
        double startOfLiquid = PressuresAtEnds.StartOfLiquid;
        bool gasReachesLiquid = startOfLiquid <= 0 || GasDensityAt(startOfLiquid) is not null;
        return !gasReachesLiquid || PressureAt(_branches.Value.Liquid.Highest) < pressure;
    }

    /// <summary>
    /// Follows the curve from a density that is close to the wanted one, without looking for the branches. This is much
    /// faster, and right for small steps in temperature, pressure or composition.
    /// </summary>
    /// <param name="pressure">In Pa.</param>
    /// <param name="guess">In mol/m³.</param>
    /// <param name="isStrict">
    /// Whether to find nothing where rounding errors hide the end of a liquid. Otherwise a density just beyond it may be returned, at
    /// which the pressure is not quite reached.
    /// </param>
    /// <returns>
    /// The density in mol/m³, or null if the search fails or ends where the mixture is unstable. It may lie on the other
    /// branch, so compare it with the guess.
    /// </returns>
    public double? DensityNear(double pressure, double guess, bool isStrict = false)
    {
        // A close guess needs two or three steps. A search that takes longer or goes further has lost its way.
        const int MaximumSteps = 15;
        const double LargestRatio = 2;

        // At low pressure, rounding errors can be larger than the tolerance. A liquid close to its end, where the curve is nearly
        // level, would then be found or lost by chance.
        double rounding = PressureRounding * guess * _equation.GasConstant * Temperature / pressure;
        RootResult result = RootNearGuess.Householder(
            density =>
            {
                PressureAndSlopes p = _atTemperature.PressureAt(density);
                return (p.Pressure / pressure - 1, p.First / pressure, p.Second / pressure, p.Third / pressure);
            },
            guess,
            isStrict ? PressureTolerance : Math.Max(PressureTolerance, rounding),
            MaximumSteps,
            lowest: guess / LargestRatio,
            highest: guess * LargestRatio);
        return result.Found && IsStable(result.Root) ? result.Root : null;
    }

    private double? MoreStableOf(double? gas, double? liquid, double pressure) => (gas, liquid) switch
    {
        ({ } thin, { } dense) => ReducedGibbsEnergy(thin, pressure) <= ReducedGibbsEnergy(dense, pressure) ? thin : dense,
        _ => gas ?? liquid,
    };

    /// <summary>
    /// The Gibbs energy divided by R·T, without the parts that depend on temperature and composition only.
    /// </summary>
    private double ReducedGibbsEnergy(double density, double pressure) =>
        Math.Log(density)
        + _atTemperature.ResidualAt(density).Value
        + pressure / (density * _equation.GasConstant * Temperature);

    /// <summary>
    /// In a very cold gas, some equations let the pressure fall to huge negative values and rise again at a tiny density. The
    /// polynomials do not show that. But the fugacity does, which is an integral over all lower densities: that of a real
    /// gas is never much smaller than its pressure.
    /// </summary>
    private bool IsArtefactOfGas(double density, double pressure)
    {
        const double LowestLogCoefficient = -5;
        double idealDensity = pressure / (_equation.GasConstant * Temperature);
        return ReducedGibbsEnergy(density, pressure) - 1 - Math.Log(idealDensity) < LowestLogCoefficient;
    }

    private double PressureAt(double delta) => _atTemperature.PressureAt(delta * _equation.ReducingDensity).Pressure;

    private bool IsStable(double density) => _atTemperature.PressureAt(density).First > 0;

    private double? FirstStable(IEnumerable<double> densities) =>
        densities.Where(IsStable).Select(density => (double?)density).FirstOrDefault();

    private SolutionNotFoundException NotFound(string wanted, double pressure) => new(
        $"There is no {wanted} at {Temperature} K and {pressure} Pa for the composition {_mixture.Composition}.");

    /// <summary>
    /// Represents the curve by polynomials, whose extrema can all be found. The gas ends at the first maximum of the pressure,
    /// and the liquid begins at the last minimum.
    /// </summary>
    /// <remarks>
    /// Extrema at very high density are ignored. They have nothing to do with gas and liquid, and some equations have them at
    /// any temperature.
    /// </remarks>
    private Branches FindBranches()
    {
        const int Degree = 16;
        const double Accuracy = 1e-10;
        double highest = _mixture.HighestDensity / _equation.ReducingDensity;

        // The largest density of a maximum or minimum between gas and liquid.
        double largestExpected = Math.Min(3, highest);

        ChebyshevCurve curve = ChebyshevCurve.Fit(
            (lower, upper) => _atTemperature.ReducedPressureOn(lower, upper, Degree), 0, highest, Accuracy);
        double[] extrema = [.. ExtremaOf(curve)];
        double[] maxima = [.. extrema.Where(delta => CurvatureAt(delta) < 0)];
        double[] minima = [.. extrema.Where(delta => CurvatureAt(delta) > 0)];

        var gas = new Branch(curve, 0, NextMaximum(after: 0));
        if (gas.Highest >= largestExpected)
        {
            return new Branches(gas, gas, IsDivided: false);
        }

        double startOfLiquid = StartOfLiquid();
        var liquid = new Branch(curve, startOfLiquid, NextMaximum(after: startOfLiquid));
        return new Branches(gas, liquid, IsDivided: true);

        double StartOfLiquid()
        {
            // In a very cold liquid the minimum can lie a little higher than expected. It is a real one if the liquid can be
            // stretched there. Otherwise it is one of those that are ignored.
            double start = minima.Where(delta => delta <= largestExpected || PressureAt(delta) < 0)
                .DefaultIfEmpty(minima.FirstOrDefault(highest)).Last();

            // The pressure of a liquid rises up to the density of liquids. If it does not, this is one of the artefacts, and
            // the liquid begins later. That happens far below the melting point, for example of water.
            return NextMaximum(after: start) >= largestExpected
                ? start
                : minima.Where(delta => delta > start).DefaultIfEmpty(highest).First();
        }

        double NextMaximum(double after) => maxima.Where(delta => delta > after).DefaultIfEmpty(highest).First();

        double CurvatureAt(double delta) => _atTemperature.PressureAt(delta * _equation.ReducingDensity).Second;
    }

    /// <summary>All points in ascending order at which the curve is level, also those between two of its pieces.</summary>
    private static IEnumerable<double> ExtremaOf(ChebyshevCurve curve)
    {
        double slopeBefore = 1;
        foreach (ChebyshevSeries slope in curve.Pieces.Select(piece => piece.Derivative()))
        {
            if (slopeBefore > 0 != slope.At(slope.Lower) > 0)
            {
                yield return slope.Lower;
            }

            foreach (double root in slope.Roots())
            {
                yield return root;
            }

            slopeBefore = slope.At(slope.Upper);
        }
    }

    /// <param name="Gas">From zero density up to the first maximum of the pressure.</param>
    /// <param name="Liquid">
    /// Above the last minimum of the pressure. The same as <paramref name="Gas"/> if the pressure rises steadily.
    /// </param>
    /// <param name="IsDivided">Whether they are different.</param>
    private sealed record Branches(Branch Gas, Branch Liquid, bool IsDivided);

    /// <summary>A part of the curve on which the pressure rises with density.</summary>
    /// <param name="Curve">p / (rho_r·R·T) as a function of rho / rho_r.</param>
    /// <param name="Lowest">Start of the branch as rho / rho_r.</param>
    /// <param name="Highest">End of the branch as rho / rho_r.</param>
    private sealed record Branch(ChebyshevCurve Curve, double Lowest, double Highest)
    {
        public double? DensityAt(double pressure, Isotherm isotherm)
        {
            EquationOfState equation = isotherm._equation;
            double idealDensity = pressure / (equation.GasConstant * isotherm.Temperature);
            double reducedPressure = idealDensity / equation.ReducingDensity;

            // No fluid is so much denser than an ideal gas, and the equation cannot be evaluated at zero.
            const double LargestDeviationFromIdealGas = 1e-8;
            double lowest = Math.Max(Lowest, LargestDeviationFromIdealGas * reducedPressure);
            if (lowest >= Highest)
            {
                return null;
            }

            RisingRoot root = RisingFunction.FindRoot(
                density =>
                {
                    PressureAndSlopes p = isotherm._atTemperature.PressureAt(density);
                    return (p.Pressure / pressure - 1, p.First / pressure);
                },
                lowest * equation.ReducingDensity,
                Highest * equation.ReducingDensity,
                ApproximateDensityAt(reducedPressure, lowest) * equation.ReducingDensity,
                PressureTolerance);

            // In a very cold gas, the true end of the branch can lie so close to zero that the polynomials miss it. Then the
            // search ends behind it, where the pressure falls.
            return root.Position == RootPosition.InRange && isotherm.IsStable(root.X) ? root.X : null;
        }

        /// <summary>The density on the polynomials, which are much faster than the equation.</summary>
        private double ApproximateDensityAt(double reducedPressure, double lowest)
        {
            RootResult root = BracketedRoot.Brent(
                delta => Curve.At(delta) - reducedPressure, lowest, Highest, absoluteTolerance: 1e-9 * Highest);
            return root.Found ? root.Root : reducedPressure;
        }
    }
}
