using CoolPropSharp.Data;
using CoolPropSharp.Helmholtz;

namespace CoolPropSharp.Combustion;

/// <summary>
/// The enthalpy of a substance as an ideal gas. It is zero for the elements at 25 °C, so that enthalpies of different substances
/// can be subtracted.
/// </summary>
/// <param name="fluid">The substance.</param>
/// <param name="formationEnthalpy">Enthalpy of formation at 25 °C in J/mol.</param>
internal sealed class IdealGasEnthalpy(FluidData fluid, double formationEnthalpy)
{
    /// <summary>25 °C in K, to which enthalpies of formation belong.</summary>
    public const double ReferenceTemperature = 298.15;

    private readonly HelmholtzEnergy _idealGas = HelmholtzEnergyFactory.CreateIdealGas(fluid.EquationOfState);

    /// <summary>The enthalpy in J/mol.</summary>
    /// <param name="temperature">In K.</param>
    public double At(double temperature) =>
        formationEnthalpy + FromEquationOfState(temperature) - FromEquationOfState(ReferenceTemperature);

    private double FromEquationOfState(double temperature)
    {
        // The density has no influence on the enthalpy of an ideal gas.
        const double AnyReducedDensity = 1;
        EquationOfStateData equation = fluid.EquationOfState;
        double tau = equation.Reducing.Temperature / temperature;
        return equation.GasConstant * temperature * (1 + tau * _idealGas.At(tau, AnyReducedDensity).Tau);
    }
}
