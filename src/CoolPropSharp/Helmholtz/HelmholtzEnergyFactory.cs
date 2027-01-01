using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Helmholtz.IdealGas;
using CoolPropSharp.Helmholtz.Residual;

namespace CoolPropSharp.Helmholtz;

/// <summary>
/// Turns the coefficients read from a data file into terms that can be evaluated.
/// </summary>
internal static class HelmholtzEnergyFactory
{
    /// <summary>The residual part: what distinguishes the real fluid from an ideal gas.</summary>
    public static HelmholtzEnergy CreateResidual(EquationOfStateData equation) =>
        Create(equation.ResidualTerms, equation.Reducing.Temperature);

    /// <summary>The ideal-gas part, including the reference state for enthalpy and entropy.</summary>
    public static HelmholtzEnergy CreateIdealGas(EquationOfStateData equation)
    {
        double reducingTemperature = equation.Reducing.Temperature;
        HelmholtzEnergy fromFile = Create(equation.IdealGasTerms, reducingTemperature, equation.IdealGasPrefactor);
        if (equation.CaloricShift == default)
        {
            return fromFile;
        }

        double gasConstant = equation.GasConstant * equation.IdealGasPrefactor;
        return fromFile.With(new OffsetTerm(
            -equation.CaloricShift.Entropy / gasConstant,
            equation.CaloricShift.Enthalpy / (gasConstant * reducingTemperature)));
    }

    /// <param name="terms">The coefficients.</param>
    /// <param name="reducingTemperature">The temperature in K that forms tau = reducingTemperature / T.</param>
    /// <param name="prefactor">Constant that multiplies the sum of the terms.</param>
    public static HelmholtzEnergy Create(
        ImmutableArray<HelmholtzTermData> terms, double reducingTemperature, double prefactor = 1) =>
        new([.. terms.Select(term => CreateTerm(term, reducingTemperature))], prefactor);

    private static IHelmholtzTerm CreateTerm(HelmholtzTermData data, double reducingTemperature) => data switch
    {
        ExponentialTermData term => new ExponentialTerm(term.Rows),
        GaussianTermData term => new GaussianTerm(term.Rows),
        NonAnalyticTermData term => new NonAnalyticTerm(term.Rows),
        GaoBTermData term => new GaoBTerm(term.Rows),
        AssociatingTermData term => new AssociatingTerm(term),
        ReadyTermData term => term.Term,

        LeadTermData term => new LeadTerm(term.A1, term.A2),
        OffsetTermData term => new OffsetTerm(term.A1, term.A2),
        LogTauTermData term => new LogTauTerm(term.A),
        PowerTermData term => new PowerTerm(term.Rows),
        PlanckEinsteinTermData term => new PlanckEinsteinTerm(term.Rows),
        HeatCapacityPolynomialData term => new HeatCapacityPolynomialTerm(term),
        HyperbolicTermData term => new HyperbolicTerm(term, reducingTemperature),

        _ => throw new ArgumentException($"There is no term class for {data.GetType().Name}.", nameof(data)),
    };
}
