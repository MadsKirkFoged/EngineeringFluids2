namespace FluidFiles;

/// <summary>Liquid and vapour in equilibrium.</summary>
/// <param name="Temperature">In K.</param>
/// <param name="Liquid">Density of the liquid divided by the reducing density.</param>
/// <param name="Vapour">The same for the vapour.</param>
internal readonly record struct Equilibrium(DoubleDouble Temperature, DoubleDouble Liquid, DoubleDouble Vapour);

/// <summary>Solves an equation of state for equal pressures and Gibbs energies of liquid and vapour.</summary>
internal sealed class SaturationSolver
{
    /// <summary>Below this distance 1 - T/Tc the densities are extrapolated as powers of the distance.</summary>
    private const double NearlyCritical = 0.1;

    private readonly HelmholtzEquation _equation;
    private readonly SortedList<double, Equilibrium> _known = [];

    /// <param name="equation">The equation of state.</param>
    /// <param name="lowestTemperature">In K. No later question may be below it.</param>
    public SaturationSolver(HelmholtzEquation equation, double lowestTemperature)
    {
        _equation = equation;
        Critical = CriticalPoint.Find(equation);
        FollowTheCurve(lowestTemperature);
    }

    /// <summary>The critical point of the equation, where both phases are the same.</summary>
    public Equilibrium Critical { get; }

    /// <summary>Returns the densities at a temperature in K.</summary>
    public Equilibrium At(double temperature) => Solve(temperature, Guess(temperature));

    /// <summary>Returns the pressure in Pa of an equilibrium.</summary>
    public double PressureOf(Equilibrium phases) =>
        (double)_equation.At(phases.Temperature).PressureAt(phases.Vapour);

    /// <summary>Newton's method of R. Akasaka, J. Therm. Sci. Technol. 3 (2008) 442.</summary>
    private Equilibrium Solve(double temperature, (double Liquid, double Vapour) guess)
    {
        // The distance from the critical point decides how many digits of the densities can be found.
        double distance = Math.Abs((double)(1 - temperature / Critical.Temperature));
        double tolerance = Math.Max(1e-24, 1e-29 * Math.Pow(distance, -1.5));

        HelmholtzEquation.Isotherm isotherm = _equation.At(temperature);
        DoubleDouble liquid = guess.Liquid;
        DoubleDouble vapour = guess.Vapour;
        for (int i = 0; i < 200; i++)
        {
            (DoubleDouble liquidStep, DoubleDouble vapourStep) = NewtonStep(isotherm, liquid, vapour);
            double fraction = 1;
            while (!IsPossible(liquid + fraction * liquidStep, vapour + fraction * vapourStep) && fraction > 1e-6)
            {
                fraction /= 2;
            }

            liquid += fraction * liquidStep;
            vapour += fraction * vapourStep;
            double error = Math.Abs(liquidStep.High / liquid.High) + Math.Abs(vapourStep.High / vapour.High);
            if (error < tolerance)
            {
                return new Equilibrium(temperature, liquid, vapour);
            }
        }

        throw new InvalidOperationException(FormattableString.Invariant($"No equilibrium was found at {temperature} K."));
    }

    private bool IsPossible(DoubleDouble liquid, DoubleDouble vapour) =>
        liquid > Critical.Liquid && vapour < Critical.Vapour && vapour > 0;

    private static (DoubleDouble Liquid, DoubleDouble Vapour) NewtonStep(
        HelmholtzEquation.Isotherm isotherm, DoubleDouble liquid, DoubleDouble vapour)
    {
        ResidualEnergy l = isotherm.EnergyAt(liquid);
        ResidualEnergy v = isotherm.EnergyAt(vapour);
        DoubleDouble pressures = vapour * (1 + v.First) - liquid * (1 + l.First);
        DoubleDouble energies = v.First + v.Value - l.First - l.Value + DoubleDouble.Log(vapour / liquid);
        DoubleDouble difference = 1 / liquid - 1 / vapour;
        return (
            (energies - pressures / vapour) / (l.PressureSlope * difference),
            (energies - pressures / liquid) / (v.PressureSlope * difference));
    }

    /// <summary>Finds starting values for all temperatures, beginning with one where the two phases are easy to tell apart.</summary>
    private void FollowTheCurve(double lowestTemperature)
    {
        const double Step = 0.995;
        double critical = Critical.Temperature.High;
        double first = critical * (1 - NearlyCritical);
        _known.Add(first, Solve(first, FindWithoutGuess(first)));
        for (double distance = 0.85 * NearlyCritical; distance > 1e-11; distance *= 0.85)
        {
            Remember(critical * (1 - distance));
        }

        for (double temperature = Step * first; temperature > lowestTemperature; temperature *= Step)
        {
            Remember(temperature);
        }

        Remember(lowestTemperature);
    }

