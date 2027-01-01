namespace ReferenceComparison.Libraries;

/// <summary>A number in the data of CoolPropSharp that was corrected, because the one of CoolProp 8.1.0 is wrong.</summary>
/// <param name="File">The file below the folder <c>data</c>.</param>
/// <param name="Path">
/// The way to the number: names of properties and positions in lists. "CAS=105-37-3" is the record with this CAS number.
/// </param>
/// <param name="Ours">The corrected value, as JSON.</param>
/// <param name="Original">The value of CoolProp 8.1.0, or null if its file has no such property.</param>
/// <param name="Reference">Where <c>docs/DIFFERENCES.md</c> has the proof.</param>
internal sealed record CorrectedNumber(string File, string Path, string Ours, string? Original, string Reference)
{
    /// <summary>
    /// All of them. The stored states of R245fa and its curves for the enthalpy and entropy of the saturated liquid were
    /// corrected too, but no result depends on them.
    /// </summary>
    public static CorrectedNumber[] All { get; } =
    [
        new("fluids/R245fa.json", "EOS/0/alpha0/0/a1", "-13.38560883", "-13.4283638514", "01-B-8"),
        new("fluids/R245fa.json", "EOS/0/alpha0/0/a2", "9.845374371", "9.87236538", "01-B-8"),
        new("fluids/R245fa.json", "EOS/0/alpha0/2/t/0", "0.5198941476780403", "0.5197115834815994", "01-B-8"),
        new("fluids/R245fa.json", "EOS/0/alpha0/2/t/1", "2.3652841853820754", "2.364453600524394", "01-B-8"),
        new("fluids/R245fa.json", "EOS/0/alpha0/2/t/2", "5.737570548699094", "5.735555763648281", "01-B-8"),

        new("fluids/n-Pentane.json", "TRANSPORT/viscosity/higher_order/Ai/0", "5.08307e-08", "-5.08307e-08", "04-16.2"),
        new("fluids/R22.json", "TRANSPORT/conductivity/sigma_eta", "4.666e-10", null, "04-16.4"),
        new("fluids/R22.json", "TRANSPORT/conductivity/epsilon_over_k", "284.72", null, "04-16.4"),
        new("fluids/R124.json", "TRANSPORT/conductivity/sigma_eta", "5.501e-10", null, "04-16.4"),
        new("fluids/R124.json", "TRANSPORT/conductivity/epsilon_over_k", "275.8", null, "04-16.4"),
        new("fluids/Toluene.json", "TRANSPORT/conductivity/critical/R0", "1.02", null, "04-16.10"),
        new("fluids/Ethanol.json", "TRANSPORT/conductivity/critical/R0", "1.02", null, "04-16.10"),
        new("fluids/EthylBenzene.json", "TRANSPORT/conductivity/critical/R0", "1.02", "1.03", "04-16.10"),
        new("fluids/o-Xylene.json", "TRANSPORT/conductivity/critical/R0", "1.02", "1.03", "04-16.10"),
        new("fluids/m-Xylene.json", "TRANSPORT/conductivity/critical/R0", "1.02", "1.03", "04-16.10"),
        new("fluids/p-Xylene.json", "TRANSPORT/conductivity/critical/R0", "1.02", "1.03", "04-16.10"),
        new("fluids/Ethane.json", "TRANSPORT/conductivity/critical/R0", "1.01", "1.03", "04-16.11"),
        new("fluids/Ethane.json", "TRANSPORT/conductivity/critical/T_ref", "610.66", null, "04-16.11"),

        new("incompressible/T72.json", "saturation_pressure/type", "\"exponential\"", "\"exppolynomial\"", "07-A10.8"),
        new("incompressible/T72.json", "saturation_pressure/coeffs",
            "[-4487.762, -81.94109, -21.19914]",
            "[[10.1243], [0.01638719], [-1.584429e-06], [1.406211e-11]]", "07-A10.8"),
        new("incompressible/HC40.json", "saturation_pressure/coeffs",
            "[[10.24349], [0.04185805], [-0.0001343566], [2.5549e-07]]",
            "[[10.23251], [0.04175479], [-0.0001256691], [3.463987e-07]]", "07-A10.9"),

        new("mixtures/mixture_binary_pairs.json", "function=R1234yf-R1234ze(E)/gammaT", "0.993309", "0.999309", "08-4.1"),
        new("mixtures/mixture_departure_functions.json", "Name=R1234yf-R1234ze(E)/t/0", "0.012643", "0.012645", "08-4.1"),

        new("pcsaft/all_pcsaft_fluids.json", "CAS=105-37-3/m", "3.7954", "3.9629", "09-P10"),
        new("pcsaft/all_pcsaft_fluids.json", "CAS=105-37-3/sigma", "3.4169", "3.5482", "09-P10"),
        new("pcsaft/all_pcsaft_fluids.json", "CAS=105-37-3/u", "233.09", "242.27", "09-P10"),
        new("pcsaft/all_pcsaft_fluids.json", "CAS=105-37-3/dipm", "1.74", "1.87", "09-P10"),
    ];
}
