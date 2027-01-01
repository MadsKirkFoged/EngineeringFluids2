namespace CoolPropSharp.Api;

/// <summary>
/// A family of equations. CoolProp calls it a backend and names it in front of the fluid, as in "PR::Propane".
/// </summary>
internal enum Backend
{
    /// <summary>Multiparameter Helmholtz energy equations, for pure fluids and mixtures. The default.</summary>
    Helmholtz,

    /// <summary>GERG-2004 equation for natural gases.</summary>
    Gerg2004,

    /// <summary>GERG-2008 equation for natural gases.</summary>
    Gerg2008,

    /// <summary>EOS-LNG, a variant of GERG-2008 for liquefied natural gases.</summary>
    EosLng,

    /// <summary>DETAIL equation of AGA 8 for natural gases, from their composition.</summary>
    Aga8Detail,

    /// <summary>GROSS equation of AGA 8 for natural gases.</summary>
    Aga8Gross,

    /// <summary>Incompressible liquids and solutions.</summary>
    Incompressible,

    /// <summary>Water and steam according to IAPWS-IF97.</summary>
    IndustrialWater97,

    /// <summary>Water at high pressure according to Bollengier.</summary>
    BollengierWater,

    /// <summary>Soave-Redlich-Kwong cubic equation.</summary>
    SoaveRedlichKwong,

    /// <summary>Peng-Robinson cubic equation.</summary>
    PengRobinson,

    /// <summary>Volume-translated Peng-Robinson equation with UNIFAC mixing rules.</summary>
    VolumeTranslatedPengRobinson,

    /// <summary>PC-SAFT equation.</summary>
    PcSaft,

    /// <summary>Tables of another backend, interpolated with Taylor series.</summary>
    TaylorSeriesTable,

    /// <summary>Tables of another backend, interpolated with bicubic polynomials.</summary>
    BicubicTable,

    /// <summary>Tables of another backend that a <see cref="SurfaceModel"/> decomposes into products of curves.</summary>
    SurfaceTable,
}

/// <summary>The names of the backends in fluid strings, and the few rules that depend on the kind of backend.</summary>
internal static class Backends
{
    private static readonly Dictionary<string, Backend> s_byName = new(StringComparer.Ordinal)
    {
        ["HEOS"] = Backend.Helmholtz,
        ["HelmholtzEOSBackend"] = Backend.Helmholtz,
        ["HelmholtzEOSMixtureBackend"] = Backend.Helmholtz,
        ["GERG2004"] = Backend.Gerg2004,
        ["GERG2004Backend"] = Backend.Gerg2004,
        ["GERG2008"] = Backend.Gerg2008,
        ["GERG2008Backend"] = Backend.Gerg2008,
        ["EOSLNG"] = Backend.EosLng,
        ["EOSLNGBackend"] = Backend.EosLng,
        ["AGA8DETAIL"] = Backend.Aga8Detail,
        ["AGA8DetailBackend"] = Backend.Aga8Detail,
        ["AGA8GROSS"] = Backend.Aga8Gross,
        ["AGA8GrossBackend"] = Backend.Aga8Gross,
        ["INCOMP"] = Backend.Incompressible,
        ["IncompressibleBackend"] = Backend.Incompressible,
        ["IF97"] = Backend.IndustrialWater97,
        ["IF97Backend"] = Backend.IndustrialWater97,
        ["BOLLENGIER"] = Backend.BollengierWater,
        ["BollengierBackend"] = Backend.BollengierWater,
        ["SRK"] = Backend.SoaveRedlichKwong,
        ["SRKBackend"] = Backend.SoaveRedlichKwong,
        ["PR"] = Backend.PengRobinson,
        ["PengRobinsonBackend"] = Backend.PengRobinson,
        ["VTPR"] = Backend.VolumeTranslatedPengRobinson,
        ["VTPRBackend"] = Backend.VolumeTranslatedPengRobinson,
        ["PCSAFT"] = Backend.PcSaft,
        ["PCSAFTBackend"] = Backend.PcSaft,
        ["TTSE"] = Backend.TaylorSeriesTable,
        ["TTSEBackend"] = Backend.TaylorSeriesTable,
        ["BICUBIC"] = Backend.BicubicTable,
        ["BicubicBackend"] = Backend.BicubicTable,
        ["SVDSBTL"] = Backend.SurfaceTable,
        ["SVDSBTLBackend"] = Backend.SurfaceTable,
    };

    /// <summary>Backends that CoolProp knows, but that need software outside CoolProp.</summary>
    private static readonly string[] s_external = ["REFPROP", "TREND"];

    /// <exception cref="UnsupportedModelException">The backend exists in CoolProp only.</exception>
    /// <exception cref="UnknownFluidException">There is no such backend.</exception>
    public static Backend Parse(string name)
    {
        if (s_byName.TryGetValue(name, out Backend backend))
        {
            return backend;
        }

        if (s_external.Any(external => name.StartsWith(external, StringComparison.Ordinal)))
        {
            throw new UnsupportedModelException(
                $"The backend '{name}' needs external software and is not part of this library.");
        }

        throw new UnknownFluidException($"There is no backend named '{name}'. Names are case sensitive.");
    }

    /// <summary>Whether the backend interpolates in tables that it first calculates with another backend.</summary>
    public static bool IsTabular(this Backend backend) =>
        backend is Backend.TaylorSeriesTable or Backend.BicubicTable or Backend.SurfaceTable;

    /// <summary>
    /// The backend that calculates the tables if a fluid string such as "BICUBIC::Water" names none, or null if it must.
    /// </summary>
    public static Backend? DefaultTableSource(this Backend backend) =>
        backend is Backend.TaylorSeriesTable or Backend.BicubicTable ? Backend.Helmholtz : null;

    /// <summary>Whether the backend describes one fluid at a time and no mixtures.</summary>
    public static bool IsSingleFluid(this Backend backend) =>
        backend is Backend.Incompressible or Backend.IndustrialWater97 or Backend.BollengierWater
        || backend.IsTabular();
}
