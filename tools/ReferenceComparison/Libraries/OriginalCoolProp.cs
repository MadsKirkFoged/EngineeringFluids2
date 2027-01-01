using System.Runtime.InteropServices;
using System.Text;

namespace ReferenceComparison.Libraries;

/// <summary>
/// Calls the original CoolProp 8.1.0 DLL. It is the yardstick our own results are measured against
/// and is used by this tool only; the library itself never depends on it.
/// </summary>
/// <remarks>
/// The original keeps global state (last error, reference states), so use it from one thread per process.
/// </remarks>
internal static class OriginalCoolProp
{
    private const int MessageLength = 2_000;


    /// <summary>Returns a property in SI units, or throws with the original's own error message.</summary>
    public static double PropsSI(string output, string name1, double value1, string name2, double value2, string fluid)
    {
        double result = Native.PropsSI(output, name1, value1, name2, value2, fluid);
        return double.IsFinite(result) ? result : throw new OriginalCoolPropException(TakeLastError());
    }

    /// <summary>Returns a property that does not depend on the state, such as the critical temperature.</summary>
    public static double Props1SI(string fluid, string output)
    {
        double result = Native.Props1SI(fluid, output);
        return double.IsFinite(result) ? result : throw new OriginalCoolPropException(TakeLastError());
    }

    /// <summary>Returns a value of an approximate saturation curve.</summary>
    public static double SaturationAncillary(string fluid, string output, int quality, string input, double value)
    {
        double result = Native.saturation_ancillary(fluid, output, quality, input, value);
        return double.IsFinite(result) ? result : throw new OriginalCoolPropException(TakeLastError());
    }

    /// <summary>Changes a setting for all calculations that follow.</summary>
    public static void SetSetting(string name, bool value) => Native.set_config_bool(name, value);

    /// <summary>
    /// Changes the zero of enthalpy and entropy for all calculations that follow. Returns false when the fluid has no
    /// such reference state.
    /// </summary>
    public static bool TrySetReferenceState(string fluid, string reference)
    {
        bool isPossible = Native.set_reference_stateS(fluid, reference) == 1;
        if (!isPossible)
        {
            TakeLastError();
        }

        return isPossible;
    }

    /// <summary>Returns global information, such as "version" or "FluidsList".</summary>
    public static string GlobalInformation(string key)
    {
        var text = new StringBuilder(200_000);
        return Native.get_global_param_string(key, text, text.Capacity) == 1
            ? text.ToString()
            : throw new OriginalCoolPropException($"No global information named '{key}'.");
    }

    /// <summary>Returns information about one fluid, such as "CAS" or "pure".</summary>
    public static string FluidInformation(string fluid, string key)
    {
        var text = new StringBuilder(200_000);
        return Native.get_fluid_param_string(fluid, key, text, text.Capacity) == 1
            ? text.ToString()
            : throw new OriginalCoolPropException(TakeLastError());
    }

    /// <summary>Reading "errstring" also clears it, so each failure reports its own message.</summary>
    private static string TakeLastError() => GlobalInformation("errstring");

    /// <summary>One thermodynamic state object inside the original library.</summary>
    public sealed class State : IDisposable
    {
        /// <summary>For the original a pure fluid is a mixture of one component.</summary>
        private const int OnlyComponent = 0;

        private readonly int _handle;

        public State(string backend, string fluids)
        {
            var message = new StringBuilder(MessageLength);
            _handle = Native.AbstractState_factory(backend, fluids, out int error, message, message.Capacity);
            ThrowIfFailed(error, message);
        }

        private delegate double Function(out int error, StringBuilder message, int messageLength);

        /// <summary>In Pa.</summary>
        public double Fugacity => Call((out int error, StringBuilder message, int length) =>
            Native.AbstractState_get_fugacity(_handle, OnlyComponent, out error, message, length));

        public double FugacityCoefficient => Call((out int error, StringBuilder message, int length) =>
            Native.AbstractState_get_fugacity_coefficient(_handle, OnlyComponent, out error, message, length));

