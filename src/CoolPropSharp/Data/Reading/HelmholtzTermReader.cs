using System.Collections.Immutable;

namespace CoolPropSharp.Data.Reading;

/// <summary>
/// Reads the lists "alphar" and "alpha0" of an equation of state. Several kinds of block in the files are special
/// cases of the same formula; they are read into the same record.
/// </summary>
internal static class HelmholtzTermReader
{
    private const string ResidualPrefix = "ResidualHelmholtz";
    private const string IdealGasPrefix = "IdealGasHelmholtz";

    /// <summary>Kinds that may appear only once. A second block would almost certainly be a mistake.</summary>
    private static readonly string[] s_singleKinds =
    [
        ResidualPrefix + "NonAnalytic", ResidualPrefix + "GaoB", ResidualPrefix + "Associating",
        IdealGasPrefix + "Lead", IdealGasPrefix + "LogTau", IdealGasPrefix + "Power",
        IdealGasPrefix + "CP0Constant", IdealGasPrefix + "CP0PolyT",
    ];

    /// <summary>In the Aly-Lee equation a coefficient this small means that the part is absent.</summary>
    private const double SmallestAlyLeeCoefficient = 1e-14;

    /// <summary>Reads the residual part.</summary>
    public static ImmutableArray<HelmholtzTermData> ReadResidualTerms(ImmutableArray<DataNode> blocks)
    {
        RejectRepeatedBlocks(blocks);
        return [.. blocks.Select(ReadResidualTerm)];
    }

    /// <summary>Reads the ideal-gas part. The file of cubic equations uses the same blocks.</summary>
    public static ImmutableArray<HelmholtzTermData> ReadIdealGasTerms(ImmutableArray<DataNode> blocks)
    {
        RejectRepeatedBlocks(blocks);
        return [.. blocks.SelectMany(ReadIdealGasTerm)];
    }

    private static void RejectRepeatedBlocks(ImmutableArray<DataNode> blocks)
    {
        foreach (string kind in s_singleKinds)
        {
            DataNode[] sameKind = [.. blocks.Where(block => block.Text("type") == kind)];
            if (sameKind.Length > 1)
            {
                throw sameKind[1].Error($"there can be only one block of type \"{kind}\"");
            }
        }
    }

    // ---- Residual terms ----

    private static HelmholtzTermData ReadResidualTerm(DataNode block) => block.Text("type") switch
    {
        ResidualPrefix + "Power" => new ExponentialTermData(block.Rows(
            row => ExponentialCoefficients.WithDensityDecay(row["n"], row["d"], row["t"], row["l"]),
            "n", "d", "t", "l")),

        ResidualPrefix + "Exponential" => new ExponentialTermData(block.Rows(
            row => ExponentialCoefficients.WithDensityDecay(row["n"], row["d"], row["t"], row["l"], c: row["g"]),
            "n", "d", "t", "l", "g")),

        ResidualPrefix + "Lemmon2005" => new ExponentialTermData(block.Rows(
            row => ExponentialCoefficients.WithDoubleDecay(row["n"], row["d"], row["t"], row["l"], row["m"]),
            "n", "d", "t", "l", "m")),

        ResidualPrefix + "DoubleExponential" => new ExponentialTermData(block.Rows(
            row => ExponentialCoefficients.WithDoubleDecay(
                row["n"], row["d"], row["t"], row["ld"], row["lt"], c: row["gd"], omega: row["gt"]),
            "n", "d", "t", "ld", "lt", "gd", "gt")),

        ResidualPrefix + "Gaussian" => new GaussianTermData(block.Rows(
            row => new GaussianCoefficients(
                row["n"], row["d"], row["t"], row["eta"], row["epsilon"], row["beta"], row["gamma"]),
            "n", "d", "t", "eta", "epsilon", "beta", "gamma")),

        ResidualPrefix + "GaoB" => new GaoBTermData(block.Rows(
            row => new GaoBCoefficients(
                row["n"], row["d"], row["t"], row["eta"], row["beta"], row["gamma"], row["epsilon"], row["b"]),
            "n", "d", "t", "eta", "beta", "gamma", "epsilon", "b")),

        ResidualPrefix + "NonAnalytic" => new NonAnalyticTermData(block.Rows(
            row => new NonAnalyticCoefficients(
                row["n"], row["a"], row["b"], row["beta"], row["A"], row["B"], row["C"], row["D"]),
            "n", "a", "b", "beta", "A", "B", "C", "D")),

        ResidualPrefix + "Associating" => new AssociatingTermData(
            block.Number("a"),
            block.Number("m"),
            block.Number("epsilonbar"),
            block.Number("vbarn"),
            block.Number("kappabar")),

        var unknown => throw block.Error($"\"{unknown}\" is not a known type of residual term"),
    };

