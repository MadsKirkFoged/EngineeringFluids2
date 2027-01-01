using CoolPropSharp;
using ReferenceComparison.Libraries;
using ReferenceComparison.Suites;

namespace ReferenceComparison.Judging;

/// <summary>A uniform phase, evaluated with the pressure and the Helmholtz energy of the original.</summary>
/// <param name="Equation">The original.</param>
/// <param name="Temperature">In K.</param>
/// <param name="Density">In mol/m³.</param>
/// <param name="Fractions">Mole fractions.</param>
internal sealed record PcSaftPhase(OriginalPcSaft Equation, double Temperature, double Density, double[] Fractions)
{
    /// <summary>In Pa.</summary>
    public double Pressure => Equation.PressureAt(Temperature, Density, Fractions);

    /// <summary>A_res/(n R T).</summary>
    public double Energy => Equation.EnergyAt(Temperature, Density, Fractions);

    /// <summary>U_res/(n R T), from the change of the energy with temperature.</summary>
    public double InternalEnergy
    {
        get
        {
            // Water has a limited range, and the step must not leave it.
            const double Coldest = 273.16;
            const double Hottest = 443.14;
            double step = 1e-3 * Temperature;
            if (Equation.HasWater)
            {
                step = Math.Min(step, Math.Min(Temperature - Coldest, Hottest - Temperature) / 2);
            }

            // At this temperature the permittivity of water, which matters to ions, changes from one formula to another.
            const double JumpOfPermittivity = 368.15;
            if (Equation.HasWater && Equation.Components.Any(component => component.Charge != 0))
            {
                step = Math.Min(step, 0.49 * Math.Abs(Temperature - JumpOfPermittivity));
            }

            double At(double t) => Equation.EnergyAt(t, Density, Fractions);
            double slope = (8 * (At(Temperature + step) - At(Temperature - step))
                - (At(Temperature + 2 * step) - At(Temperature - 2 * step))) / (12 * step);
            return -Temperature * slope;
        }
    }

    /// <summary>Whether the molecules fill more than 13 % of the space, as at a typical critical point.</summary>
    public bool IsDense => PackedShare > 0.13;

    /// <summary>The part of the space that the molecules fill.</summary>
    public double PackedShare =>
        PcSaftSuite.PackedShare(Equation.Components, Fractions, Density, Temperature);

    /// <summary>
    /// The part of the ideal Helmholtz energy that depends on density and composition: sum of x ln(x rho).
    /// </summary>
    public double MixingEnergy => Fractions.Where(x => x > 0).Sum(x => x * Math.Log(x * Density));

    /// <summary>ln(f/(R T)) of a component, from the change of the energy with its amount.</summary>
    public double LogFugacityOf(int component) => Math.Log(Fractions[component] * Density) + EnergyPerAmountOf(component);

    /// <summary>The fugacity divided by mole fraction and pressure.</summary>
    public double FugacityCoefficientOf(int component) =>
        Math.Exp(EnergyPerAmountOf(component)) * Density * PcSaftJudge.GasConstant * Temperature / Pressure;

    /// <summary>
    /// Whether this phase is another one than the imposed one: a gas can be reached by compressing a thin gas, and a
    /// liquid by expanding a dense liquid. On the way the pressure never falls when the density rises, or else the
    /// phase is unstable there.
    /// </summary>
    public bool IsBeyondUnstableRegion(string imposedPhase)
    {
        const int Steps = 400;
        const double Growth = 1.02;
        const double HighestPressure = 1e9;
        IEnumerable<double> densities = imposedPhase == "gas"
            ? Enumerable.Range(1, Steps).Select(i => Density * i / Steps)
            : Enumerable.Range(0, 3 * Steps).Select(i => Density * Math.Pow(Growth, i));
        double[] pressures = [.. densities
            .Select(density => (this with { Density = density }).Pressure)
            .TakeWhile(pressure => pressure < HighestPressure)];
        return pressures.Zip(pressures.Skip(1), (thin, dense) => dense < thin).Any(falls => falls);
    }

