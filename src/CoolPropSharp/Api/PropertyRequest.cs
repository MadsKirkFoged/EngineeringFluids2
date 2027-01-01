using System.Runtime.ExceptionServices;

namespace CoolPropSharp.Api;

/// <summary>
/// One or more outputs to calculate from two inputs: a call of <see cref="CoolProp"/> without the numbers.
/// </summary>
internal sealed class PropertyRequest
{
    private readonly RequestedOutput[] _outputs;
    private readonly StateInputs _inputs;

    /// <exception cref="UnknownPropertyException">An output cannot be read.</exception>
    /// <exception cref="UnsupportedInputException">A phase hint in an input is wrong.</exception>
    public PropertyRequest(IEnumerable<string> outputs, string firstName, string secondName)
    {
        _inputs = StateInputs.Parse(firstName, secondName);
        _outputs = [.. outputs.Select(RequestedOutputParser.Parse)];
    }

    /// <summary>Calculates the first output at one point.</summary>
    public double CalculateSingle(FluidModel model, double firstValue, double secondValue) =>
        PrepareReader(model, firstValue, secondValue)(_outputs[0]);

    /// <summary>Calculates every output (column) at every point (row).</summary>
    /// <returns>A table in which null marks a value that could not be calculated.</returns>
    /// <exception cref="FluidPropertyException">Nothing could be calculated. This is the first failure.</exception>
    public double?[,] CalculateTable(
        FluidModel model, IReadOnlyList<double> firstValues, IReadOnlyList<double> secondValues)
    {
        // Without points there is nothing to do, except for constants, which are requested without inputs.
        int points = firstValues.Count;
        int rows = points == 0 && !_inputs.CanDefineState ? 1 : points;

        var table = new double?[rows, _outputs.Length];
        FluidPropertyException? firstFailure = null;
        bool hasResult = false;

        for (int row = 0; row < rows; row++)
        {
            try
            {
                Func<RequestedOutput, double> read = PrepareReader(
                    model, firstValues.ElementAtOrDefault(row), secondValues.ElementAtOrDefault(row));
                for (int column = 0; column < _outputs.Length; column++)
                {
                    table[row, column] = ReadOrNull(read, _outputs[column], ref firstFailure);
                    hasResult |= table[row, column] is not null;
                }
            }
            catch (FluidPropertyException failure)
            {
                // There is no state at this point, so its whole row stays empty.
                firstFailure ??= failure;
            }
        }

        if (!hasResult && firstFailure is not null)
        {
            ExceptionDispatchInfo.Throw(firstFailure);
        }

        return table;
    }

    /// <summary>
    /// Does the common work for one point and returns a function that reads single outputs.
    /// </summary>
    /// <remarks>
    /// As in CoolProp, no state is calculated when only constants or only the inputs themselves are requested.
    /// The input values are then not checked either.
    /// </remarks>
    private Func<RequestedOutput, double> PrepareReader(FluidModel model, double firstValue, double secondValue)
    {
        if (_outputs.All(output => output.IsConstantOfFluid))
        {
            return output => output.ReadFrom(model);
        }

        if (_outputs.All(_inputs.Contains))
        {
            return output => _inputs.IsFirst(output) ? firstValue : secondValue;
        }

        FluidState state = _inputs.FindState(model, firstValue, secondValue);
        return output => output.ReadFrom(state);
    }

    private static double? ReadOrNull(
        Func<RequestedOutput, double> read, RequestedOutput output, ref FluidPropertyException? firstFailure)
    {
        try
        {
            return read(output);
        }
        catch (FluidPropertyException failure)
        {
            firstFailure ??= failure;
            return null;
        }
    }
}
