using System.Collections.Immutable;
using CoolPropSharp.Data.Reading;
using CoolPropSharp.Incompressible.Fits;
using CoolPropSharp.Numerics;

namespace CoolPropSharp.Incompressible;

/// <summary>Reads a file of <c>data/incompressible</c>, and reports mistakes in the files of users.</summary>
internal static class LiquidReader
{
    /// <summary>These have a meaning in fluid strings such as "INCOMP::MEG[0.3]".</summary>
    private const string ReservedCharacters = ",|[]:&";

    public static LiquidData Read(DataNode file)
    {
        var liquid = new LiquidData
        {
            Name = file.Text("name"),
            Description = file.Text("description"),
            Reference = file.Text("reference"),
            Basis = ReadBasis(file),
            MinimumFraction = file.OptionalNumber("xmin") ?? 0,
            MaximumFraction = file.OptionalNumber("xmax") ?? 1,
            MinimumTemperature = file.Number("Tmin"),
            MaximumTemperature = file.Number("Tmax"),
            VapourPressureStart = file.OptionalNumber("TminPsat") ?? 0,
            PolynomialDensity = ReadPolynomial(file, "density"),
            ChebyshevDensity = ReadChebyshev(file, "density_cheb"),
            PolynomialHeatCapacity = ReadPolynomial(file, "specific_heat"),
            ChebyshevHeatCapacity = ReadChebyshev(file, "specific_heat_cheb"),
            Viscosity = ReadFit(file, "viscosity"),
            ThermalConductivity = ReadFit(file, "conductivity"),
            VapourPressure = ReadFit(file, "saturation_pressure"),
            FreezingTemperature = ReadFreezingCurve(file),
        };
        ThrowIfInconsistent(file, liquid);
        return liquid;
    }

    private static CompositionBasis? ReadBasis(DataNode file) => file.OptionalText("xid") switch
    {
        null or "pure" => null,
        "mass" => CompositionBasis.Mass,
        "volume" => CompositionBasis.Volume,
        "mole" => CompositionBasis.Mole,
        var other => throw file.Error(
            $"\"xid\" must be \"pure\", \"mass\", \"volume\" or \"mole\", but is \"{other}\""),
    };

    /// <summary>Returns the object that describes a property, or null when the liquid has no such fit.</summary>
    private static DataNode? FindFit(DataNode file, string property) =>
        file.OptionalChild(property) is { } fit && fit.Text("type") != "notdefined" ? fit : null;

    private static Fit? ReadFit(DataNode file, string property)
    {
        if (FindFit(file, property) is not { } fit)
        {
            return null;
        }

        return fit.Text("type") switch
        {
            "polynomial" => CreatePolynomial(file, fit),
            "exppolynomial" => new ExponentialOfPolynomialFit(CreatePolynomial(file, fit)),
            "exponential" when ReadThreeNumbers(fit) is var (a, b, c) => new ExponentialFit(a, b, c),
            "logexponential" when ReadThreeNumbers(fit) is var (a, b, c) => new LogarithmicExponentialFit(a, b, c),
            _ => throw UnknownType(fit),
        };
    }

    private static PolynomialFit? ReadPolynomial(DataNode file, string property) => FindFit(file, property) switch
    {
        null => null,
        { } fit when fit.Text("type") == "polynomial" => CreatePolynomial(file, fit),
        { } fit => throw UnknownType(fit),
    };

    private static ChebyshevFit? ReadChebyshev(DataNode file, string property)
    {
        if (FindFit(file, property) is not { } fit)
        {
            return null;
        }

        if (fit.Text("type") != "chebyshev")
        {
            throw UnknownType(fit);
        }

        return fit.Numbers("Trange") is [var lowest, var highest] && 0 < lowest && lowest < highest
            ? new ChebyshevFit(ReadTable(file, fit, fit.OptionalNumber("xbase") ?? 0), lowest, highest)
            : throw fit.Error("\"Trange\" must be two positive, rising temperatures");
    }

    /// <summary>
    /// The format allows a freezing temperature that also depends on pressure, but no liquid makes use of that. So the
    /// curve is a function of the composition alone.
    /// </summary>
    private static Func<double, double>? ReadFreezingCurve(DataNode file)
    {
        if (FindFit(file, "T_freeze") is not { } fit)
        {
            return null;
        }

        double baseFraction = file.OptionalNumber("xbase") ?? 0;
        switch (fit.Text("type"))
        {
            case "polynomial":
                CoefficientTable polynomial = ReadSingleRow(file, fit, baseFraction);
                return fraction => polynomial.AtFraction(fraction)[0];

            case "exppolynomial":
                CoefficientTable exponent = ReadSingleRow(file, fit, baseFraction);
                return fraction => Math.Exp(exponent.AtFraction(fraction)[0]);

            // The first number is the base fraction, the others are the coefficients. The original evaluates them at
            // the pressure instead of the fraction: see 07-A10.1 in docs/DIFFERENCES.md.
            case "polyoffset" when fit.Numbers("coeffs") is [var offset, .. var coefficients]:
                ThrowIfPureDepends(file, fit, coefficients.Length);
                return fraction => Polynomial.At(fraction - offset, coefficients.AsSpan());

            default:
                throw UnknownType(fit);
        }
    }