    /// <summary>
    /// The derivative of n A_res/(n R T) with the amount of a component, at constant volume. Only additions are used,
    /// so a component may be absent.
    /// </summary>
    private double EnergyPerAmountOf(int component)
    {
        // Rounding errors require a large step. But hydrogen bonds change quickly when the first molecules are added,
        // and that requires a small one. The best step is where the result changes least with it.
        double[] steps = [1e-3, 3e-4, 1e-4, 3e-5, 1e-5, 1e-6, 1e-7];
        double[] results = [.. steps.Select(step => EnergyPerAmountOf(component, step))];
        int best = Enumerable.Range(1, steps.Length - 1).MinBy(i => Math.Abs(results[i] - results[i - 1]));
        return results[best];
    }

    private double EnergyPerAmountOf(int component, double step)
    {
        double At(int steps)
        {
            double[] amounts = [.. Fractions];
            amounts[component] += steps * step;
            double sum = amounts.Sum();
            return sum * Equation.EnergyAt(Temperature, Density * sum, [.. amounts.Select(n => n / sum)]);
        }

        // Exact for polynomials of degree 6.
        double sum = -147 * At(0) + 360 * At(1) - 450 * At(2) + 400 * At(3) - 225 * At(4) + 72 * At(5) - 10 * At(6);
        return sum / (60 * step);
    }
}

/// <summary>A state: one phase, or liquid and vapour with their shares.</summary>
/// <param name="Fractions">Mole fractions of everything together.</param>
/// <param name="Masses">Molar masses of the components in kg/mol.</param>
/// <param name="Parts">The phases; the shares add up to 1. The liquid comes first.</param>
internal sealed record PcSaftPhases(double[] Fractions, double[] Masses, (double Share, PcSaftPhase Phase)[] Parts)
{
    private const double SmallestRatioOfDensities = 1 + 1e-4;

    public bool IsMixture => Parts.Length == 2;

    public double Quality => IsMixture ? Parts[1].Share : -1;

    public double Temperature => Parts[0].Phase.Temperature;

    /// <summary>In mol/m³.</summary>
    public double Density => 1 / Parts.Sum(part => part.Share / part.Phase.Density);

    /// <summary>In Pa. The pressure of the vapour is the exact one, because a liquid is hard to compress.</summary>
    public double Pressure => Parts[^1].Phase.Pressure;

    private bool AreDifferent => Parts[0].Phase.Density / Parts[1].Phase.Density is > SmallestRatioOfDensities
        or < 1 / SmallestRatioOfDensities;

    /// <summary>The largest difference between liquid and vapour in fugacity and pressure, relative.</summary>
    private double ErrorOfEquilibrium
    {
        get
        {
            (PcSaftPhase liquid, PcSaftPhase vapour) = (Parts[0].Phase, Parts[1].Phase);
            double error = Math.Abs(liquid.Pressure - vapour.Pressure) / PressureScale(liquid);
            for (int i = 0; i < Fractions.Length; i++)
            {
                // Ions stay in the liquid.
                if (Fractions[i] > 0 && vapour.Fractions[i] > 0)
                {
                    error = Math.Max(error, Math.Abs(liquid.LogFugacityOf(i) - vapour.LogFugacityOf(i)));
                }
            }

            return error;
        }
    }

    /// <summary>The largest amount of a component that got lost or was added.</summary>
    private double ErrorOfBalance => Fractions.Select((x, i) =>
        Math.Abs(x - Parts.Sum(part => part.Share * part.Phase.Fractions[i]))).Max();

    /// <summary>The state that our library finds, or null when it refuses.</summary>
    public static PcSaftPhases? OfOurs(Question question)
    {
        PcSaftModel model = PcSaftJudge.ModelOf(question.Fluid);
        if (PcSaftJudge.StateOf(model, question.Inputs) is not { } state)
        {
            return null;
        }

        OriginalPcSaft equation = OriginalPcSaft.For(question.Fluid);
        PcSaftPhase PhaseOf(MixtureState part) =>
            new(equation, part.Temperature, part.MolarDensity, [.. part.Model.Composition]);
        double quality = state.VapourQuality ?? 0;
        return new PcSaftPhases(
            [.. model.Composition],
            [.. model.Parameters.Select(component => component.MolarMass)],
            state is { Liquid: { } liquid, Vapour: { } vapour }
                ? [(1 - quality, PhaseOf(liquid)), (quality, PhaseOf(vapour))]
                : [(1, PhaseOf(state))]);
    }

