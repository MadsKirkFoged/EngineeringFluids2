namespace CoolPropSharp.Api;

/// <summary>
/// The two input names of a calculation, such as "T" and "P|gas", translated into properties and a phase.
/// </summary>
/// <remarks>
/// Names that do not form a usable pair are accepted at first. Constants of a fluid can be requested without
/// meaningful inputs, so the names only matter once a state is needed.
/// </remarks>
internal sealed class StateInputs
{
    private const char PhaseSeparator = '|';

    private readonly string _firstName;
    private readonly string _secondName;
    private readonly Property _first;
    private readonly Property _second;
    private readonly Phase? _imposedPhase;

    private StateInputs(string firstName, string secondName, Phase? imposedPhase)
    {
        _firstName = firstName;
        _secondName = secondName;
        _imposedPhase = imposedPhase;

        bool firstIsKnown = PropertyCatalogue.TryFind(firstName, out _first);
        bool secondIsKnown = PropertyCatalogue.TryFind(secondName, out _second);
        CanDefineState = firstIsKnown && secondIsKnown && InputPairs.CanDefineState(_first, _second);
    }

    /// <summary>Whether both names are known and together can define a state.</summary>
    public bool CanDefineState { get; }

    /// <exception cref="UnsupportedInputException">A phase hint is wrong.</exception>
    public static StateInputs Parse(string firstName, string secondName)
    {
        (string first, string? firstHint) = SplitPhaseHint(firstName);
        (string second, string? secondHint) = SplitPhaseHint(secondName);
        if (firstHint is not null && secondHint is not null)
        {
            throw new UnsupportedInputException(
                $"Give the phase with one input only, not with both '{firstName}' and '{secondName}'.");
        }

        string? hint = firstHint ?? secondHint;
        return new StateInputs(first, second, hint is null ? null : PhaseNames.ParseHint(hint));
    }

    /// <summary>Whether the output is one of the two inputs, so that its value is already known.</summary>
    public bool Contains(RequestedOutput output) => IsFirst(output) || IsProperty(output, _second);

    /// <summary>Whether the output is the first input.</summary>
    public bool IsFirst(RequestedOutput output) => IsProperty(output, _first);

    private bool IsProperty(RequestedOutput output, Property input) =>
        CanDefineState && output is PropertyOutput { Property: var property } && property == input;

    /// <exception cref="UnknownPropertyException">One of the names is not a property.</exception>
    /// <exception cref="UnsupportedInputException">The two properties cannot define a state.</exception>
    public FluidState FindState(FluidModel model, double firstValue, double secondValue)
    {
        if (!CanDefineState)
        {
            throw ExplainUnusableNames();
        }

        return model.StateAt(_first, firstValue, _second, secondValue, _imposedPhase);
    }

    private static (string Name, string? PhaseHint) SplitPhaseHint(string input) =>
        input.Split(PhaseSeparator) switch
        {
            [var name] => (name, null),
            [var name, var hint] => (name, hint),
            _ => throw new UnsupportedInputException(
                $"Input '{input}' may contain only one '{PhaseSeparator}', as in 'T|liquid'."),
        };

    private FluidPropertyException ExplainUnusableNames()
    {
        foreach (string name in new[] { _firstName, _secondName })
        {
            if (!PropertyCatalogue.TryFind(name, out _))
            {
                return new UnknownPropertyException(
                    $"There is no property named '{name}' to define a state with. Names are case sensitive.");
            }
        }

        return new UnsupportedInputException(
            $"The two inputs '{_firstName}' and '{_secondName}' cannot define a state together.");
    }
}