        /// <summary>In J/mol.</summary>
        public double ChemicalPotential => Call((out int error, StringBuilder message, int length) =>
            Native.AbstractState_get_chemical_potential(_handle, OnlyComponent, out error, message, length));

        /// <summary>Changes the state. The names of both inputs are those of <c>PropsSI</c>.</summary>
        public void Update(Inputs inputs)
        {
            // The original names each pair in one order only, for example "PT_INPUTS" but not "TP_INPUTS".
            Inputs ordered = inputs;
            int pair = Native.get_input_pair_index($"{inputs.Name1}{inputs.Name2}_INPUTS");
            if (pair < 0)
            {
                ordered = (inputs with { ImposedPhase = null }).Swapped();
                pair = Native.get_input_pair_index($"{ordered.Name1}{ordered.Name2}_INPUTS");
            }

            if (inputs.ImposedPhase is { } phase)
            {
                Call((out int error, StringBuilder message, int length) =>
                {
                    Native.AbstractState_specify_phase(_handle, $"phase_{phase}", out error, message, length);
                    return 0;
                });
            }

            Call((out int error, StringBuilder message, int length) =>
            {
                Native.AbstractState_update(_handle, pair, ordered.Value1, ordered.Value2, out error, message, length);
                return 0;
            });
        }

        /// <summary>A property by the name that <c>PropsSI</c> uses.</summary>
        public double this[string output] => Call((out int error, StringBuilder message, int length) =>
            Native.AbstractState_keyed_output(_handle, IndexOf(output), out error, message, length));

        /// <summary>A derivative of a fluid with one phase.</summary>
        public double PartialDerivative(string of, string withRespectTo, string heldConstant) =>
            Call((out int error, StringBuilder message, int length) => Native.AbstractState_first_partial_deriv(
                _handle, IndexOf(of), IndexOf(withRespectTo), IndexOf(heldConstant), out error, message, length));

        /// <summary>A derivative along the saturation curve.</summary>
        public double SaturationDerivative(string of, string withRespectTo) =>
            Call((out int error, StringBuilder message, int length) => Native.AbstractState_first_saturation_deriv(
                _handle, IndexOf(of), IndexOf(withRespectTo), out error, message, length));

        /// <summary>A derivative of a mixture of liquid and vapour.</summary>
        public double TwoPhaseDerivative(string of, string withRespectTo, string heldConstant) =>
            Call((out int error, StringBuilder message, int length) => Native.AbstractState_first_two_phase_deriv(
                _handle, IndexOf(of), IndexOf(withRespectTo), IndexOf(heldConstant), out error, message, length));

        public double SecondTwoPhaseDerivative(
            string of, string withRespectTo, string heldConstant, string thenWithRespectTo, string thenHeldConstant) =>
            Call((out int error, StringBuilder message, int length) => Native.AbstractState_second_two_phase_deriv(
                _handle, IndexOf(of), IndexOf(withRespectTo), IndexOf(heldConstant), IndexOf(thenWithRespectTo),
                IndexOf(thenHeldConstant), out error, message, length));

        /// <summary>A derivative of the density that is smoothed up to a vapour quality.</summary>
        public double SplinedDerivative(string of, string withRespectTo, string heldConstant, double endQuality) =>
            Call((out int error, StringBuilder message, int length) =>
                Native.AbstractState_first_two_phase_deriv_splined(
                    _handle, IndexOf(of), IndexOf(withRespectTo), IndexOf(heldConstant), endQuality,
                    out error, message, length));

        public void Dispose() =>
            Native.AbstractState_free(_handle, out _, new StringBuilder(MessageLength), MessageLength);

        private static int IndexOf(string parameter) => Native.get_param_index(parameter);

        private static double Call(Function function)
        {
            var message = new StringBuilder(MessageLength);
            double result = function(out int error, message, message.Capacity);
            ThrowIfFailed(error, message);
            return result;
        }