    private void Remember(double temperature) => _known[temperature] = At(temperature);

    /// <summary>Interpolates between the nearest known states, or extrapolates from them.</summary>
    private (double Liquid, double Vapour) Guess(double temperature)
    {
        if (_known.Count == 1)
        {
            return Extrapolate(_known.Values[0], _known.Values[0], temperature);
        }

        int below = _known.Keys.Count(key => key < temperature);
        int second = Math.Clamp(below, 1, _known.Count - 1);
        (Equilibrium a, Equilibrium b) = (_known.Values[second - 1], _known.Values[second]);
        if (temperature > (1 - NearlyCritical) * Critical.Temperature.High)
        {
            return Extrapolate(a, b, temperature);
        }

        double part = (1 / temperature - 1 / a.Temperature.High) / (1 / b.Temperature.High - 1 / a.Temperature.High);
        return (
            a.Liquid.High + part * (b.Liquid.High - a.Liquid.High),
            a.Vapour.High * Math.Pow(b.Vapour.High / a.Vapour.High, part));
    }

    /// <summary>
    /// Close to the critical point the difference from the critical density is a power of the distance from the critical temperature. With
    /// a single known state, the power is that of a square root.
    /// </summary>
    private (double Liquid, double Vapour) Extrapolate(Equilibrium a, Equilibrium b, double temperature)
    {
        double Distance(DoubleDouble t) => (double)(1 - t / Critical.Temperature);
        double ratio = Distance(temperature) / Distance(a.Temperature);
        double span = Distance(b.Temperature) / Distance(a.Temperature);
        double Width(DoubleDouble atA, DoubleDouble atB)
        {
            double first = Math.Abs((double)(atA - Critical.Liquid));
            double last = Math.Abs((double)(atB - Critical.Liquid));
            double power = span == 1 ? 0.5 : Math.Log(last / first) / Math.Log(span);
            return first * Math.Pow(ratio, power);
        }

        double critical = Critical.Liquid.High;
        return (critical + Width(a.Liquid, b.Liquid), critical - Width(a.Vapour, b.Vapour));
    }

    /// <summary>
    /// The saturation pressure lies between the lowest pressure of a stretched liquid and the highest one of a compressed vapour. This
    /// range is halved until the Gibbs energies agree.
    /// </summary>
    private (double Liquid, double Vapour) FindWithoutGuess(double temperature)
    {
        const double Step = 0.002;
        HelmholtzEquation.Isotherm isotherm = _equation.At(temperature);
        double Slope(double delta) => isotherm.EnergyAt(delta).PressureSlope.High;
        double Pressure(double delta) => isotherm.PressureAt(delta).High;
        double vapourLimit = Step;
        while (Slope(vapourLimit) > 0)
        {
            vapourLimit += Step;
        }

        double liquidLimit = 3;
        while (Slope(liquidLimit) > 0)
        {
            liquidLimit -= Step;
        }

        double highest = Pressure(vapourLimit);
        double lowest = Math.Max(Pressure(liquidLimit), 1e-3 * highest);
        (double liquid, double vapour) = (liquidLimit, vapourLimit);
        for (int i = 0; i < 40; i++)
        {
            double pressure = (lowest + highest) / 2;
            liquid = Bisect(delta => Pressure(delta) - pressure, liquidLimit, 4);
            vapour = Bisect(delta => Pressure(delta) - pressure, 1e-9, vapourLimit);
            ResidualEnergy l = isotherm.EnergyAt(liquid);
            ResidualEnergy v = isotherm.EnergyAt(vapour);
            double excessOfVapour = (double)(v.First + v.Value - l.First - l.Value) + Math.Log(vapour / liquid);
            (lowest, highest) = excessOfVapour > 0 ? (lowest, pressure) : (pressure, highest);
        }

        return (liquid, vapour);
    }

    private static double Bisect(Func<double, double> rising, double lowest, double highest)
    {
        for (int i = 0; i < 60; i++)
        {
            double middle = (lowest + highest) / 2;
            (lowest, highest) = rising(middle) > 0 ? (lowest, middle) : (middle, highest);
        }

        return (lowest + highest) / 2;
    }
}
