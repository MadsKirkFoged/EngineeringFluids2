using CoolPropSharp.Data;
using CoolPropSharp.Dielectric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Dielectric;

[TestClass]
public sealed class DielectricConstantTests
{
    private const Property T = Property.Temperature;
    private const Property D = Property.MolarDensity;

    /// <summary>Table 4 of IAPWS R8-97, with the density in mol/dm³. Two of the states are metastable.</summary>
    [TestMethod]
    [DataRow(240, 54.33701, 104.34982)]
    [DataRow(300, 55.31735, 77.74735)]
    [DataRow(300, 55.56148, 78.11269)]
    [DataRow(300, 68.69265, 103.69632)]
    [DataRow(650, 2.24692, 1.26715)]
    [DataRow(650, 40.31090, 17.71733)]
    [DataRow(650, 52.58636, 26.62132)]
    [DataRow(870, 1.45275, 1.12721)]
    [DataRow(870, 20.98927, 4.98281)]
    [DataRow(870, 45.01376, 15.09746)]
    public void Water_has_the_published_values(double temperature, double density, double expected)
    {
        IDielectricEquation water = DielectricEquations.Find(FluidLibrary.Shipped.Find("Water"))!;

        // The densities are rounded to five decimals, which changes the result by up to two units of its last decimal.
        Assert.AreEqual(expected, water.At(temperature, density * 1000), 2e-5);
    }

    /// <summary>The same table, with the density from the equation of state.</summary>
    [TestMethod]
    [DataRow(0.101325, 300, 77.74735)]
    [DataRow(10, 300, 78.11269)]
    [DataRow(10, 650, 1.26715)]
    [DataRow(100, 650, 17.71733)]
    [DataRow(500, 650, 26.62132)]
    [DataRow(10, 870, 1.12721)]
    [DataRow(100, 870, 4.98281)]
    [DataRow(500, 870, 15.09746)]
    public void Water_has_the_published_values_at_a_pressure(double megapascals, double temperature, double expected) =>
        Assert.AreEqual(
            expected, CoolProp.PropsSI("dielectric_constant", "T", temperature, "P", megapascals * 1e6, "Water"), 0.6e-5);

    /// <summary>
    /// The publication has no values for a check. These were calculated apart from the library from the printed equations and table II.
    /// </summary>
    [TestMethod]
    [DataRow("Methane", 120, 25000, 1.5891691479328964)]
    [DataRow("n-Propane", 300, 11000, 1.6428943607396773)]
    [DataRow("Methane[0.8419]&n-Propane[0.1581]", 297, 3000, 1.0745845124151407)]
    public void Nonpolar_fluids_follow_the_printed_equations(string fluid, double temperature, double density, double expected) =>
        Assert.AreEqual(
            expected, Fluid.Load(fluid).StateAt(T, temperature, D, density, Phase.Liquid)[Property.DielectricConstant], 1e-13);

    /// <summary>
    /// The term with 1/T is not fitted. It follows from the dipole moment in debye that the authors state: N_A·mu²/(9·eps0·k).
    /// </summary>
    [TestMethod]
    [DataRow("n-Propane", 0.084)]
    [DataRow("n-Butane", 0.05)]
    [DataRow("IsoButane", 0.132)]
    [DataRow("n-Pentane", 0.07)]
    [DataRow("Isopentane", 0.11)]
    [DataRow("n-Decane", 0.07)]
    public void The_dipole_term_belongs_to_the_dipole_moment(string fluid, double debye)
    {
        const double CoulombMetrePerDebye = 3.335641e-30;
        const double VacuumPermittivity = 8.8541878e-12;
        double moment = debye * CoulombMetrePerDebye;
        double expected = 6.02214076e23 * moment * moment / (9 * VacuumPermittivity * 1.380649e-23) * 1e6;

        string file = DataArchive.ReadText("dielectric/nonpolar-fluids.json");
        string line = file.Split('\n').Single(text => text.Contains($"\"{fluid}\"", StringComparison.Ordinal));
        string printed = line.Split("\"a_mu\": ")[1].Split(',')[0];

        Assert.AreEqual(expected, double.Parse(printed, System.Globalization.CultureInfo.InvariantCulture), 2e-3 * expected);
    }

    [TestMethod]
    [DataRow("Methane", 150)]
    [DataRow("Water", 400)]
    [DataRow("GERG2008::Methane[0.9]&Ethane[0.1]", 180)]
    [DataRow("Methane[0.7]&n-Butane[0.3]", 250)]
    public void Liquid_and_vapour_have_their_own_values(string fluid, double temperature)
    {
        FluidModel model = Fluid.Load(fluid);
        double At(double quality) =>
            model.StateAt(T, temperature, Property.MolarQuality, quality)[Property.DielectricConstant];

        Assert.IsTrue(At(1) > 1);
        Assert.IsTrue(At(0) > 1.05 * At(1), $"{At(0)} {At(1)}");
        Assert.ThrowsException<PropertyNotAvailableException>(() => At(0.5));
    }

