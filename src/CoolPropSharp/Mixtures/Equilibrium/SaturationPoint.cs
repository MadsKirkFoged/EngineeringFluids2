namespace CoolPropSharp.Mixtures.Equilibrium;

/// <summary>
/// A mixture next to the first trace of a second phase: a dew point or a bubble point, or a guess of one.
/// </summary>
/// <remarks>
/// The variables are chosen so that all of them change smoothly along the whole phase envelope, and that they are not large
/// numbers. Their numbers are 0 to N - 1 for ln K_i = ln(w_i / z_i), and then those of the three constants of
/// <see cref="SaturationLine"/>. K_i leads from the fractions z_i of the mixture to the fractions w_i of the new phase.
/// </remarks>
internal sealed class SaturationPoint
{
    /// <param name="equation">The equation of the components.</param>
    /// <param name="mixture">The equation for the composition of the mixture.</param>
    /// <param name="variables">All variables.</param>
    public SaturationPoint(IMixtureEquation equation, IMixtureAtComposition mixture, double[] variables)
    {
        int count = mixture.Composition.Count;
        Variables = variables;
        Amounts = [.. mixture.Composition.Select((z, i) => z * Math.Exp(variables[i]))];
        Temperature = Math.Exp(variables[count + 1]);
        double density = Math.Exp(variables[count + 2]);
        double newDensity = density * Math.Exp(variables[count]);
        Mixture = new PartialProperties(mixture, Temperature, density);
        NewComposition = Composition.FromAmounts(
            [.. Amounts.Select(amount => Math.Max(amount, PhaseFactory.SmallestFraction))]);
        IMixtureAtComposition newMixture = equation.At(NewComposition);
        NewPhase = new PartialProperties(newMixture, Temperature, newDensity, CompositionOrder.Second);
        IsBubblePoint = density * mixture.Equation.MolarMass > newDensity * newMixture.Equation.MolarMass;
    }

    /// <summary>All variables in the order of their numbers.</summary>
    public double[] Variables { get; }

    /// <summary>The fractions w_i. They add up to 1 when the point is solved.</summary>
    public double[] Amounts { get; }

    /// <summary>The phase with the composition of the whole mixture.</summary>
    public PartialProperties Mixture { get; }

    /// <summary>The phase that is about to form.</summary>
    public PartialProperties NewPhase { get; }

    public Composition NewComposition { get; }

    /// <summary>In K.</summary>
    public double Temperature { get; }

    /// <summary>
    /// In Pa. The equation gives the pressure of a cold liquid as a small difference between large numbers, so that of the
    /// lighter phase is used.
    /// </summary>
    public double Pressure => Mixture.Density < NewPhase.Density ? Mixture.Pressure : NewPhase.Pressure;

    /// <summary>Whether the new phase is lighter than the mixture, in kg/m³.</summary>
    private bool IsBubblePoint { get; }

    /// <summary>The form in which users see a point.</summary>
    public PhaseEnvelopePoint ToEnvelopePoint() =>
        new(Temperature, Pressure, Mixture.Density, NewPhase.Density, NewComposition, IsBubblePoint);
}
