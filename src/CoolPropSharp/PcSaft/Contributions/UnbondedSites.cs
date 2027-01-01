using CoolPropSharp.Numerics;

namespace CoolPropSharp.PcSaft.Contributions;

/// <summary>
/// Solves the law of mass action for hydrogen bonds: X_A (1 + sum over B of K_AB X_B) = 1, where X_A is the part of the
/// sites A that is free, and K_AB = n_B rho x_B Delta_AB for a molecule with n_B equal sites of the kind B.
/// </summary>
internal static class UnbondedSites
{
    /// <summary>Returns X_A for every kind of site, with its derivatives.</summary>
    /// <param name="constants">K_AB for each kind of site A (row) and B (column).</param>
    /// <exception cref="SolutionNotFoundException">The equations could not be solved.</exception>
    public static Differentiable[] Solve(Differentiable[,] constants)
    {
        double[] values = SolveForValues(constants);
        Differentiable[] free = [.. values.Select(value => new Differentiable(value))];

        // The equations also hold for the derivatives, one order after the other: a Newton step with the errors of the
        // first derivatives makes them exact, because the equations are linear in them. Then the same for the second.
        double[,] jacobian = JacobianAt(values, constants);
        double[] first = NewtonStep(jacobian, free, constants, error => error.First);
        free = [.. free.Select((x, a) => new Differentiable(x.Value, first[a]))];
        double[] second = NewtonStep(jacobian, free, constants, error => error.Second);
        return [.. free.Select((x, a) => new Differentiable(x.Value, x.First, second[a]))];
    }

    private static double[] SolveForValues(Differentiable[,] constants)
    {
        const int MaximumSteps = 100;
        const double SufficientChange = 1e-14;

        double[] values = ApproachValues(constants);
        double previousChange = double.PositiveInfinity;
        for (int i = 0; i < MaximumSteps; i++)
        {
            double[] steps = SolveSystem(JacobianAt(values, constants), ErrorsAt(values, constants));
            double change = 0;
            for (int a = 0; a < values.Length; a++)
            {
                // A step must not lead out of the possible range from 0 to 1.
                double next = Math.Clamp(values[a] + steps[a], 0.1 * values[a], 1);
                change = Math.Max(change, Math.Abs(next / values[a] - 1));
                values[a] = next;
            }

            // Rounding errors can keep the changes above the limit, but then they no longer decrease. They are largest
            // for very strong bonds, and there they do no harm: what one kind of site gains, the other loses.
            bool isStuck = change < 1e-7 && change >= previousChange;
            if (change <= SufficientChange || isStuck)
            {
                return values;
            }

            previousChange = change;
        }

        throw new SolutionNotFoundException("The number of hydrogen bonds could not be calculated.");
    }

    /// <summary>
    /// Finds first values. The average of the last guess and of what follows from it approaches the solution from any
    /// start, while either of them alone can jump to and fro.
    /// </summary>
    private static double[] ApproachValues(Differentiable[,] constants)
    {
        const int Steps = 10;
        double[] values = new double[constants.GetLength(0)];
        Array.Fill(values, 1);
        for (int i = 0; i < Steps; i++)
        {
            double[] next = new double[values.Length];
            for (int a = 0; a < values.Length; a++)
            {
                next[a] = 0.5 * (values[a] + 1 / (1 + BondsOf(a, values, constants)));
            }

            values = next;
        }

        return values;
    }

    private static double BondsOf(int a, double[] values, Differentiable[,] constants)
    {
        double sum = 0;
        for (int b = 0; b < values.Length; b++)
        {
            sum += constants[a, b].Value * values[b];
        }

        return sum;
    }

    /// <summary>The change of the error of equation A with X_B.</summary>
    private static double[,] JacobianAt(double[] values, Differentiable[,] constants)
    {
        var jacobian = new double[values.Length, values.Length];
        for (int a = 0; a < values.Length; a++)
        {
            for (int b = 0; b < values.Length; b++)
            {
                jacobian[a, b] = values[a] * constants[a, b].Value;
            }

            jacobian[a, a] += 1 + BondsOf(a, values, constants);
        }

        return jacobian;
    }

    /// <summary>The errors of the equations with the opposite sign.</summary>
    private static double[] ErrorsAt(double[] values, Differentiable[,] constants)
    {
        var errors = new double[values.Length];
        for (int a = 0; a < values.Length; a++)
        {
            errors[a] = 1 - values[a] * (1 + BondsOf(a, values, constants));
        }

        return errors;
    }

    /// <summary>The Newton step for one of the derivatives.</summary>
    /// <param name="jacobian">The matrix of <see cref="JacobianAt"/>.</param>
    /// <param name="free">The present guess.</param>
    /// <param name="constants">K_AB.</param>
    /// <param name="part">Selects the derivative.</param>
    private static double[] NewtonStep(
        double[,] jacobian, Differentiable[] free, Differentiable[,] constants, Func<Differentiable, double> part)
    {
        var errors = new double[free.Length];
        for (int a = 0; a < free.Length; a++)
        {
            Differentiable sum = 1;
            for (int b = 0; b < free.Length; b++)
            {
                sum += constants[a, b] * free[b];
            }

            errors[a] = -part(free[a] * sum - 1);
        }

        return SolveSystem(jacobian, errors);
    }

    private static double[] SolveSystem(double[,] jacobian, double[] errors) =>
        LinearSystem.TrySolve(jacobian, errors) ?? throw new SolutionNotFoundException(
            "The number of hydrogen bonds cannot be calculated. In extreme cold, they are too strong for the digits of a number.");
}
