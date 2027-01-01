namespace CoolPropSharp.Dielectric;

/// <summary>An equation for the static dielectric constant of a pure fluid.</summary>
internal interface IDielectricEquation
{
    /// <summary>Returns the dielectric constant, which is 1 for the vacuum and has no units.</summary>
    /// <param name="temperature">In K.</param>
    /// <param name="density">In mol/m³.</param>
    /// <exception cref="OutOfRangeException">The equation has no meaning at this condition.</exception>
    double At(double temperature, double density);
}
