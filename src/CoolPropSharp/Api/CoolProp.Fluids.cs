using CoolPropSharp.Api;

namespace CoolPropSharp;

/// <content>Functions that concern the fluids themselves: reference states, own fluids, fitted equations.</content>
public static partial class CoolProp
{
    /// <summary>
    /// Changes the zero of enthalpy and entropy of a fluid for the whole process, also in mixtures that contain it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Models that already exist are not affected. To change a single model instead, use
    /// <see cref="PureFluidModel.WithReferenceState"/> or <see cref="MixtureModel.WithReferenceState"/>.
    /// </para>
    /// <para>
    /// For a mixture, only this composition is changed, however it is written: "R454C.mix" and its components with the same mole
    /// fractions are one mixture. Each composition that is used in one energy balance needs the same zero, so the methods of
    /// <see cref="MixtureModel"/> are better where compositions change. A reference state of a mixture is found again whenever its
    /// model is created, so a later change of a component does not alter it. The original refuses all mixtures.
    /// </para>
    /// </remarks>
    /// <param name="fluid">
    /// A pure fluid, for example "R134a" or "HEOS::R134a", or a mixture, for example "R454C.mix" or "PR::Methane[0.9]&amp;Ethane[0.1]".
    /// </param>
    /// <param name="reference">The new reference state.</param>
    /// <exception cref="UnknownFluidException">There is no such fluid.</exception>
    /// <exception cref="OutOfRangeException">The fluid does not exist at the reference state.</exception>
    /// <exception cref="UnsupportedModelException">The text names a fluid of a backend without reference states.</exception>
    /// <exception cref="PropertyNotAvailableException">The equations of the mixture give no enthalpy.</exception>
    public static void SetReferenceState(string fluid, ReferenceState reference)
    {
        ArgumentNullException.ThrowIfNull(reference);
        lock (s_changeLock)
        {
            if (s_models.Get(fluid) is MixtureModel mixture)
            {
                mixture.WithReferenceState(reference); // Refuses an impossible one now and not in the next calculation.
                Backend backend = FluidStringParser.Parse(fluid, Configuration.FractionDecimalSeparator).Backend;
                ReplaceLibraries(libraries => libraries.With(backend, mixture, reference));
                return;
            }

            PureFluidModel changed = LoadPureFluid(fluid).WithReferenceState(reference);
            ReplaceLibraries(libraries => libraries with { Fluids = libraries.Fluids.With(changed.Data) });
        }
    }

    /// <summary>
    /// Changes the zero of enthalpy and entropy of a fluid for the whole process, by the name CoolProp uses.
    /// </summary>
    /// <param name="fluid">A pure fluid or a mixture, for example "R134a" or "R454C.mix".</param>
    /// <param name="reference">
    /// "IIR", "ASHRAE", "NBP" for the normal boiling point, or "DEF" for that of the data file. "RESET" does the same
    /// as "DEF".
    /// </param>
    /// <inheritdoc cref="SetReferenceState(string, ReferenceState)" path="/exception"/>
    /// <exception cref="ArgumentException">The name is not one of these.</exception>
    public static void SetReferenceState(string fluid, string reference) =>
        SetReferenceState(fluid, reference switch
        {
            "IIR" => ReferenceState.Iir,
            "ASHRAE" => ReferenceState.Ashrae,
            "NBP" => ReferenceState.NormalBoilingPoint,

            // The original ignores RESET, although it documents it as "Remove the offset". Listed in
            // docs/DIFFERENCES.md as 05-B3.
            "DEF" or "RESET" => ReferenceState.Default,
            null => throw new ArgumentNullException(nameof(reference)),
            _ => throw new ArgumentException(
                $"There is no reference state '{reference}'. Use IIR, ASHRAE, NBP or DEF.", nameof(reference)),
        });

    /// <summary>Adds fluids for the whole process.</summary>
    /// <param name="json">One fluid or a list of fluids in the format of CoolProp's own fluid files.</param>
    /// <param name="replaceExisting">
    /// Whether to replace a fluid that exists already. Otherwise this is an error.
    /// </param>
    /// <exception cref="InvalidFluidDataException">The text cannot be read, or a fluid exists already.</exception>
    public static void AddFluids(string json, bool replaceExisting = false)
    {
        lock (s_changeLock)
        {
            ReplaceLibraries(libraries => libraries with { Fluids = libraries.Fluids.With(json, replaceExisting) });
        }
    }

