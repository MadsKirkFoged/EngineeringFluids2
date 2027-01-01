namespace CoolPropSharp.Helmholtz;

/// <summary>
/// The reduced Helmholtz energy alpha = a/(R·T), or one part of it, with its partial derivatives.
/// </summary>
/// <remarks>
/// <para>
/// The variables are the reduced density delta = rho / rho_reducing and the inverse reduced temperature
/// tau = T_reducing / T. A name lists the differentiations: <see cref="DeltaDeltaTau"/> is the derivative taken
/// twice with respect to delta and once with respect to tau.
/// </para>
/// <para>
/// Every thermodynamic property follows from these numbers: pressure needs the first derivatives, heat capacities
/// the second, derivatives of heat capacities the third, and the density solver one of the fourth.
/// </para>
/// <para>
/// Most calculations need only the <em>usual</em> derivatives: those up to second order, <see cref="DeltaDeltaDelta"/>,
/// <see cref="DeltaDeltaTau"/> and <see cref="DeltaTauTau"/>. Leaving out the others saves half of the time.
/// </para>
/// <para>
/// This is a mutable struct on purpose. Terms that are calculated one by one, such as those of the ideal gas, are all added
/// into one instance, passed by reference, without creating garbage.
/// </para>
/// </remarks>
internal struct HelmholtzDerivatives
{
    public double Value;

    public double Delta;
    public double Tau;

    public double DeltaDelta;
    public double DeltaTau;
    public double TauTau;

    public double DeltaDeltaDelta;
    public double DeltaDeltaTau;
    public double DeltaTauTau;
    public double TauTauTau;

    public double DeltaDeltaDeltaDelta;
    public double DeltaDeltaDeltaTau;
    public double DeltaDeltaTauTau;
    public double DeltaTauTauTau;
    public double TauTauTauTau;

    /// <summary>
    /// Returns the same derivatives, each multiplied by delta and tau as often as it was differentiated by them. For
    /// example, <see cref="DeltaDeltaTau"/> is multiplied by delta²·tau.
    /// </summary>
    /// <remarks>
    /// The derivatives appear in this form in every formula for a thermodynamic property. Multiplying them once makes
    /// the formulas short: Z = 1 + delta·alphar_delta becomes 1 + alphar.Delta.
    /// </remarks>
    public readonly HelmholtzDerivatives MultipliedByPowersOf(double tau, double delta)
    {
        double tau2 = tau * tau;
        double delta2 = delta * delta;
        return new HelmholtzDerivatives
        {
            Value = Value,

            Delta = Delta * delta,
            Tau = Tau * tau,

            DeltaDelta = DeltaDelta * delta2,
            DeltaTau = DeltaTau * delta * tau,
            TauTau = TauTau * tau2,

            DeltaDeltaDelta = DeltaDeltaDelta * delta2 * delta,
            DeltaDeltaTau = DeltaDeltaTau * delta2 * tau,
            DeltaTauTau = DeltaTauTau * delta * tau2,
            TauTauTau = TauTauTau * tau2 * tau,

            DeltaDeltaDeltaDelta = DeltaDeltaDeltaDelta * delta2 * delta2,
            DeltaDeltaDeltaTau = DeltaDeltaDeltaTau * delta2 * delta * tau,
            DeltaDeltaTauTau = DeltaDeltaTauTau * delta2 * tau2,
            DeltaTauTauTau = DeltaTauTauTau * delta * tau2 * tau,
            TauTauTauTau = TauTauTauTau * tau2 * tau2,
        };
    }

    /// <summary>The opposite of <see cref="MultipliedByPowersOf"/>.</summary>
    public readonly HelmholtzDerivatives DividedByPowersOf(double tau, double delta) =>
        MultipliedByPowersOf(1 / tau, 1 / delta);

    /// <summary>Adds another part of the Helmholtz energy, multiplied by a constant.</summary>
    public void Add(in HelmholtzDerivatives other, double factor)
    {
        Value += factor * other.Value;

        Delta += factor * other.Delta;
        Tau += factor * other.Tau;

        DeltaDelta += factor * other.DeltaDelta;
        DeltaTau += factor * other.DeltaTau;
        TauTau += factor * other.TauTau;

        DeltaDeltaDelta += factor * other.DeltaDeltaDelta;
        DeltaDeltaTau += factor * other.DeltaDeltaTau;
        DeltaTauTau += factor * other.DeltaTauTau;
        TauTauTau += factor * other.TauTauTau;

        DeltaDeltaDeltaDelta += factor * other.DeltaDeltaDeltaDelta;
        DeltaDeltaDeltaTau += factor * other.DeltaDeltaDeltaTau;
        DeltaDeltaTauTau += factor * other.DeltaDeltaTauTau;
        DeltaTauTauTau += factor * other.DeltaTauTauTau;
        TauTauTauTau += factor * other.TauTauTauTau;
    }
}
