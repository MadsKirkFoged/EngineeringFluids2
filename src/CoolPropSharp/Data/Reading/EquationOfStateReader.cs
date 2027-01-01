using System.Collections.Immutable;

namespace CoolPropSharp.Data.Reading;

/// <summary>Reads one entry of the list "EOS".</summary>
internal static class EquationOfStateReader
{
    public static EquationOfStateData Read(DataNode equation)
    {
        DataNode states = equation.Child("STATES");
        StatePoint reducing = FluidReader.ReadReferenceState(states.Child("reducing"));
        return new EquationOfStateData(
            equation.Text("BibTeX_EOS"),
            equation.Text("BibTeX_CP0"),
            equation.PositiveNumber("gas_constant"),
            equation.PositiveNumber("molar_mass"),
            equation.Number("acentric"),
            equation.Flag("pseudo_pure"),
            equation.Number("T_max"),
            equation.Number("p_max"),
            reducing,
            ReadColdestLiquid(states.Child("sat_min_liquid"), reducing.Temperature),
            FluidReader.ReadState(states.Child("sat_min_vapor")),
            ReadOptionalState(states, "hs_anchor"),
            ReadOptionalState(states, "pressure_max_sat"),
            ReadOptionalState(states, "temperature_max_sat"),
            HelmholtzTermReader.ReadResidualTerms(equation.Children("alphar")),
            HelmholtzTermReader.ReadIdealGasTerms(equation.Children("alpha0")),
            equation.OptionalNumber("alpha0_prefactor") ?? 1,
            ReadSuperancillary(equation.OptionalChild("SUPERANCILLARY")),
            ReadCriticalSplines(equation.OptionalChild("critical_region_splines")));
    }

    /// <summary>
    /// Reads the coldest liquid that boils. A search for a liquid starts between its temperature and the critical one.
    /// </summary>
    private static StatePoint ReadColdestLiquid(DataNode state, double reducingTemperature)
    {
        StatePoint coldest = FluidReader.ReadState(state);
        return coldest.Temperature < reducingTemperature
            ? coldest
            : throw state.Error($"\"T\" must be lower than the reducing temperature {reducingTemperature}");
    }

    private static StatePoint? ReadOptionalState(DataNode states, string name) =>
        states.OptionalChild(name) is { } state ? FluidReader.ReadState(state) : null;

    private static SuperancillaryData? ReadSuperancillary(DataNode? block)
    {
        if (block is not { } superancillary)
        {
            return null;
        }

        DataNode meta = superancillary.Child("meta");
        return new SuperancillaryData(
            ReadIntervals(superancillary, "jexpansions_p"),
            ReadIntervals(superancillary, "jexpansions_rhoL"),
            ReadIntervals(superancillary, "jexpansions_rhoV"),
            meta.Number("Tcrittrue / K"),
            meta.Number("rhocrittrue / mol/m^3"));
    }

    private static ImmutableArray<ChebyshevInterval> ReadIntervals(DataNode superancillary, string name)
    {
        ImmutableArray<ChebyshevInterval> intervals = [.. superancillary.Children(name).Select(ReadInterval)];
        if (intervals.IsEmpty)
        {
            throw superancillary.Error($"\"{name}\" is an empty list");
        }

        return intervals.Zip(intervals.Skip(1)).All(pair => pair.First.Maximum == pair.Second.Minimum)
            ? intervals
            : throw superancillary.Error($"each interval of \"{name}\" must start where the one before ends");
    }

    private static ChebyshevInterval ReadInterval(DataNode interval)
    {
        var data = new ChebyshevInterval(interval.Number("xmin"), interval.Number("xmax"), interval.Numbers("coef"));
        return data.Minimum < data.Maximum && !data.Coefficients.IsEmpty
            ? data
            : throw interval.Error("an interval needs \"xmin\" < \"xmax\" and at least one number in \"coef\"");
    }

    private static CriticalSplinesData? ReadCriticalSplines(DataNode? block)
    {
        if (block is not { } splines)
        {
            return null;
        }

        return new CriticalSplinesData(
            splines.Number("T_min"),
            splines.Number("T_max"),
            splines.Number("rhomolar_min"),
            splines.Number("rhomolar_max"),
            splines.Numbers("cL"),
            splines.Numbers("cV"));
    }
}