    private static PolynomialFit CreatePolynomial(DataNode file, DataNode fit) => new(
        ReadTable(file, fit, file.OptionalNumber("xbase") ?? 0), file.OptionalNumber("Tbase") ?? 0);

    private static CoefficientTable ReadSingleRow(DataNode file, DataNode fit, double baseFraction)
    {
        CoefficientTable table = ReadTable(file, fit, baseFraction);
        return table.Rows.Length == 1
            ? table
            : throw fit.Error("a freezing temperature that depends on pressure (more than one row) is not supported");
    }

    private static CoefficientTable ReadTable(DataNode file, DataNode fit, double baseFraction)
    {
        ImmutableArray<ImmutableArray<double>> rows = fit.Table("coeffs");
        if (rows.IsEmpty || rows[0].Length == 0 || rows.Any(row => row.Length != rows[0].Length))
        {
            throw fit.Error("\"coeffs\" must be rows of equal length");
        }

        ThrowIfPureDepends(file, fit, rows[0].Length);
        return new CoefficientTable(rows, baseFraction);
    }

    /// <param name="file">The liquid.</param>
    /// <param name="fit">One of its properties.</param>
    /// <param name="columnCount">The number of coefficients that describe the composition.</param>
    private static void ThrowIfPureDepends(DataNode file, DataNode fit, int columnCount)
    {
        if (columnCount > 1 && ReadBasis(file) is null)
        {
            throw fit.Error("the fit depends on the composition, although the liquid is called pure");
        }
    }

    private static (double A, double B, double C) ReadThreeNumbers(DataNode fit) =>
        fit.Numbers("coeffs") is [var a, var b, var c]
            ? (a, b, c)
            : throw fit.Error("\"coeffs\" must be three numbers");

    private static InvalidFluidDataException UnknownType(DataNode fit) =>
        fit.Error($"a fit of the type \"{fit.Text("type")}\" cannot be used for this property");

    private static void ThrowIfInconsistent(DataNode file, LiquidData liquid)
    {
        if (liquid.Name.Length == 0 || liquid.Name.Any(ReservedCharacters.Contains))
        {
            throw file.Error(
                $"the name \"{liquid.Name}\" must not be empty or contain any of the characters {ReservedCharacters}");
        }

        if (!(0 < liquid.MinimumTemperature && liquid.MinimumTemperature < liquid.MaximumTemperature))
        {
            throw file.Error("\"Tmin\" must be positive and lower than \"Tmax\"");
        }

        if (!(0 <= liquid.MinimumFraction && liquid.MinimumFraction <= liquid.MaximumFraction
            && liquid.MaximumFraction <= 1))
        {
            throw file.Error("\"xmin\" and \"xmax\" must be rising numbers between 0 and 1");
        }

        ThrowIfInconsistent(file, liquid, "density", liquid.PolynomialDensity, liquid.ChebyshevDensity);
        ThrowIfInconsistent(file, liquid, "specific_heat", liquid.PolynomialHeatCapacity, liquid.ChebyshevHeatCapacity);
    }

    private static void ThrowIfInconsistent(
        DataNode file, LiquidData liquid, string property, PolynomialFit? polynomial, ChebyshevFit? chebyshev)
    {
        ICaloricFit[] fits = [.. new ICaloricFit?[] { polynomial, chebyshev }.OfType<ICaloricFit>()];
        if (fits.Length == 0)
        {
            throw file.Error($"\"{property}\" is missing");
        }

        double accepted = 1e-6 * Math.Max(1, liquid.MaximumTemperature - liquid.MinimumTemperature);
        if (chebyshev is not null
            && (chebyshev.Lowest > liquid.MinimumTemperature + accepted
                || chebyshev.Highest < liquid.MaximumTemperature - accepted))
        {
            throw file.Error($"the fit \"{property}_cheb\" does not cover the range from \"Tmin\" to \"Tmax\"");
        }

        foreach (ICaloricFit fit in fits)
        {
            ThrowIfNotPositive(file, liquid, property, fit);
        }
    }

    /// <summary>Checks the ends of the range of temperature, where a wrong fit goes astray first.</summary>
    /// <remarks>
    /// The fits of a solution are only refused here if they are wrong at both ends of the concentration. Without "xmax" the
    /// upper end is 1, which few solutions reach. Each concentration is checked when it is used, by
    /// <see cref="LiquidEquations.Problem"/>.
    /// </remarks>
    private static void ThrowIfNotPositive(DataNode file, LiquidData liquid, string property, ICaloricFit fit)
    {
        (double lowest, double highest) = (liquid.MinimumTemperature, liquid.MaximumTemperature);
        ChebyshevSeries atMinimum = fit.SeriesAt(liquid.MinimumFraction, lowest, highest);
        ChebyshevSeries atMaximum = fit.SeriesAt(liquid.MaximumFraction, lowest, highest);
        foreach (double temperature in new[] { lowest, highest })
        {
            if (!(atMinimum.At(temperature) > 0 || atMaximum.At(temperature) > 0))
            {
                throw file.Error($"\"{property}\" is not positive at {temperature} K");
            }
        }
    }
}
