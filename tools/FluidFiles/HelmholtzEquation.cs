using System.Text.Json.Nodes;

namespace FluidFiles;

/// <summary>
/// The residual Helmholtz energy A/(RT) of a fluid file with 31 digits, for the kinds of terms that the added fluids have.
/// </summary>
internal sealed class HelmholtzEquation
{
    private readonly Term[] _terms;

    /// <param name="equation">An entry of the list "EOS".</param>
    public HelmholtzEquation(JsonNode equation)
    {
        JsonNode reducing = equation["STATES"]!["reducing"]!;
        ReducingTemperature = (double)reducing["T"]!;
        ReducingDensity = (double)reducing["rhomolar"]!;
        GasConstant = (double)equation["gas_constant"]!;
        _terms = [.. equation["alphar"]!.AsArray().SelectMany(block => ReadBlock(block!))];
    }

    /// <summary>In K.</summary>
    public double ReducingTemperature { get; }

    /// <summary>In mol/m³.</summary>
    public double ReducingDensity { get; }

    /// <summary>In J/(mol·K).</summary>
    public double GasConstant { get; }

    /// <summary>Prepares the equation for one temperature in K.</summary>
    public Isotherm At(DoubleDouble temperature) => new(this, temperature);

    private static IEnumerable<Term> ReadBlock(JsonNode block)
    {
        string type = (string)block["type"]!;
        int count = block["n"]!.AsArray().Count;
        double Value(string name, int i) => (double)block[name]![i]!;
        return Enumerable.Range(0, count).Select(i => type switch
        {
            "ResidualHelmholtzPower" => new Term(
                Value("n", i), Value("t", i), Value("d", i), Value("l", i), Value("l", i) == 0 ? 0 : 1),
            "ResidualHelmholtzExponential" => new Term(
                Value("n", i), Value("t", i), Value("d", i), Value("l", i), Value("g", i)),
            "ResidualHelmholtzGaussian" => new Term(Value("n", i), Value("t", i), Value("d", i))
            {
                Eta = Value("eta", i),
                Epsilon = Value("epsilon", i),
                Beta = Value("beta", i),
                Gamma = Value("gamma", i),
            },
            _ => throw new NotSupportedException($"This tool does not know terms of the type {type}."),
        });
    }

    /// <summary>n·tau^t·delta^d·exp(-g·delta^l - eta·(delta - epsilon)² - beta·(tau - gamma)²).</summary>
    private sealed record Term(double N, double T, double D, double L = 0, double G = 0)
    {
        public double Eta { get; init; }

        public double Epsilon { get; init; }

        public double Beta { get; init; }

        public double Gamma { get; init; }
    }

    /// <summary>The equation at one temperature.</summary>
    internal sealed class Isotherm
    {
        private readonly HelmholtzEquation _equation;
        private readonly DoubleDouble[] _factors;

        public Isotherm(HelmholtzEquation equation, DoubleDouble temperature)
        {
            _equation = equation;
            Temperature = temperature;
            DoubleDouble tau = equation.ReducingTemperature / temperature;
            DoubleDouble logTau = DoubleDouble.Log(tau);
            _factors = [.. equation._terms.Select(term =>
            {
                DoubleDouble distance = tau - term.Gamma;
                return term.N * DoubleDouble.Exp(term.T * logTau - term.Beta * (distance * distance));
            })];
        }

        /// <summary>In K.</summary>
        public DoubleDouble Temperature { get; }

        /// <summary>Returns the residual energy and its logarithmic derivatives.</summary>
        /// <param name="delta">Density divided by the reducing density.</param>
        public ResidualEnergy EnergyAt(DoubleDouble delta)
        {
            DoubleDouble logDelta = DoubleDouble.Log(delta);
            DoubleDouble value = 0;
            DoubleDouble first = 0;
            DoubleDouble second = 0;
            DoubleDouble third = 0;
            for (int i = 0; i < _factors.Length; i++)
            {
                Term term = _equation._terms[i];
                DoubleDouble power = term.G == 0 ? 0 : term.G * DoubleDouble.Exp(term.L * logDelta);
                DoubleDouble distance = delta - term.Epsilon;
                DoubleDouble energy = _factors[i]
                    * DoubleDouble.Exp(term.D * logDelta - power - term.Eta * (distance * distance));

                // u is the logarithmic derivative of the term; u1 and u2 are those of u, not divided by u.
                DoubleDouble u = term.D - term.L * power - 2 * term.Eta * delta * distance;
                DoubleDouble u1 = -(term.L * term.L * power) - 2 * term.Eta * delta * (2 * delta - term.Epsilon);
                DoubleDouble u2 = -(term.L * term.L * term.L * power) - 2 * term.Eta * delta * (4 * delta - term.Epsilon);
                value += energy;
                first += energy * u;
                second += energy * (u * u + u1);
                third += energy * (u * u * u + 3 * u * u1 + u2);
            }

            return new ResidualEnergy(value, first, second, third);
        }

        /// <summary>Returns the pressure in Pa.</summary>
        /// <param name="delta">Density divided by the reducing density.</param>
        public DoubleDouble PressureAt(DoubleDouble delta) =>
            delta * (1 + EnergyAt(delta).First) * _equation.ReducingDensity * _equation.GasConstant * Temperature;
    }
}

/// <summary>
/// The residual energy A/(RT) and the results of applying the operator delta·d/d(delta) to it once, twice and three times.
/// </summary>
internal readonly record struct ResidualEnergy(DoubleDouble Value, DoubleDouble First, DoubleDouble Second, DoubleDouble Third)
{
    /// <summary>The derivative of pressure with respect to molar density, divided by RT. It is zero at the critical point.</summary>
    public DoubleDouble PressureSlope => 1 + First + Second;

    /// <summary>The logarithmic derivative of <see cref="PressureSlope"/>. It is zero at the critical point too.</summary>
    public DoubleDouble PressureCurvature => Second + Third;
}
