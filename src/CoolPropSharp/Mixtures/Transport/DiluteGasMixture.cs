namespace CoolPropSharp.Mixtures.Transport;

/// <summary>
/// The viscosity and the thermal conductivity of a thin gas mixture from those of its components:
/// <code>
/// value = sum_i x_i·value_i / (sum_j x_j·phi_ij)
/// phi_ij = (1 + (eta_i/eta_j)^(1/2)·(M_j/M_i)^(1/4))² / (8·(1 + M_i/M_j))^(1/2)
/// </code>
/// </summary>
/// <remarks>
/// C. R. Wilke, J. Chem. Phys. 18 (1950) 517, for the viscosity, and E. A. Mason and S. C. Saxena, Phys. Fluids 1 (1958) 361, for
/// the conductivity. phi_ij says how much molecules of kind j stand in the way of those of kind i, compared with their own kind.
/// That is a matter of the collisions, which the viscosities show. So they are used for the conductivity too.
/// </remarks>
internal readonly struct DiluteGasMixture
{
    private readonly Composition _composition;

    /// <summary>sum_j x_j·phi_ij for each component i that is present.</summary>
    private readonly double[] _obstruction;

    /// <param name="composition">The mole fractions.</param>
    /// <param name="fluids">The components.</param>
    /// <param name="temperature">In K.</param>
    public DiluteGasMixture(Composition composition, IReadOnlyList<EntropyScalingFluid> fluids, double temperature)
    {
        _composition = composition;
        Viscosities = new double[composition.Count];
        _obstruction = new double[composition.Count];
        for (int i = 0; i < composition.Count; i++)
        {
            Viscosities[i] = composition[i] > 0 ? fluids[i].DiluteViscosityAt(temperature) : 0;
        }

        for (int i = 0; i < composition.Count; i++)
        {
            for (int j = 0; j < composition.Count && composition[i] > 0; j++)
            {
                if (composition[j] > 0)
                {
                    _obstruction[i] += composition[j] * Obstruction(
                        Viscosities[i] / Viscosities[j], fluids[i].MolarMass / fluids[j].MolarMass);
                }
            }
        }
    }

    /// <summary>The viscosities of the pure components in Pa·s, or 0 for components that are absent.</summary>
    private double[] Viscosities { get; }

    /// <summary>The viscosity in Pa·s.</summary>
    public double Viscosity()
    {
        double[] viscosities = Viscosities;
        return Mix(i => viscosities[i]);
    }

    /// <summary>The value of the mixture.</summary>
    /// <param name="valueOf">Returns the value of a component. It is only called for components that are present.</param>
    public double Mix(Func<int, double> valueOf)
    {
        double sum = 0;
        for (int i = 0; i < _obstruction.Length; i++)
        {
            if (_composition[i] > 0)
            {
                sum += _composition[i] * valueOf(i) / _obstruction[i];
            }
        }

        return sum;
    }

    /// <summary>phi_ij.</summary>
    private static double Obstruction(double viscosityRatio, double massRatio)
    {
        double sum = 1 + Math.Sqrt(viscosityRatio / Math.Sqrt(massRatio));
        return sum * sum / Math.Sqrt(8 * (1 + massRatio));
    }
}