    // ---- Ideal-gas terms ----

    private static IEnumerable<HelmholtzTermData> ReadIdealGasTerm(DataNode block) => block.Text("type") switch
    {
        IdealGasPrefix + "Lead" => [new LeadTermData(block.Number("a1"), block.Number("a2"))],

        IdealGasPrefix + "EnthalpyEntropyOffset" =>
            [new OffsetTermData(block.Number("a1"), block.Number("a2"), block.Text("reference"))],

        IdealGasPrefix + "LogTau" => [new LogTauTermData(block.Number("a"))],

        IdealGasPrefix + "Power" => [new PowerTermData(block.Powers("n", "t"))],

        IdealGasPrefix + "PlanckEinstein" => [new PlanckEinsteinTermData(block.Rows(
            row => PlanckEinsteinCoefficients.Vibration(row["n"], row["t"]), "n", "t"))],

        IdealGasPrefix + "PlanckEinsteinFunctionT" => [ReadVibrationTemperatures(block)],

        IdealGasPrefix + "PlanckEinsteinGeneralized" => [new PlanckEinsteinTermData(block.Rows(
            row => new PlanckEinsteinCoefficients(row["n"], row["t"], row["c"], row["d"]), "n", "t", "c", "d"))],

        IdealGasPrefix + "CP0Constant" =>
            [HeatCapacityPolynomial(block, [new PowerCoefficients(block.Number("cp_over_R"), 0)])],

        IdealGasPrefix + "CP0PolyT" => [HeatCapacityPolynomial(block, block.Powers("c", "t"))],

        IdealGasPrefix + "CP0AlyLee" => ReadAlyLee(block),

        IdealGasPrefix + "GERG2004Sinh" => [ReadHyperbolicTerm(block, isSinh: true)],

        IdealGasPrefix + "GERG2004Cosh" => [ReadHyperbolicTerm(block, isSinh: false)],

        var unknown => throw block.Error($"\"{unknown}\" is not a known type of ideal-gas term"),
    };

    /// <summary>Reads vibrations given by a temperature v in K instead of a reduced temperature v/Tc.</summary>
    private static PlanckEinsteinTermData ReadVibrationTemperatures(DataNode block)
    {
        double criticalTemperature = block.Number("Tcrit");
        return new PlanckEinsteinTermData(block.Rows(
            row => PlanckEinsteinCoefficients.Vibration(row["n"], row["v"] / criticalTemperature), "n", "v"));
    }

    private static HeatCapacityPolynomialData HeatCapacityPolynomial(
        DataNode block, ImmutableArray<PowerCoefficients> rows) =>
        new(rows, block.Number("Tc"), block.Number("T0"));

    private static HyperbolicTermData ReadHyperbolicTerm(DataNode block, bool isSinh) => new(
        isSinh,
        block.Rows(row => new HyperbolicCoefficients(row["n"], row["theta"]), "n", "theta"),
        block.Number("Tcrit"));

    /// <summary>
    /// Reads the heat capacity equation of Aly and Lee, Fluid Phase Equilibria 6 (1981) 169:
    /// c_p/R = A + B·((C/T)/sinh(C/T))² + D·((E/T)/cosh(E/T))². The hyperbolic parts have the form of a
    /// Planck-Einstein term with twice the characteristic temperature.
    /// </summary>
    private static IEnumerable<HelmholtzTermData> ReadAlyLee(DataNode block)
    {
        if (block.Numbers("c") is not [double a, double b, double c, double d, double e])
        {
            throw block.Error("\"c\" must have the five numbers of the Aly-Lee equation");
        }

        double criticalTemperature = block.Number("Tc");
        var vibrations = ImmutableArray.CreateBuilder<PlanckEinsteinCoefficients>();

        if (Math.Abs(a) > SmallestAlyLeeCoefficient)
        {
            yield return HeatCapacityPolynomial(block, [new PowerCoefficients(a, 0)]);
        }

        if (Math.Abs(b) > SmallestAlyLeeCoefficient)
        {
            vibrations.Add(new PlanckEinsteinCoefficients(b, -2 * c / criticalTemperature, C: 1, D: -1));
        }

        if (Math.Abs(d) > SmallestAlyLeeCoefficient)
        {
            vibrations.Add(new PlanckEinsteinCoefficients(-d, -2 * e / criticalTemperature, C: 1, D: 1));
        }

        yield return new PlanckEinsteinTermData(vibrations.ToImmutable());
    }
}
