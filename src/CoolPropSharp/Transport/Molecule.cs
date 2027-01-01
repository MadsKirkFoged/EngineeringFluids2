using CoolPropSharp.Data;
using CoolPropSharp.Helmholtz;

namespace CoolPropSharp.Transport;

/// <summary>
/// The size of a molecule and the strength of its attraction, as parameters of the Lennard-Jones potential. The kinetic
/// theory of gases calculates the viscosity of the dilute gas from them.
/// </summary>
/// <param name="Diameter">Collision diameter sigma in m.</param>
/// <param name="WellDepth">Depth of the potential divided by the Boltzmann constant, epsilon/k, in K.</param>
internal sealed record Molecule(double Diameter, double WellDepth)
{
    /// <summary>
    /// The value that the correlations were made with. A newer value would change them in the seventh digit.
    /// </summary>
    public const double AvogadroConstant = 6.02214129e23;

    /// <summary>
    /// Uses the parameters of the data file or, if there are none, estimates them from the reducing point of the
    /// equation of state as recommended by T.-H. Chung et al., Ind. Eng. Chem. Res. 27 (1988) 671.
    /// </summary>
    public static Molecule Create(LennardJonesData? data, EquationOfState equation) => data is not null
        ? new Molecule(data.Diameter, data.WellDepth)
        : new Molecule(
            0.809e-9 / Math.Cbrt(equation.ReducingDensity / 1000),
            equation.ReducingTemperature / 1.2593);

    /// <summary>Volume sigma³ of one mole of molecules in m³/mol.</summary>
    public double MolarVolume => AvogadroConstant * Math.Pow(Diameter, 3);

    private double DiameterInNanometres => Diameter * 1e9;

    /// <summary>Returns the reduced temperature T* = T / (epsilon/k).</summary>
    public double ReducedTemperature(double temperature) => temperature / WellDepth;

    /// <summary>Returns the viscosity in Pa·s of a dilute gas from the kinetic theory.</summary>
    /// <param name="temperature">In K.</param>
    /// <param name="molarMass">In kg/mol.</param>
    public double DiluteViscosity(double temperature, double molarMass) => DiluteViscosity(
        temperature, molarMass, 26.692e-9, CollisionIntegral(ReducedTemperature(temperature)));

    /// <summary>Like the other method, but with the factor and the collision integral of a correlation.</summary>
    public double DiluteViscosity(double temperature, double molarMass, double factor, double collisionIntegral) =>
        factor * Math.Sqrt(molarMass * 1000 * temperature)
        / (DiameterInNanometres * DiameterInNanometres * collisionIntegral);

    /// <summary>
    /// The collision integral for viscosity of P. D. Neufeld, A. R. Janzen and R. A. Aziz, J. Chem. Phys. 57 (1972)
    /// 1100, without its small sine term.
    /// </summary>
    /// <param name="reducedTemperature">T* = T / (epsilon/k).</param>
    public static double CollisionIntegral(double reducedTemperature) =>
        1.16145 * Math.Pow(reducedTemperature, -0.14874)
        + 0.52487 * Math.Exp(-0.77320 * reducedTemperature)
        + 2.16178 * Math.Exp(-2.43787 * reducedTemperature);
}