        private static void ThrowIfFailed(int error, StringBuilder message)
        {
            if (error != 0)
            {
                throw new OriginalCoolPropException(message.ToString());
            }
        }
    }

    /// <summary>The DLL's C interface. A C "long" is 32 bits on Windows, hence <see cref="int"/>.</summary>
    private static class Native
    {
        private const string Library = "CoolProp";

        /// <summary>
        /// The original stores every table that it calculates, by default below the home folder of the user. Here the files go
        /// to a folder that exists only as long as this process. This must happen before the first call, whoever makes it.
        /// </summary>
        static Native()
        {
            string folder = Directory.CreateTempSubdirectory("ReferenceComparison-").FullName;
            AppDomain.CurrentDomain.ProcessExit += (_, _) => Directory.Delete(folder, recursive: true);
            set_config_string("ALTERNATIVE_TABLES_DIRECTORY", Path.Combine(folder, "grids"));
            set_config_string("ALTERNATIVE_SVDTABLES_DIRECTORY", Path.Combine(folder, "surfaces"));
        }

        [DllImport(Library, CharSet = CharSet.Ansi)]
        public static extern double PropsSI(
            string output, string name1, double value1, string name2, double value2, string fluid);

        [DllImport(Library, CharSet = CharSet.Ansi)]
        public static extern double Props1SI(string fluid, string output);

        [DllImport(Library, CharSet = CharSet.Ansi)]
        public static extern double saturation_ancillary(
            string fluid, string output, int quality, string input, double value);

        [DllImport(Library, CharSet = CharSet.Ansi)]
        public static extern int set_reference_stateS(string fluid, string reference);

        [DllImport(Library, CharSet = CharSet.Ansi)]
        public static extern void set_config_bool(string key, [MarshalAs(UnmanagedType.I1)] bool value);

        [DllImport(Library, CharSet = CharSet.Ansi)]
        private static extern void set_config_string(string key, string value);

        [DllImport(Library, CharSet = CharSet.Ansi)]
        public static extern int get_global_param_string(string key, StringBuilder output, int length);

        [DllImport(Library, CharSet = CharSet.Ansi)]
        public static extern int get_fluid_param_string(string fluid, string key, StringBuilder output, int length);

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
        public static extern double AbstractState_first_partial_deriv(
            int handle, int of, int withRespectTo, int heldConstant,
            out int error, StringBuilder message, int messageLength);

        [DllImport(Library)]
        public static extern double AbstractState_first_saturation_deriv(
            int handle, int of, int withRespectTo, out int error, StringBuilder message, int messageLength);

        [DllImport(Library)]
        public static extern double AbstractState_get_fugacity(
            int handle, int component, out int error, StringBuilder message, int messageLength);

        [DllImport(Library)]
        public static extern double AbstractState_get_fugacity_coefficient(
            int handle, int component, out int error, StringBuilder message, int messageLength);

        [DllImport(Library)]
        public static extern double AbstractState_get_chemical_potential(
            int handle, int component, out int error, StringBuilder message, int messageLength);

        [DllImport(Library)]
        public static extern double AbstractState_first_two_phase_deriv(
            int handle, int of, int withRespectTo, int heldConstant,
            out int error, StringBuilder message, int messageLength);

        [DllImport(Library)]
        public static extern double AbstractState_second_two_phase_deriv(
            int handle, int of, int withRespectTo, int heldConstant, int thenWithRespectTo, int thenHeldConstant,
            out int error, StringBuilder message, int messageLength);

        [DllImport(Library)]
        public static extern double AbstractState_first_two_phase_deriv_splined(
            int handle, int of, int withRespectTo, int heldConstant, double endQuality,
            out int error, StringBuilder message, int messageLength);
    }
}

/// <summary>The original CoolProp refused or failed to calculate a value.</summary>
internal sealed class OriginalCoolPropException(string message) : Exception(message);