    [TestMethod]
    public void The_phases_of_a_boiling_mixture_have_their_own_composition()
    {
        var model = (MixtureModel)Fluid.Load("Methane[0.7]&n-Butane[0.3]");
        MixtureState boiling = model.StateAt(T, 250, Property.MolarQuality, 0.5);
        MixtureState liquid = boiling.Liquid!;

        double again = model.WithComposition(liquid.Model.Composition)
            .StateAt(T, 250, D, liquid.MolarDensity, Phase.Liquid)[Property.DielectricConstant];

        Assert.AreEqual(again, liquid[Property.DielectricConstant], 1e-12);
        Assert.IsTrue(boiling.Vapour![Property.DielectricConstant] < again);
    }

    [TestMethod]
    [DataRow("Nitrogen", "Nitrogen[1]&Water[0]")]
    [DataRow("Water", "Nitrogen[0]&Water[1]")]
    public void A_mixture_of_one_fluid_is_that_fluid(string pure, string mixture)
    {
        double expected = Fluid.Load(pure).StateAt(T, 420, D, 2000, Phase.Gas)[Property.DielectricConstant];

        Assert.AreEqual(
            expected, Fluid.Load(mixture).StateAt(T, 420, D, 2000, Phase.Gas)[Property.DielectricConstant], 1e-14);
    }

    [TestMethod]
    [DataRow("R134a")]
    [DataRow("HeavyWater")]
    [DataRow("Nitrogen[0.9]&Water[0.1]")]
    [DataRow("Methane[0.9]&HydrogenSulfide[0.1]")]
    [DataRow("SRK::Methane")]
    [DataRow("PCSAFT::METHANE")]
    [DataRow("IF97::Water")]
    [DataRow("INCOMP::Water")]
    public void A_fluid_without_an_equation_is_refused(string fluid)
    {
        FluidModel model = Fluid.Load(fluid);
        FluidState state = model.StateAt(T, 450, Property.Pressure, 2e6);

        Assert.ThrowsException<PropertyNotAvailableException>(() => state[Property.DielectricConstant]);
    }

    [TestMethod]
    public void Steam_that_is_hotter_than_the_equation_is_refused() =>
        Assert.ThrowsException<OutOfRangeException>(
            () => Fluid.Load("Water").StateAt(T, 1201, Property.Pressure, 1e6)[Property.DielectricConstant]);

    /// <summary>
    /// An extrapolated equation can say that a denser fluid is polarized less, which is impossible.
    /// </summary>
    [TestMethod]
    public void A_density_far_above_the_measurements_is_refused()
    {
        IDielectricEquation decane = DielectricEquations.Find(FluidLibrary.Shipped.Find("n-Decane"))!;

        Assert.ThrowsException<OutOfRangeException>(() => decane.At(500, 20000));
    }

    /// <summary>
    /// If the other phase is only there by a rounding error, the state is the saturated phase, as for the viscosity. Density with
    /// enthalpy or entropy leads to such states.
    /// </summary>
    [TestMethod]
    [DataRow("Methane")]
    [DataRow("Water")]
    public void A_saturated_phase_is_recognised_from_every_pair_of_inputs(string fluid)
    {
        FluidModel model = Fluid.Load(fluid);
        double lowest = model.Constant(Property.TriplePointTemperature);
        double critical = model.Constant(Property.CriticalTemperature);
        for (int i = 1; i < 60; i++)
        {
            double temperature = lowest + (critical - lowest) * i / 61;
            FluidState liquid = model.StateAt(T, temperature, Property.MolarQuality, 0);
            foreach (Property energy in new[] { Property.MolarEnthalpy, Property.MolarEntropy })
            {
                FluidState again = model.StateAt(D, liquid.MolarDensity, energy, liquid[energy]);

                Assert.AreEqual(liquid[Property.DielectricConstant], again[Property.DielectricConstant], 1e-6, $"{temperature} K");
            }
        }
    }

    /// <summary>
    /// Liquid helium at 4.2 K has a dielectric constant of 1.0493 (Donnelly and Barenghi, 1998), but the equation extrapolates to
    /// 1.057. Helium in a cold gas is still allowed.
    /// </summary>
    [TestMethod]
    [DataRow("Helium", 4.2)]
    [DataRow("Helium", 49.9)]
    [DataRow("Helium[0.5]&Neon[0.5]", 45)]
    public void Helium_is_refused_where_its_equation_is_wrong(string fluid, double temperature)
    {
        FluidModel model = Fluid.Load(fluid);
        double At(double kelvin) => model.StateAt(T, kelvin, D, 100, Phase.Gas)[Property.DielectricConstant];

        Assert.ThrowsException<OutOfRangeException>(() => At(temperature));
        Assert.IsTrue(At(50) > 1);
    }
}
