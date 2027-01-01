using System.Collections.Frozen;
using System.Collections.Immutable;

namespace CoolPropSharp.Data;

/// <summary>
/// The transport correlations of a fluid. A file can list several models for one property; only the first is used.
/// </summary>
/// <param name="Viscosity">Viscosity model, or null when there is none.</param>
/// <param name="Conductivity">Thermal conductivity model, or null when there is none.</param>
/// <param name="LennardJones">
/// Parameters of the molecular potential, or null when the file does not give both. They are then estimated from the
/// critical point.
/// </param>
internal sealed record TransportData(
    ViscosityData? Viscosity, ConductivityData? Conductivity, LennardJonesData? LennardJones);

/// <summary>Parameters of the Lennard-Jones potential.</summary>
/// <param name="Diameter">Collision diameter sigma in m.</param>
/// <param name="WellDepth">Depth of the potential divided by the Boltzmann constant, epsilon/k, in K.</param>
internal sealed record LennardJonesData(double Diameter, double WellDepth);

/// <summary>A correlation written as text in the small formula language of the data files.</summary>
/// <param name="Formula">The formula. Its result is in SI units.</param>
/// <param name="StateVariables">Names of the state variables the formula may use, such as "T" and "Dmolar".</param>
/// <param name="Constants">Named numbers.</param>
/// <param name="Arrays">Named lists of numbers.</param>
internal sealed record FormulaData(
    string Formula,
    ImmutableArray<string> StateVariables,
    FrozenDictionary<string, double> Constants,
    FrozenDictionary<string, ImmutableArray<double>> Arrays);

/// <summary>
/// The function psi of the extended corresponding states method. It corrects the density at which the reference
/// fluid is evaluated: psi = sum of a·(rho/ReducingDensity)^t.
/// </summary>
/// <param name="Rows">The factors a and exponents t.</param>
/// <param name="ReducingDensity">In mol/m³.</param>
internal sealed record ShapeFactorData(ImmutableArray<PowerCoefficients> Rows, double ReducingDensity);
