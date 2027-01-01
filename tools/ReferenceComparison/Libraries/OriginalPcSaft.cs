using System.Runtime.InteropServices;
using System.Text;
using CoolPropSharp;
using ReferenceComparison.Judging;
using ReferenceComparison.Suites;

namespace ReferenceComparison.Libraries;

/// <summary>
/// A state as the original returns it. It does not tell the densities and compositions of liquid and vapour.
/// </summary>
/// <param name="Temperature">In K.</param>
/// <param name="Pressure">In Pa.</param>
/// <param name="Density">In mol/m³, of both phases together.</param>
/// <param name="Quality">Vapour quality, or -1 for a single phase.</param>
/// <param name="Phase">
/// The phase that has the composition of everything together: the only one, or the saturated one.
/// </param>
internal sealed record OriginalPcSaftState(
    double Temperature, double Pressure, double Density, double Quality, PcSaftPhase? Phase)
{
    public bool IsMixture => Quality >= 0;
}

/// <summary>Asks the original for what its function <c>PropsSI</c> does not provide.</summary>
internal sealed class OriginalPcSaft
{
    private const int MessageLength = 2_000;

    private static readonly Dictionary<string, OriginalPcSaft> s_equations = [];

    private readonly int _handle;

    private OriginalPcSaft(string fluid, bool isUniform)
    {
        Components = PcSaftSuite.ComponentsOf(fluid);
        _handle = Call((out int error, StringBuilder message, int length) => Native.AbstractState_factory(
            "PCSAFT", string.Join('&', Components.Select(component => component.Name)), out error, message, length));
        SetFractions(PcSaftSuite.FractionsOf(fluid));
        if (isUniform)
        {
            Impose("liquid");
        }
    }

    private delegate T Function<out T>(out int error, StringBuilder message, int length);

    public PcSaftComponent[] Components { get; }

    public bool HasWater => Components.Any(PcSaftSuite.IsWater);

    /// <summary>The equation for the components of a fluid, at any composition. No phases are searched.</summary>
    public static OriginalPcSaft For(string fluid)
    {
        string components = string.Join('&', fluid.Split('&').Select(part => part.Split('[')[0]));
        if (!s_equations.TryGetValue(components, out OriginalPcSaft? equation))
        {
            s_equations[components] = equation = new OriginalPcSaft(fluid, isUniform: true);
        }

        return equation;
    }

    /// <summary>The state that the original finds, or null when it refuses.</summary>
    public static OriginalPcSaftState? StateOf(Question question)
    {
        // Its last state would influence the next one, so each question gets a new object.
        var whole = new OriginalPcSaft(question.Fluid, isUniform: false);
        try
        {
            whole.Update(question.Inputs);
            double temperature = whole.Output("T");
            double density = whole.Output("Dmolar");
            double quality = whole.Output("Phase") == Phases.TwoPhase ? whole.Output("Q") : -1;
            PcSaftPhase? phase = quality is -1 or 0 or 1
                ? new PcSaftPhase(For(question.Fluid), temperature, density, PcSaftSuite.FractionsOf(question.Fluid))
                : null;
            return new OriginalPcSaftState(temperature, whole.Output("P"), density, quality, phase);
        }
        catch (OriginalCoolPropException)
        {
            return null;
        }
        finally
        {
            Native.AbstractState_free(whole._handle, out _, new StringBuilder(MessageLength), MessageLength);
        }
    }

    /// <summary>The vapour quality in kg/kg that belongs to a molar one, or null when the original refuses.</summary>
    public static double? MassQualityOf(string fluid, double temperature, double quality)
    {
        var state = new OriginalPcSaft(fluid, isUniform: false);
        try
        {
            state.Update(new Inputs("Q", quality, "T", temperature));
            return state.Output("Qmass");
        }
        catch (OriginalCoolPropException)
        {
            return null;
        }
        finally
        {
            Native.AbstractState_free(state._handle, out _, new StringBuilder(MessageLength), MessageLength);
        }
    }

    public static Answer FugacityCoefficient(Question question)
    {
        var state = new OriginalPcSaft(question.Fluid, isUniform: false);
        try
        {
            state.Update(question.Inputs);
            var coefficients = new double[state.Components.Length];
            Call((out int error, StringBuilder message, int length) =>
            {
                Native.AbstractState_get_fugacity_coefficients(
                    state._handle, coefficients, coefficients.Length, out _, out error, message, length);
                return 0;
            });

            // At a negative pressure there is no fugacity.
            double value = coefficients[PcSaftJudge.IndexIn(question.Output)];
            return double.IsNaN(value) ? Answer.Refused("no fugacity") : Answer.Of(value);
        }
        catch (OriginalCoolPropException refusal)
        {
            return Answer.Refused(refusal.Message);
        }
        finally
        {
            Native.AbstractState_free(state._handle, out _, new StringBuilder(MessageLength), MessageLength);
        }
    }

    public double PressureAt(double temperature, double density, double[] fractions)
    {
        SetUniformState(temperature, density, fractions);
        return Output("P");
    }

    /// <summary>A_res/(n R T).</summary>
    public double EnergyAt(double temperature, double density, double[] fractions)
    {
        SetUniformState(temperature, density, fractions);
        return Output("alphar");
    }

    private void SetUniformState(double temperature, double density, double[] fractions)
    {
        SetFractions(fractions);
        Update(new Inputs("Dmolar", density, "T", temperature));
    }

    private void Update(Inputs inputs)
    {
        if (inputs.ImposedPhase is { } phase)
        {
            Impose(phase);
        }

        // The original names each pair in one order only.
        int pair = Native.get_input_pair_index($"{inputs.Name1}{inputs.Name2}_INPUTS");
        Inputs ordered = pair >= 0 ? inputs : (inputs with { ImposedPhase = null }).Swapped();
        pair = pair >= 0 ? pair : Native.get_input_pair_index($"{ordered.Name1}{ordered.Name2}_INPUTS");
        Call((out int error, StringBuilder message, int length) =>
        {
            Native.AbstractState_update(_handle, pair, ordered.Value1, ordered.Value2, out error, message, length);
            return 0;
        });
    }

    private void Impose(string phase) => Call((out int error, StringBuilder message, int length) =>
    {
        Native.AbstractState_specify_phase(_handle, $"phase_{phase}", out error, message, length);
        return 0;
    });

    private void SetFractions(double[] fractions) => Call((out int error, StringBuilder message, int length) =>
    {
        Native.AbstractState_set_fractions(_handle, fractions, fractions.Length, out error, message, length);
        return 0;
    });

    private double Output(string name) => Call((out int error, StringBuilder message, int length) =>
        Native.AbstractState_keyed_output(_handle, Native.get_param_index(name), out error, message, length));

    private static T Call<T>(Function<T> function)
    {
        var message = new StringBuilder(MessageLength);
        T result = function(out int error, message, message.Capacity);
        return error == 0 ? result : throw new OriginalCoolPropException(message.ToString());
    }

    /// <summary>The DLL's C interface. A C "long" is 32 bits on Windows, hence <see cref="int"/>.</summary>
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
        public static extern void AbstractState_free(
            int handle, out int error, StringBuilder message, int messageLength);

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
        public static extern double AbstractState_keyed_output(
            int handle, int output, out int error, StringBuilder message, int messageLength);

        [DllImport(Library)]
        public static extern void AbstractState_get_fugacity_coefficients(
            int handle, [Out] double[] values, int capacity, out int count,
            out int error, StringBuilder message, int messageLength);
    }
}
