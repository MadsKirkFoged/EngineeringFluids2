using CoolPropSharp.Data;
using CoolPropSharp.PureFluids;

namespace CoolPropSharp.Mixtures.Interactions;

/// <summary>
/// Estimates how far the reducing temperature of two fluids is from the mean, from the corresponding states of both.
/// </summary>
/// <remarks>
/// E. W. Lemmon and M. O. McLinden, Method for estimating mixture equation of state parameters, IIR conference, Paderborn 2001.
/// The formula is taken from eq. (4) of https://tsapps.nist.gov/publication/get_pdf.cfm?pub_id=831869:
/// zeta·(T_1/T_2) = 40.4 - 25.03·2^m with m = (T_1·p_2·omega_2)/(T_2·p_1·omega_1), critical temperatures T and pressures p and
/// acentric factors omega. Fluid 1 has the smaller dipole moment. The reducing volume is the mean, and there is no departure
/// function.
/// </remarks>
internal static class LemmonMcLindenRule
{
    /// <summary>In K.</summary>
    private const double Constant = 40.4;

    /// <summary>In K.</summary>
    private const double Factor = -25.03;

    /// <summary>
    /// Lowest reducing temperature of equal amounts, in units of the mean critical temperature. For fluids that are very
    /// different, for example nitrogen with R22, the rule goes far below it. That is wrong by more than 4 % for each of the 98
    /// pairs with fitted parameters that this limit excludes, and by up to 18 % for the others.
    /// </summary>
    private const double LowestAtEqualAmounts = 0.9;

    /// <summary>The parameters of two fluids in this order.</summary>
    /// <exception cref="UnknownFluidException">
    /// A dipole moment is not known, or both are equal, so that the rule does not say which fluid is the first one. Or the fluids
    /// are too different, for example methane or a noble gas with a larger molecule.
    /// </exception>
    public static BinaryInteraction Of(FluidData first, FluidData second)
    {
        double ofFirst = DipoleMomentOf(first);
        double ofSecond = DipoleMomentOf(second);
        if (ofFirst == ofSecond)
        {
            throw new UnknownFluidException(
                $"{first.Identity.Name} and {second.Identity.Name} have the same dipole moment of {ofFirst} D. The rule of Lemmon "
                + $"and McLinden needs two different ones. {OtherRule}");
        }

        double shift = ofFirst < ofSecond ? Shift(first, second) : Shift(second, first);
        return new ShiftedMeanPair(
            first.Identity.CasNumber, second.Identity.CasNumber, $"{first.Identity.Name} and {second.Identity.Name}", shift, Zeta: 0)
            .InteractionOf(first, second);
    }

    private static string OtherRule =>
        $"{nameof(InteractionEstimate)}.{nameof(InteractionEstimate.Linear)} estimates every pair.";

    /// <summary>zeta in K, by which T_r = sum_i x_i·T_i + x_1·x_2·zeta differs from the mean.</summary>
    private static double Shift(FluidData lessPolar, FluidData morePolar)
    {
        FluidLimits a = new PureFluidEquations(lessPolar, PureFluidOptions.Default).Limits;
        FluidLimits b = new PureFluidEquations(morePolar, PureFluidOptions.Default).Limits;
        double exponent = a.CriticalTemperature * b.CriticalPressure * morePolar.EquationOfState.AcentricFactor
            / (b.CriticalTemperature * a.CriticalPressure * lessPolar.EquationOfState.AcentricFactor);
        double shift = (Constant + Factor * Math.Pow(2, exponent)) * b.CriticalTemperature / a.CriticalTemperature;
        double mean = (a.CriticalTemperature + b.CriticalTemperature) / 2;

        // The acentric factor of hydrogen and helium is negative. The rule was not made for that.
        return exponent > 0 && mean + shift / 4 >= LowestAtEqualAmounts * mean
            ? shift
            : throw new UnknownFluidException(
                $"{lessPolar.Identity.Name} and {morePolar.Identity.Name} are too different for the rule of Lemmon and McLinden. "
                + $"{OtherRule}");
    }

    private static double DipoleMomentOf(FluidData fluid) => DipoleMoments.Find(fluid) ?? throw new UnknownFluidException(
        $"The rule of Lemmon and McLinden needs the dipole moment of {fluid.Identity.Name}, which is not known. {OtherRule}");
}
