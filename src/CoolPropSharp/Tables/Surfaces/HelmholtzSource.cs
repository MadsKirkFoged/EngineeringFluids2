using System.Collections.Immutable;
using CoolPropSharp.PureFluids.Equilibrium;
using CoolPropSharp.Transport.CorrespondingStates;

namespace CoolPropSharp.Tables.Surfaces;

/// <summary>Takes the tables from the Helmholtz energy equation of a fluid.</summary>
internal sealed class HelmholtzSource(PureFluidModel model)
    : SurfaceSource(model, SaturationOf(model))
{
    /// <summary>
    /// The pressures up to this multiple of the critical one get a region of their own, as those below do.
    /// </summary>
    private const double EndOfNearCritical = 1.1;

    /// <summary>
    /// Relative distance of the regions from the critical pressure itself. In this gap the equations are used.
    /// </summary>
    private const double GapAtCriticalPressure = 1e-10;

    /// <summary>
    /// Relative distances from the critical temperature at which the polynomials for the saturation curve can end. The
    /// first one is right for a pure fluid. The curves of some blends have a kink or a jump shortly before their end.
    /// </summary>
    private static readonly double[] s_gapsAtCriticalTemperature = [1e-6, 0.01, 0.03];

    private readonly PureFluidModel _withoutEstimates = model.With(DiluteGasEstimate.Never);
    private readonly PureFluidModel _onlyEstimates = model.With(DiluteGasEstimate.Always);

    /// <inheritdoc/>
    public override string Name => "HEOS";

    /// <inheritdoc/>
    public override double HighestBoilingPressure { get; } =
        Math.Min(model.Equations.Limits.HighestSaturationPressure, model.Constant(Property.CriticalPressure));

    /// <inheritdoc/>
    /// <remarks>
    /// The pressures of a blend are fitted curves. Close to the critical point they leave the range in which the
    /// equation has a liquid. For R410A the density of the boiling liquid then jumps from 481 to 441 kg/m³ at 344.415 K.
    /// </remarks>
    protected override bool HasJumpsOnSaturationCurve => model.Equations.Saturation is BlendSaturation;

    /// <inheritdoc/>
    public override ImmutableArray<Region> RegionsFor(SurfaceKind kind, double lowestPressure) =>
        kind == SurfaceKind.TemperatureDensity
            ? new DensityRegions(this).All()
            : PressureRegions(kind, lowestPressure);

    /// <inheritdoc/>
    public override bool IsInGapAtCriticalPressure(double pressure) =>
        Math.Abs(pressure / CriticalPressure - 1) <= GapAtCriticalPressure;

    /// <inheritdoc/>
    /// <remarks>
    /// Estimates of viscosity and conductivity jump where they begin, and a jump disturbs the table of a whole region.
    /// So they are missing here, and <see cref="HoleFiller"/> adds them without a jump.
    /// </remarks>
    public override FluidState StateAt(SurfaceKind kind, double primary, double secondary) =>
        _withoutEstimates.StateAt(kind.Primary, primary, kind.Secondary, secondary);

    /// <inheritdoc/>
    public override bool HasEstimates { get; } = model.Transport.HaveEstimates;

    /// <inheritdoc/>
    public override FluidState EstimateAt(SurfaceKind kind, double primary, double secondary) =>
        _onlyEstimates.StateAt(kind.Primary, primary, kind.Secondary, secondary);

    /// <inheritdoc/>
    public override bool IsKnownEverywhere(Property property) =>
        !model.Transport.MayBeIncomplete || new TransportCoverage(this).IsComplete(property);

    private ImmutableArray<Region> PressureRegions(SurfaceKind kind, double lowestPressure)
    {
        double critical = CriticalPressure;
        double endOfNear = EndOfNearCritical * critical;
        AxisScale nearAbove = AxisScale.DenseAtLowerEnd(
            (1 + GapAtCriticalPressure) * critical, endOfNear);

        var borders = new PressureBorders(this, kind);
        Region Supercritical(string name, AxisScale range) =>
            new(name, range, borders.Coldest(range, LowestTemperature), borders.Isotherm(range, HighestTemperature));

        // The equations of some fluids end so close to the critical pressure that there is no such region.
        ImmutableArray<Region> supercritical = endOfNear < HighestPressure
            ? [Supercritical("supercritical", AxisScale.Logarithmic(endOfNear, HighestPressure))]
            : [];

        return
        [
            .. RegionsOfBothPhases(borders, lowestPressure, (1 - GapAtCriticalPressure) * critical),
            Supercritical("just above the critical pressure", nearAbove),
            .. supercritical,
        ];
    }

    private static ISaturation SaturationOf(PureFluidModel model)
    {
        double critical = model.Equations.Limits.HighestSaturationTemperature;
        foreach (double gap in s_gapsAtCriticalTemperature)
        {
            try
            {
                return new PolynomialSaturation(
                    model, model.Constant(Property.TriplePointTemperature), critical * (1 - gap));
            }
            catch (SolutionNotFoundException)
            {
                // The curve is not smooth up to there.
            }
        }

        return new ModelSaturation(model);
    }
}
