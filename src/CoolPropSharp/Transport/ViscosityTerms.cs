using CoolPropSharp.Data;

namespace CoolPropSharp.Transport;

/// <summary>
/// The terms of which the viscosity correlations of many fluids are made. Their coefficients are in the data files.
/// </summary>
/// <remarks>All results are in Pa·s. tau is an inverse reduced temperature and delta a reduced density.</remarks>
internal static class ViscosityTerms
{
    // ---- Dilute gas ----

    /// <summary>The kinetic theory with a fitted collision integral.</summary>
    public static double Dilute(
        CollisionIntegralDiluteViscosityData data, Molecule molecule, TransportState state)
    {
        double logarithm = Math.Log(molecule.ReducedTemperature(state.Temperature));
        return molecule.DiluteViscosity(
            state.Temperature, data.MolarMass, data.C, collisionIntegral: Math.Exp(data.Rows.At(logarithm)));
    }

    /// <summary>Another way to write the kinetic theory. The factor C contains the size of the molecule.</summary>
    public static double Dilute(CollisionIntegralPowersDiluteViscosityData data, TransportState state) =>
        data.C * Math.Sqrt(state.Temperature) / data.Rows.At(state.Temperature / data.ReducingTemperature);

    /// <summary>A sum of powers of the temperature.</summary>
    public static double Dilute(PowersDiluteViscosityData data, TransportState state) =>
        data.Rows.At(state.Temperature / data.ReducingTemperature);

    // ---- Proportional to density ----

    /// <summary>
    /// The theory of J. C. Rainwater and D. G. Friend, Phys. Rev. A 36 (1987) 4062: dilute viscosity · B · rho.
    /// </summary>
    public static double InitialDensity(
        RainwaterFriendViscosityData data, Molecule molecule, double diluteViscosity, TransportState state)
    {
        double virialCoefficient =
            molecule.MolarVolume * data.Rows.At(molecule.ReducedTemperature(state.Temperature));
        return diluteViscosity * virialCoefficient * state.MolarDensity;
    }

    /// <summary>A sum of powers of temperature and density. It is already a viscosity.</summary>
    public static double InitialDensity(EmpiricalInitialDensityViscosityData data, TransportState state) =>
        data.Rows.At(state.MolarDensity / data.ReducingDensity, data.ReducingTemperature / state.Temperature);

    // ---- Higher densities ----

    /// <summary>
    /// The modified equation of Batschinski and Hildebrand. A liquid becomes extremely viscous when its density
    /// approaches the close-packed density delta0.
    /// </summary>
    public static double HigherOrder(BatschinskiHildebrandViscosityData data, TransportState state)
    {
        double tau = data.ReducingTemperature / state.Temperature;
        double delta = state.MolarDensity / data.ReducingDensity;
        double closePackedDelta = ClosePackedDelta(data, tau);
        return data.Polynomial.At(delta, tau, sign: +1)
            + data.FreeVolume.At(delta, tau) * (1 / (closePackedDelta - delta) - 1 / closePackedDelta);
    }

    /// <summary>
    /// Returns the function that divides the density of a state by the close-packed density of the correlation, or null when the
    /// correlation has no such density.
    /// </summary>
    public static Func<TransportState, double>? FindPacking(ViscosityData? data) =>
        data is StagedViscosityData { HigherOrder: BatschinskiHildebrandViscosityData freeVolume }
        && freeVolume.FreeVolume.Any(row => row.N != 0)
            ? state => state.MolarDensity / freeVolume.ReducingDensity
                / ClosePackedDelta(freeVolume, freeVolume.ReducingTemperature / state.Temperature)
            : null;

    private static double ClosePackedDelta(BatschinskiHildebrandViscosityData data, double tau) =>
        data.CloseDensityNumerator.At(tau) / data.CloseDensityDenominator.At(tau);

    /// <summary>
    /// The friction theory of S. E. Quinones-Cisneros and U. K. Deiters, J. Phys. Chem. B 110 (2006) 12820. It treats
    /// the viscosity like friction between layers of the fluid, caused by the attractive and repulsive pressure.
    /// </summary>
    public static double HigherOrder(FrictionTheoryViscosityData data, TransportState state)
    {
        const double Bar = 1e5;
        double pressure = state.Pressure / Bar;
        double repulsive = state.Temperature * state.PressurePerTemperature / Bar;
        double attractive = pressure - repulsive;
        double ideal = state.MolarDensity * state.Fluid.GasConstant * state.Temperature / Bar;
        double difference = repulsive - ideal;

        double tau = data.ReducingTemperature / state.Temperature;
        double psi1 = Math.Exp(tau) - data.C1;
        double psi2 = Math.Exp(tau * tau) - data.C2;

        return Friction(data.Ideal, ideal)
            + Friction(data.Attractive, attractive)
            + Friction(data.Repulsive, difference)
            + Friction(data.AttractiveSquared, attractive * attractive)
            + Friction(data.RepulsiveSquared, repulsive * repulsive)
            + Friction(data.DifferenceSquared, difference * difference)
            + Friction(data.IdealSquared, ideal * ideal)
            + Friction(data.RepulsiveCubed, repulsive * repulsive * repulsive)
            + Friction(data.AttractiveCubed, attractive * attractive * attractive);

        double Friction(FrictionCoefficient? k, double pressureTerm) => k is null
            ? 0
            : (k.A0 + k.A1 * psi1 + k.A2 * psi2) * Math.Pow(tau, k.Exponent) * pressureTerm;
    }
}
