namespace CoolPropSharp.Helmholtz;

/// <content>
/// Partial derivatives. Temperature and molar density are the independent variables; derivatives with any other
/// variables are combined from these.
/// </content>
internal sealed partial class HomogeneousState
{
    /// <summary>Returns (d of / d withRespectTo) at constant heldConstant.</summary>
    /// <exception cref="PropertyNotAvailableException">
    /// There is no derivative of one of the properties, or the derivative does not exist.
    /// </exception>
    public double PartialDerivative(Property of, Property withRespectTo, Property heldConstant)
    {
        double derivative = Gradient.Derivative(GradientOf(of), GradientOf(withRespectTo), GradientOf(heldConstant));
        return double.IsFinite(derivative)
            ? derivative
            : throw new PropertyNotAvailableException(
                $"The derivative of {of} with respect to {withRespectTo} at constant {heldConstant} does not exist "
                + $"at {Temperature} K and {Density} mol/m³.");
    }

    /// <summary>
    /// Returns the derivative of (d of / d withRespectTo) at constant heldConstant with respect to thenWithRespectTo at
    /// constant thenHeldConstant.
    /// </summary>
    /// <exception cref="PropertyNotAvailableException">
    /// There is no derivative of one of the properties, or the derivative does not exist.
    /// </exception>
    public double SecondPartialDerivative(
        Property of, Property withRespectTo, Property heldConstant,
        Property thenWithRespectTo, Property thenHeldConstant)
    {
        (Gradient a, Curvature aa) = (GradientOf(of), CurvatureOf(of));
        (Gradient b, Curvature bb) = (GradientOf(withRespectTo), CurvatureOf(withRespectTo));
        (Gradient c, Curvature cc) = (GradientOf(heldConstant), CurvatureOf(heldConstant));

        // The first derivative is the quotient numerator / denominator. Its gradient follows from the quotient rule.
        double numerator = Gradient.Cross(a, c);
        double denominator = Gradient.Cross(b, c);
        Gradient numeratorChange = GradientOfCross(a, aa, c, cc);
        Gradient denominatorChange = GradientOfCross(b, bb, c, cc);
        var quotientChange = new Gradient(
            (denominator * numeratorChange.X - numerator * denominatorChange.X) / (denominator * denominator),
            (denominator * numeratorChange.Y - numerator * denominatorChange.Y) / (denominator * denominator));

        double derivative = Gradient.Derivative(
            quotientChange, GradientOf(thenWithRespectTo), GradientOf(thenHeldConstant));
        return double.IsFinite(derivative)
            ? derivative
            : throw new PropertyNotAvailableException(
                $"The requested second derivative of {of} does not exist at {Temperature} K and {Density} mol/m³.");
    }

    /// <summary>Returns the derivatives of a property with respect to temperature and molar density.</summary>
    /// <exception cref="PropertyNotAvailableException">There is no derivative of this property.</exception>
    public Gradient GradientOf(Property property)
    {
        (Property molar, double factor) = MolarBasis.Of(property, _equation.MolarMass);
        return factor * MolarGradientOf(molar);
    }

    /// <summary>Returns the second derivatives of a property with respect to temperature and molar density.</summary>
    /// <exception cref="PropertyNotAvailableException">There is no second derivative of this property.</exception>
    public Curvature CurvatureOf(Property property)
    {
        (Property molar, double factor) = MolarBasis.Of(property, _equation.MolarMass);
        return factor * MolarCurvatureOf(molar);
    }

    /// <summary>
    /// Returns the second derivative of pressure, enthalpy, entropy or internal energy with respect to molar density alone.
    /// This is much faster than <see cref="CurvatureOf"/>.
    /// </summary>
    public double SecondDensityDerivativeOf(Property molarProperty)
    {
        double rt = R * Temperature;
        double densitySquared = Density * Density;
        return molarProperty switch
        {
            Property.Pressure =>
                rt / Density * (2 * _residual.Delta + 4 * _residual.DeltaDelta + _residual.DeltaDeltaDelta),
            Property.MolarEnthalpy =>
                rt / densitySquared * (_residual.DeltaDeltaTau + 2 * _residual.DeltaDelta + _residual.DeltaDeltaDelta),
            Property.MolarEntropy => R / densitySquared * (1 - _residual.DeltaDelta + _residual.DeltaDeltaTau),
            Property.MolarInternalEnergy => rt / densitySquared * _residual.DeltaDeltaTau,
            _ => throw new PropertyNotAvailableException(
                $"There are no second derivatives of the property {molarProperty}."),
        };
    }

    private Gradient MolarGradientOf(Property property)
    {
        double rt = R * Temperature;
        double rPerT = R / Temperature;
        double rPerDensity = R / Density;
        return property switch
        {
            Property.Temperature => new(1, 0),
            Property.MolarDensity => new(0, 1),
            Property.Tau => new(-Tau / Temperature, 0),
            Property.Delta => new(0, Delta / Density),

            Property.Pressure => new(Density * R * _thermalPressure, rt * _stiffness),
            Property.MolarEnthalpy => new(
                R * (_thermalPressure - _tauTau),
                rt / Density * (_residual.DeltaTau + _residual.Delta + _residual.DeltaDelta)),
            Property.MolarEntropy => new(-rPerT * _tauTau, -rPerDensity * _thermalPressure),
            Property.MolarInternalEnergy => new(-R * _tauTau, rt / Density * _residual.DeltaTau),
            Property.MolarGibbsEnergy => GradientOfGibbsEnergy(),

            Property.MolarIsochoricHeatCapacity => new(
                rPerT * (TauTauTau + 2 * _tauTau),
                -rPerDensity * _residual.DeltaTauTau),
            Property.MolarIsobaricHeatCapacity => GradientOfIsobaricHeatCapacity(),
            Property.SpeedOfSound => GradientOfSpeedOfSound(),

            _ => throw new PropertyNotAvailableException($"There are no derivatives of the property {property}."),
        };
    }

