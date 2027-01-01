using System.Runtime.InteropServices;
using System.Text;
using CoolPropSharp;

namespace ReferenceComparison.Libraries;

/// <summary>One phase of a mixture as a library describes it.</summary>
/// <param name="Fractions">The mole fraction of each component.</param>
/// <param name="Density">In mol/m3.</param>
/// <param name="Amount">Its share of the whole mixture in mol/mol.</param>
internal sealed record PhaseOfMixture(double[] Fractions, double Density, double Amount);

/// <summary>A state of a mixture: a single phase, or first the liquid and then the vapour.</summary>
/// <param name="Temperature">In K.</param>
/// <param name="Pressure">In Pa.</param>
/// <param name="Phases">The phases.</param>
internal sealed record StateOfMixture(double Temperature, double Pressure, PhaseOfMixture[] Phases)
{
    /// <summary>In mol/m3, of all phases together.</summary>
    public double Density => 1 / Phases.Sum(phase => phase.Amount / phase.Density);
}

/// <summary>
/// A mixture in the original library. Unlike <c>PropsSI</c>, it tells the compositions of the phases, and it can evaluate the
/// equation of state for any other composition.
/// </summary>
internal sealed class OriginalMixture : IDisposable
{
    private const int MessageLength = 4_000;

    private readonly int _handle;
    private readonly string _backend;

    /// <param name="name">For example "HEOS::Methane[0.4]&amp;Ethane[0.6]", or a predefined mixture.</param>
    public OriginalMixture(string name)
    {
        Model = (MixtureModel)Fluid.Load(name);
        _backend = name[..name.IndexOf("::", StringComparison.Ordinal)];
        Whole = [.. Model.Composition];
        MolarMasses =
            [.. Model.Components.Select(component => OriginalCoolProp.Props1SI($"{_backend}::{component}", "molar_mass"))];
        var message = new StringBuilder(MessageLength);
        _handle = Native.AbstractState_factory(
            _backend, string.Join('&', Model.Components), out int error, message, message.Capacity);
        ThrowIfFailed(error, message);
        SetFractions(Whole);
    }

    private delegate void Call(out int error, StringBuilder message, int length);

    private delegate double Reading(out int error, StringBuilder message, int length);

    /// <summary>The same mixture in our library, which knows the names and the composition.</summary>
    public MixtureModel Model { get; }

    /// <summary>The mole fractions of the whole mixture.</summary>
    public double[] Whole { get; }

    /// <summary>In kg/mol.</summary>
    public double[] MolarMasses { get; }

    /// <summary>Returns the state that the original finds.</summary>
    /// <exception cref="OriginalCoolPropException">It finds none.</exception>
    public StateOfMixture StateAt(Inputs inputs)
    {
        SetFractions(Whole);
        int pair = Native.get_input_pair_index($"{inputs.Name1}{inputs.Name2}_INPUTS");
        Inputs ordered = pair >= 0 ? inputs : inputs.Swapped();
        pair = Native.get_input_pair_index($"{ordered.Name1}{ordered.Name2}_INPUTS");
        Update(pair, ordered.Value1, ordered.Value2);
        double quality = Output("Q");
        PhaseOfMixture[] phases = quality is >= 0 and <= 1
            ? [SaturatedPhase("liquid", 1 - quality), SaturatedPhase("gas", quality)]
            : [new PhaseOfMixture(Whole, Output("Dmolar"), 1)];
        return new StateOfMixture(Output("T"), Output("P"), phases);
    }

    /// <summary>Evaluates the equation of state directly, without any search.</summary>
    /// <returns>ln(f_i / Pa) of all components and the pressure in Pa.</returns>
    public (double[] LogFugacities, double Pressure) Evaluate(PhaseOfMixture phase, double temperature)
    {
        SetFractions(phase.Fractions);
        return AtDensity(phase.Density, temperature, () => (
            Enumerable.Range(0, Whole.Length).Select(i => Math.Log(FugacityOf(i))).ToArray(), Output("P")));
    }

    /// <summary>A property that is the average over the phases of a state, such as the molar enthalpy.</summary>
    /// <param name="state">The state.</param>
    /// <param name="property">The name of the property.</param>
    public double AverageOf(StateOfMixture state, string property) => state.Phases.Sum(phase =>
    {
        SetFractions(phase.Fractions);
        return phase.Amount * AtDensity(phase.Density, state.Temperature, () => Output(property));
    });

    /// <summary>
    /// Whether a phase is a gas that can be compressed from zero density to its state without becoming unstable, or a liquid
    /// that can be compressed from its state to a high density. Densities between the two mean nothing.
    /// </summary>
    public bool IsGasOrLiquid(PhaseOfMixture phase, double temperature)
    {
        const int Steps = 200;
        const double EndOfUnstableRegion = 3; // as a multiple of the reducing density
        SetFractions(phase.Fractions);
        if (Model is CubicModel cubic)
        {
            // The isotherm has at most one maximum and one minimum below the density of closest packing.
            return AtDensity(phase.Density, temperature, Slope) > 0 && phase.Density < ClosestPacking(cubic, phase.Fractions);
        }

        double end = Math.Max(phase.Density, EndOfUnstableRegion * Output("rhomolar_reducing"));
        bool Rises(double low, double high) => Enumerable.Range(1, Steps)
            .Select(i => low + (high - low) * i / Steps)
            .All(density => AtDensity(density, temperature, Slope) > 0);

        return AtDensity(phase.Density, temperature, Slope) > 0 && (Rises(0, phase.Density) || Rises(phase.Density, end));
    }