    /// <summary>Adds fluids for cubic equations, "SRK::" and "PR::", for the whole process.</summary>
    /// <param name="json">One fluid or a list, in the format of <c>data/cubics/all_cubic_fluids.json</c>.</param>
    /// <param name="replaceExisting">
    /// Whether to replace a fluid that exists already. Otherwise this is an error.
    /// </param>
    /// <exception cref="InvalidFluidDataException">The text cannot be read, or a fluid exists already.</exception>
    public static void AddCubicFluids(string json, bool replaceExisting = false)
    {
        lock (s_changeLock)
        {
            ReplaceLibraries(libraries => libraries with { Cubics = libraries.Cubics.With(json, replaceExisting) });
        }
    }

    /// <summary>Adds substances for PC-SAFT, "PCSAFT::", for the whole process.</summary>
    /// <param name="json">One substance or a list, in the format of <c>data/pcsaft/all_pcsaft_fluids.json</c>.</param>
    /// <param name="replaceExisting">
    /// Whether to replace a substance that exists already. Otherwise this is an error.
    /// </param>
    /// <exception cref="InvalidFluidDataException">The text cannot be read, or a substance exists already.</exception>
    public static void AddPcSaftSubstances(string json, bool replaceExisting = false)
    {
        lock (s_changeLock)
        {
            ReplaceLibraries(libraries => libraries with { PcSaft = libraries.PcSaft.With(json, replaceExisting) });
        }
    }

    /// <summary>
    /// Adds incompressible liquids for the whole process. They are then known as "INCOMP::" and their name.
    /// </summary>
    /// <param name="json">
    /// One liquid or a list in the format of the incompressible fluids of CoolProp. A liquid with the name of an
    /// existing one replaces it.
    /// </param>
    /// <exception cref="InvalidFluidDataException">
    /// The text cannot be read, or it would turn a pure liquid into a solution or the other way round.
    /// </exception>
    public static void AddIncompressibleLiquids(string json)
    {
        lock (s_changeLock)
        {
            ReplaceLibraries(libraries => libraries with { Liquids = libraries.Liquids.With(json) });
        }
    }

    /// <summary>
    /// Returns a saturation property from a simple fitted equation. This is fast, but only accurate to about 0.01 to
    /// 1 %. For accurate values use <see cref="PropsSI(string, string, double, string, double, string)"/> with "Q".
    /// </summary>
    /// <param name="fluid">A pure fluid, for example "Water".</param>
    /// <param name="output">"P", "Dmolar" or "T".</param>
    /// <param name="quality">0 for the saturated liquid or 1 for the saturated vapour.</param>
    /// <param name="input">"T", or "P" or "Dmolar" to find a temperature.</param>
    /// <param name="value">Value of the input.</param>
    /// <exception cref="FluidPropertyException">
    /// There is no such fluid, property or equation, or the text names a mixture or another backend.
    /// </exception>
    public static double SaturationAncillary(string fluid, string output, double quality, string input, double value)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(input);
        return LoadPureFluid(fluid).SaturationAncillary(
            PropertyCatalogue.Describe(output).Property, quality, PropertyCatalogue.Describe(input).Property, value);
    }

    /// <summary>Converts a temperature from kelvin to degrees Fahrenheit.</summary>
    public static double KelvinToFahrenheit(double kelvin) => 1.8 * kelvin - 459.67;

    /// <summary>Converts a temperature from degrees Fahrenheit to kelvin.</summary>
    public static double FahrenheitToKelvin(double fahrenheit) => (fahrenheit + 459.67) * 5 / 9;

    private static PureFluidModel LoadPureFluid(string fluid) =>
        s_models.Get(fluid) as PureFluidModel ?? throw new UnsupportedModelException(
            $"'{fluid}' is not a pure fluid with a Helmholtz energy equation, which this function needs.");

    private static void ReplaceLibraries(Func<FluidLibraries, FluidLibraries> change) =>
        ReplaceFactory(s_models.Factory.With(change(s_models.Factory.Libraries)));

    /// <summary>All models are created anew, because each keeps the data it was created with.</summary>
    private static void ReplaceFactory(ModelFactory factory) => s_models = new ModelCache(factory);
}