    private Curvature MolarCurvatureOf(Property property)
    {
        ref readonly HelmholtzDerivatives r = ref _residual;
        double rPerT = R / Temperature;
        double rPerDensity = R / Density;
        return property switch
        {
            Property.Temperature or Property.MolarDensity or Property.Delta => new(0, 0, 0),
            Property.Tau => new(2 * Tau / (Temperature * Temperature), 0, 0),

            Property.Pressure => new(
                Density * rPerT * r.DeltaTauTau,
                R * (_stiffness - 2 * r.DeltaTau - r.DeltaDeltaTau),
                SecondDensityDerivativeOf(property)),
            Property.MolarEnthalpy => new(
                rPerT * (TauTauTau + 2 * _tauTau + r.DeltaTauTau),
                rPerDensity * (r.Delta + r.DeltaDelta - r.DeltaTau - r.DeltaDeltaTau - r.DeltaTauTau),
                SecondDensityDerivativeOf(property)),
            Property.MolarEntropy => new(
                rPerT / Temperature * (TauTauTau + 3 * _tauTau),
                -rPerDensity / Temperature * r.DeltaTauTau,
                SecondDensityDerivativeOf(property)),
            Property.MolarInternalEnergy => new(
                rPerT * (TauTauTau + 2 * _tauTau),
                -rPerDensity * r.DeltaTauTau,
                SecondDensityDerivativeOf(property)),

            _ => throw new PropertyNotAvailableException(
                $"There are no second derivatives of the property {property}."),
        };
    }

    /// <summary>tau³ times the third tau derivative of the whole Helmholtz energy.</summary>
    private double TauTauTau => Ideal.TauTauTau + CompleteResidual.TauTauTau;

    /// <summary>From g = h - T·s.</summary>
    private Gradient GradientOfGibbsEnergy()
    {
        Gradient enthalpy = GradientOf(Property.MolarEnthalpy);
        Gradient entropy = GradientOf(Property.MolarEntropy);
        return new Gradient(
            enthalpy.X - Entropy - Temperature * entropy.X,
            enthalpy.Y - Temperature * entropy.Y);
    }

    /// <summary>From cp = (dh/dT) at constant density - (dh/drho)·(dp/dT)/(dp/drho).</summary>
    private Gradient GradientOfIsobaricHeatCapacity()
    {
        (Gradient h, Curvature hh) = (GradientOf(Property.MolarEnthalpy), CurvatureOf(Property.MolarEnthalpy));
        (Gradient p, Curvature pp) = (GradientOf(Property.Pressure), CurvatureOf(Property.Pressure));

        // Differentiates the product and the quotient. The arguments are the second derivatives.
        double Differentiate(double hT, double hRho, double pT, double pRho) =>
            hT - (hRho * p.X + h.Y * pT) / p.Y + h.Y * p.X * pRho / (p.Y * p.Y);

        return new Gradient(
            Differentiate(hh.XX, hh.XY, pp.XX, pp.XY),
            Differentiate(hh.XY, hh.YY, pp.XY, pp.YY));
    }

    /// <summary>
    /// From w² = R·T/M·(stiffness - thermalPressure²/tauTau). The derivatives of the three quantities are taken with
    /// respect to ln tau and ln delta.
    /// </summary>
    private Gradient GradientOfSpeedOfSound()
    {
        ref readonly HelmholtzDerivatives r = ref _residual;
        double ratio = _thermalPressure / _tauTau;
        double Differentiate(double stiffness, double thermalPressure, double tauTau) =>
            stiffness - 2 * ratio * thermalPressure + ratio * ratio * tauTau;

        double perLogTau = Differentiate(
            2 * r.DeltaTau + r.DeltaDeltaTau,
            -r.DeltaTauTau,
            2 * _tauTau + TauTauTau);
        double perLogDelta = Differentiate(
            2 * r.Delta + 4 * r.DeltaDelta + r.DeltaDeltaDelta,
            r.Delta + r.DeltaDelta - r.DeltaTau - r.DeltaDeltaTau,
            r.DeltaTauTau);

        // The factor turns the change of w²·M/(R·T) into that of w.
        double factor = R * Temperature / _equation.MolarMass / (2 * SpeedOfSound);
        return new Gradient(
            factor / Temperature * (ReducedSpeedOfSoundSquared - perLogTau),
            factor / Density * perLogDelta);
    }

    /// <summary>The gradient of <see cref="Gradient.Cross"/>(a, c), whose arguments are gradients themselves.</summary>
    private static Gradient GradientOfCross(Gradient a, Curvature aa, Gradient c, Curvature cc) => new(
        a.X * cc.XY + aa.XX * c.Y - a.Y * cc.XX - aa.XY * c.X,
        a.X * cc.YY + aa.XY * c.Y - a.Y * cc.XY - aa.YY * c.X);
}