    /// <summary>
    /// The density at which the molecules fill all of the space, 1/b in mol/m3. The covolumes b = Omega R Tc / pc of the
    /// components are averaged with the mole fractions.
    /// </summary>
    private double ClosestPacking(CubicModel model, double[] fractions)
    {
        const double GasConstant = 8.31446261815324;
        double omega = _backend == "SRK" ? 0.08664034996 : 0.07779607390;
        return 1 / model.Fluids
            .Select((fluid, i) => fractions[i] * omega * GasConstant * fluid.CriticalTemperature / fluid.CriticalPressure)
            .Sum();
    }

    public void Dispose() =>
        Native.AbstractState_free(_handle, out _, new StringBuilder(MessageLength), MessageLength);

    /// <summary>Calculates something at a density. The imposed phase prevents a search for two phases.</summary>
    private T AtDensity<T>(double density, double temperature, Func<T> calculate)
    {
        Do((out int error, StringBuilder message, int length) =>
            Native.AbstractState_specify_phase(_handle, "phase_gas", out error, message, length));
        try
        {
            Update(Native.get_input_pair_index("DmolarT_INPUTS"), density, temperature);
            return calculate();
        }
        finally
        {
            Do((out int error, StringBuilder message, int length) =>
                Native.AbstractState_unspecify_phase(_handle, out error, message, length));
        }
    }

    private PhaseOfMixture SaturatedPhase(string name, double amount)
    {
        var fractions = new double[Whole.Length + 1];
        Do((out int error, StringBuilder message, int length) => Native.AbstractState_get_mole_fractions_satState(
            _handle, name, fractions, fractions.Length, out _, out error, message, length));
        double density = Read((out int error, StringBuilder message, int length) =>
            Native.AbstractState_keyed_output_satState(_handle, name, IndexOf("Dmolar"), out error, message, length));
        return new PhaseOfMixture(fractions[..^1], density, amount);
    }

    private void SetFractions(double[] fractions) => Do((out int error, StringBuilder message, int length) =>
        Native.AbstractState_set_fractions(_handle, fractions, fractions.Length, out error, message, length));

    private void Update(int pair, double first, double second) => Do((out int error, StringBuilder message, int length) =>
        Native.AbstractState_update(_handle, pair, first, second, out error, message, length));

    /// <summary>The derivative of the pressure with respect to the density in mol/m3 at constant temperature.</summary>
    private double Slope() => Read((out int error, StringBuilder message, int length) =>
        Native.AbstractState_first_partial_deriv(
            _handle, IndexOf("P"), IndexOf("Dmolar"), IndexOf("T"), out error, message, length));

    private double FugacityOf(int component) => Read((out int error, StringBuilder message, int length) =>
        Native.AbstractState_get_fugacity(_handle, component, out error, message, length));

    private double Output(string name) => Read((out int error, StringBuilder message, int length) =>
        Native.AbstractState_keyed_output(_handle, IndexOf(name), out error, message, length));

    private static int IndexOf(string parameter) => Native.get_param_index(parameter);

    private static void Do(Call call)
    {
        var message = new StringBuilder(MessageLength);
        call(out int error, message, message.Capacity);
        ThrowIfFailed(error, message);
    }

    private static double Read(Reading reading)
    {
        double result = 0;
        Do((out int error, StringBuilder message, int length) => result = reading(out error, message, length));
        return result;
    }

    private static void ThrowIfFailed(int error, StringBuilder message)
    {
        if (error != 0)
        {
            throw new OriginalCoolPropException(message.ToString());
        }
    }

    /// <summary>The functions of the DLL for mixtures. <see cref="OriginalCoolProp"/> has the others.</summary>
    private static class Native
    {
        private const string Library = "CoolProp";

        [DllImport(Library, CharSet = CharSet.Ansi)]
        public static extern int get_param_index(string name);

        [DllImport(Library, CharSet = CharSet.Ansi)]
        public static extern int get_input_pair_index(string name);

        [DllImport(Library, CharSet = CharSet.Ansi)]
        public static extern int AbstractState_factory(
            string backend, string fluids, out int error, StringBuilder message, int messageLength);

        [DllImport(Library)]
        public static extern void AbstractState_free(int handle, out int error, StringBuilder message, int messageLength);

        [DllImport(Library)]
        public static extern void AbstractState_set_fractions(
            int handle, double[] fractions, int count, out int error, StringBuilder message, int messageLength);

        [DllImport(Library)]
        public static extern void AbstractState_update(
            int handle, int inputPair, double value1, double value2,
            out int error, StringBuilder message, int messageLength);

        [DllImport(Library, CharSet = CharSet.Ansi)]
        public static extern void AbstractState_specify_phase(
            int handle, string phase, out int error, StringBuilder message, int messageLength);

        [DllImport(Library)]
        public static extern void AbstractState_unspecify_phase(
            int handle, out int error, StringBuilder message, int messageLength);

        [DllImport(Library)]
        public static extern double AbstractState_keyed_output(
            int handle, int parameter, out int error, StringBuilder message, int messageLength);

        [DllImport(Library)]
        public static extern double AbstractState_get_fugacity(
            int handle, int component, out int error, StringBuilder message, int messageLength);

        [DllImport(Library)]
        public static extern double AbstractState_first_partial_deriv(
            int handle, int of, int withRespectTo, int heldConstant,
            out int error, StringBuilder message, int messageLength);

        [DllImport(Library, CharSet = CharSet.Ansi)]
        public static extern void AbstractState_get_mole_fractions_satState(
            int handle, string phase, double[] fractions, int length, out int count,
            out int error, StringBuilder message, int messageLength);

        [DllImport(Library, CharSet = CharSet.Ansi)]
        public static extern double AbstractState_keyed_output_satState(
            int handle, string phase, int parameter, out int error, StringBuilder message, int messageLength);
    }
}
