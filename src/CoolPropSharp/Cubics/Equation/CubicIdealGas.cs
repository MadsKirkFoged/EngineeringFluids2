using System.Collections.Immutable;
using CoolPropSharp.Data;
using CoolPropSharp.Helmholtz;
using CoolPropSharp.Helmholtz.IdealGas;

namespace CoolPropSharp.Cubics;

/// <summary>The Helmholtz energy of a fluid as an ideal gas, which determines its heat capacity.</summary>
/// <param name="Terms">Its terms. They are functions of ReducingTemperature / T and rho / ReducingDensity.</param>
/// <param name="ReducingTemperature">In K. Usually the critical temperature.</param>
/// <param name="ReducingDensity">
/// In mol/m³. Usually the critical density as it was measured, not that of the cubic equation. Null when the data does not
/// tell it; it only shifts the entropy.
/// </param>
internal sealed record CubicIdealGas(
    ImmutableArray<HelmholtzTermData> Terms, double ReducingTemperature, double? ReducingDensity)
{
    /// <summary>What is added to enthalpy and entropy because another reference state was chosen.</summary>
    public CaloricShift Shift { get; init; }

    /// <summary>Returns the same energy as a function of 1 K / T and rho / (1 mol/m³), the variables of cubic equations.</summary>
    /// <param name="usualDensity">The reducing density in mol/m³ if the data does not tell it.</param>
    /// <param name="gasConstant">R in J/(mol·K).</param>
    public HelmholtzEnergy ToHelmholtzEnergy(double usualDensity, double gasConstant)
    {
        var fromData = new RescaledTerm(
            HelmholtzEnergyFactory.Create(Terms, ReducingTemperature),
            factor: 1,
            ReducingTemperature / CubicMixtureEquation.ReducingTemperature,
            CubicMixtureEquation.ReducingDensity / (ReducingDensity ?? usualDensity));
        return Shift == default
            ? new HelmholtzEnergy([fromData])
            : new HelmholtzEnergy([fromData, new OffsetTerm(
                -Shift.Entropy / gasConstant,
                Shift.Enthalpy / (gasConstant * CubicMixtureEquation.ReducingTemperature))]);
    }
}