    /// <summary>How far the state is from an equilibrium with the given inputs, as a relative error.</summary>
    public double ErrorAt(Inputs inputs) => new[]
    {
        IsMixture ? ErrorOfEquilibrium : 0,
        IsMixture && !AreDifferent ? double.PositiveInfinity : 0,
        ErrorOfBalance,
        ErrorOfInput(inputs.Name1, inputs.Value1),
        ErrorOfInput(inputs.Name2, inputs.Value2),
    }.Max();

    /// <summary>
    /// The energy that is lowest for the stable state, divided by R T: Gibbs energy at a known pressure, otherwise
    /// Helmholtz energy. Contributions that depend on the temperature only are left out.
    /// </summary>
    public double PotentialAt(Inputs inputs)
    {
        double helmholtz = Parts.Sum(part => part.Share * (part.Phase.Energy + part.Phase.MixingEnergy));
        return inputs.Has("P")
            ? helmholtz + inputs.ValueOf("P") / (Density * PcSaftJudge.GasConstant * Temperature)
            : helmholtz;
    }

    /// <summary>An output, calculated from the Helmholtz energy of the original for each phase.</summary>
    public double ValueOf(string output)
    {
        double thermal = PcSaftJudge.GasConstant * Temperature;
        double compressibility = Pressure / (Density * thermal);
        return output switch
        {
            "T" => Temperature,
            "P" => Pressure,
            "Dmolar" => Density,
            "Dmass" => Density * Fractions.Zip(Masses, (x, mass) => x * mass).Sum(),
            "Q" => Quality,
            "Z" => compressibility,
            "alphar" => ResidualEnergy(),
            "Hmolar_residual" => thermal * (InternalEnergy() + compressibility - 1),
            "Smolar_residual" => PcSaftJudge.GasConstant * (InternalEnergy() - ResidualEnergy()),
            "Gmolar_residual" => thermal * (ResidualEnergy() + compressibility - 1),
            _ => Parts[0].Phase.FugacityCoefficientOf(PcSaftJudge.IndexIn(output)),
        };
    }

    /// <summary>
    /// The pressure of a liquid is a small difference between large numbers of the size rho R T, which limits its
    /// accuracy.
    /// </summary>
    public static double PressureScale(PcSaftPhase phase)
    {
        const double RoundingPerTolerance = 1e-4;
        return Math.Abs(phase.Pressure)
            + RoundingPerTolerance * phase.Density * PcSaftJudge.GasConstant * phase.Temperature;
    }

    private double InternalEnergy() => Parts.Sum(part => part.Share * part.Phase.InternalEnergy);

    /// <summary>
    /// The difference of A/(n R T) from that of the ideal gas with the temperature, density and composition of both
    /// phases together.
    /// </summary>
    private double ResidualEnergy()
    {
        double ofIdealGas = Fractions.Where(x => x > 0).Sum(x => x * Math.Log(x * Density));
        return Parts.Sum(part => part.Share * (part.Phase.Energy + part.Phase.MixingEnergy)) - ofIdealGas;
    }

    private double ErrorOfInput(string name, double given) => name switch
    {
        "P" => Math.Abs(Parts[^1].Phase.Pressure - given) / PressureScale(Parts[^1].Phase),
        "Q" => Math.Abs(Quality - given),
        "Qmass" => Math.Abs(Quality * MassOf(Parts[^1].Phase.Fractions) / MassOf(Fractions) - given),
        _ => Math.Abs(ValueOf(name) / given - 1),
    };

    private double MassOf(double[] fractions) => fractions.Zip(Masses, (x, mass) => x * mass).Sum();
}
