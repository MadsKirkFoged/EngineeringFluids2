using CoolPropSharp.Helmholtz;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.PureFluids.Flashes;

/// <summary>Finds the density at which a property has a wanted value at constant temperature.</summary>
internal sealed class IsothermSearch(PureFluidEquations fluid)
{
    /// <summary>Factor between two densities when the way to a solution is followed.</summary>
    public const double SmallStep = 1.01;

    /// <summary>
    /// The last step to a density may not be larger than this fraction. Next to its minimum the enthalpy hardly depends
    /// on the density, so the right enthalpy alone does not make sure that the density is right.
    /// </summary>
    private const double DensityTolerance = 1e-7;

    /// <summary>The fast way, for a good first guess of the density.</summary>
    public RootResult Halley(EquationAtTemperature isotherm, Property property, double value, double start)
    {
        // Entropy contains -R·ln(rho), so it is nearly a straight line over the logarithm of the density.
        bool isLogarithmic = property == Property.MolarEntropy;
        RootResult result = RootNearGuess.Halley(
            x =>
            {
                double density = isLogarithmic ? Math.Exp(x) : x;
                HomogeneousState state = isotherm.StateAt(density);
                double first = state.GradientOf(property).Y;
                double second = state.SecondDensityDerivativeOf(property);
                return isLogarithmic
                    ? (state[property] - value, first * density, (second * density + first) * density)
                    : (state[property] - value, first, second);
            },
            isLogarithmic ? Math.Log(start) : start,
            fluid.ToleranceOf(property),
            lowest: isLogarithmic ? double.NegativeInfinity : 0,
            relativeStepTolerance: DensityTolerance);

        return result.Found && isLogarithmic ? RootResult.At(Math.Exp(result.Root), result.Residual) : result;
    }

    /// <summary>Finds the first density from one on, up to another one, at which a property has the wanted value.</summary>
    public RootResult NextSolution(EquationAtTemperature isotherm, Property property, double value, double thin, double dense)
    {
        double start = thin * SmallStep * SmallStep;
        double end = EndOfBracket(
            density => isotherm.StateAt(density)[property] - value, thin, start, dense, SmallStep);
        return Bracketed(isotherm, property, value, thin, end);
    }

    /// <summary>
    /// Finds a density up to which a property passes the wanted value. Enthalpy and internal energy have a minimum
    /// along an isotherm, so the wanted value may lie on both of its sides.
    /// </summary>
    /// <param name="difference">Difference between the property and the wanted value.</param>
    /// <param name="fixedEnd">The density where the search for the value will begin.</param>
    /// <param name="start">The first density to be tried.</param>
    /// <param name="last">The last one.</param>
    /// <param name="step">Factor between one density and the next.</param>
    /// <exception cref="SolutionNotFoundException">The property is not a number, because the temperature is absurd.</exception>
    public static double EndOfBracket(
        Func<double, double> difference, double fixedEnd, double start, double last, double step)
    {
        double atFixedEnd = difference(fixedEnd);
        if (double.IsNaN(atFixedEnd))
        {
            throw new SolutionNotFoundException(
                $"The equation of state gives no number at this temperature and {fixedEnd} mol/m³.");
        }

        double sign = Math.Sign(atFixedEnd);
        double Distance(double density) => sign * difference(density);

        double previous = double.PositiveInfinity;
        bool wasFalling = true;
        for (double density = start; step > 1 ? density < last : density > last; density *= step)
        {
            double distance = Distance(density);
            if (distance <= 0)
            {
                return density;
            }

            bool isFalling = distance < previous;
            if (wasFalling && !isFalling)
            {
                // The wanted value may be so close to the minimum that both solutions lie between two steps.
                double lowest = Minimum.Golden(Distance, density / step / step, density);
                if (Distance(lowest) <= 0)
                {
                    return lowest;
                }
            }

            (previous, wasFalling) = (distance, isFalling);
        }

        return last;
    }

    /// <summary>The certain way, if the property passes the wanted value between a thin and a dense fluid.</summary>
    public static RootResult Bracketed(
        EquationAtTemperature isotherm, Property property, double value, double thin, double dense)
    {
        double Difference(double x) => isotherm.StateAt(Math.Exp(x))[property] - value;

        (double lower, double upper) = (Math.Log(thin), Math.Log(dense));
        RootResult logarithm = BracketedRoot.Toms748(Difference, lower, upper);
        if (!logarithm.Found)
        {
            // If the solution is at an end of the interval, for example at the critical density, rounding may move it outside.
            const double Rounding = 1e-9;
            logarithm = BracketedRoot.Toms748(Difference, lower - Rounding, upper + Rounding);
        }

        return logarithm.Found ? RootResult.At(Math.Exp(logarithm.Root), logarithm.Residual) : logarithm;
    }
}
