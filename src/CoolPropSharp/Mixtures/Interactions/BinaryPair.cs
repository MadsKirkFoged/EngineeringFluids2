using CoolPropSharp.Data;
using CoolPropSharp.Data.Reading;

namespace CoolPropSharp.Mixtures.Interactions;

/// <summary>
/// The parameters of two fluids as they stand in a data file, in one of two forms. Both lead to a
/// <see cref="BinaryInteraction"/>.
/// </summary>
/// <param name="FirstCasNumber">CAS number of the fluid that comes first.</param>
/// <param name="SecondCasNumber">CAS number of the other one.</param>
/// <param name="Description">The names of both, for messages.</param>
internal abstract record BinaryPair(string FirstCasNumber, string SecondCasNumber, string Description)
{
    /// <summary>F, the factor of the departure function.</summary>
    public double DepartureFactor { get; private init; }

    /// <summary>Name of the departure function, or null when there is none.</summary>
    public string? DepartureFunction { get; private init; }

    /// <summary>The parameters for these fluids, which can be given in any order. The result has the same order.</summary>
    public BinaryInteraction InteractionOf(FluidData first, FluidData second)
    {
        bool isReversed = first.Identity.CasNumber != FirstCasNumber;
        BinaryInteraction means = isReversed
            ? Means(second.EquationOfState, first.EquationOfState).Reversed()
            : Means(first.EquationOfState, second.EquationOfState);
        return means with { DepartureFactor = DepartureFactor, DepartureFunction = DepartureFunction };
    }

    /// <summary>beta and gamma, with the fluids in the order of the record.</summary>
    protected abstract BinaryInteraction Means(EquationOfStateData first, EquationOfStateData second);

    /// <exception cref="InvalidFluidDataException">The record has neither of the two forms.</exception>
    public static BinaryPair Read(DataNode node)
    {
        string first = node.Text("CAS1");
        string second = node.Text("CAS2");
        string description = $"{node.Text("Name1")} and {node.Text("Name2")}";
        BinaryPair pair = node.Has("xi")
            ? new ShiftedMeanPair(first, second, description, node.Number("xi"), node.Number("zeta"))
            : new WeightedMeanPair(first, second, description, new BinaryInteraction
            {
                TemperatureBeta = node.Number("betaT"),
                TemperatureGamma = node.Number("gammaT"),
                VolumeBeta = node.Number("betaV"),
                VolumeGamma = node.Number("gammaV"),
            });

        double factor = node.Number("F");
        return factor == 0
            ? pair
            : pair with { DepartureFactor = factor, DepartureFunction = node.Text("function") };
    }
}

/// <summary>beta and gamma for temperature and volume, as in GERG-2008.</summary>
/// <param name="FirstCasNumber">CAS number of the fluid that comes first.</param>
/// <param name="SecondCasNumber">CAS number of the other one.</param>
/// <param name="Description">The names of both.</param>
/// <param name="Parameters">The parameters, still without the departure function.</param>
internal sealed record WeightedMeanPair(
    string FirstCasNumber, string SecondCasNumber, string Description, BinaryInteraction Parameters)
    : BinaryPair(FirstCasNumber, SecondCasNumber, Description)
{
    /// <inheritdoc/>
    protected override BinaryInteraction Means(EquationOfStateData first, EquationOfStateData second) => Parameters;
}

/// <summary>
/// Shifts of the mean reducing temperature and of the mean reducing molar volume:
/// T_r = sum_i x_i·T_i + x_1·x_2·Xi and v_r = sum_i x_i·v_i + x_1·x_2·Zeta.
/// </summary>
/// <remarks>
/// E. W. Lemmon and R. T. Jacobsen, J. Phys. Chem. Ref. Data 33 (2004) 593, use this form for refrigerants. For two
/// components, the form of GERG-2008 with beta = 1 and the gammas below is exactly the same function.
/// </remarks>
/// <param name="FirstCasNumber">CAS number of the fluid that comes first.</param>
/// <param name="SecondCasNumber">CAS number of the other one.</param>
/// <param name="Description">The names of both.</param>
/// <param name="Xi">In K.</param>
/// <param name="Zeta">In m³/mol.</param>
internal sealed record ShiftedMeanPair(
    string FirstCasNumber, string SecondCasNumber, string Description, double Xi, double Zeta)
    : BinaryPair(FirstCasNumber, SecondCasNumber, Description)
{
    /// <inheritdoc/>
    protected override BinaryInteraction Means(EquationOfStateData first, EquationOfStateData second)
    {
        (double t1, double t2) = (first.Reducing.Temperature, second.Reducing.Temperature);
        (double v1, double v2) = (1 / first.Reducing.MolarDensity, 1 / second.Reducing.MolarDensity);
        return new BinaryInteraction
        {
            TemperatureBeta = 1,
            TemperatureGamma = (t1 + t2 + Xi) / (2 * Math.Sqrt(t1 * t2)),
            VolumeBeta = 1,
            VolumeGamma = 4 * (v1 + v2 + Zeta) / Math.Pow(Math.Cbrt(v1) + Math.Cbrt(v2), 3),
        };
    }
}
