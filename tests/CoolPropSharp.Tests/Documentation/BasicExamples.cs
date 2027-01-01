using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Documentation;

/// <summary>Examples of README.md and of the first chapters of the guide: states of pure fluids.</summary>
[TestClass]
public class BasicExamples
{
    [TestMethod]
    public void ReadmeExample()
    {
        #region ReadmeExample
        FluidModel propane = Fluid.Load("Propane");

        // Saturated vapour at 0 °C. All units are SI: K, Pa, J, kg, mol.
        FluidState vapour = propane.StateAt(Property.Temperature, 273.15, Property.MolarQuality, 1);
        Console.WriteLine(vapour.Pressure); // 474457.54 Pa
        Console.WriteLine(vapour.MassDensity); // 10.35 kg/m3
        Console.WriteLine(vapour.MassEnthalpy); // 574866 J/kg

        // The same pressure with the function that you may know from CoolProp.
        Console.WriteLine(CoolProp.PropsSI("P", "T", 273.15, "Q", 1, "Propane")); // 474457.54 Pa
        #endregion

        DocumentedExample.Check(
        [
            vapour.Pressure, vapour.MassDensity, vapour.MassEnthalpy,
            CoolProp.PropsSI("P", "T", 273.15, "Q", 1, "Propane"),
        ]);
    }

    [TestMethod]
    public void FirstState()
    {
        #region FirstState
        FluidModel water = Fluid.Load("Water");
        FluidState state = water.StateAt(Property.Temperature, 298.15, Property.Pressure, 101_325);

        double density = state.MassDensity; // 997.048 kg/m3
        double enthalpy = state.MassEnthalpy; // 104920 J/kg
        double viscosity = state.Viscosity; // 8.900e-4 Pa s
        double prandtl = state[Property.PrandtlNumber]; // 6.136
        Phase phase = state.Phase; // Liquid
        #endregion

        DocumentedExample.Check([density, enthalpy, viscosity, prandtl, phase]);
        Assert.AreEqual(997.047, density, 0.001, "IAPWS-95 for 25 °C and 1 atm, as in many tables of water");
    }

    [TestMethod]
    public void OneLineCalls()
    {
        #region OneLineCalls
        double density = CoolProp.PropsSI("D", "T", 298.15, "P", 101_325, "Water"); // 997.048 kg/m3
        double boiling = CoolProp.PropsSI("T", "P", 101_325, "Q", 0, "Water"); // 373.124 K
        double critical = CoolProp.Props1SI("Water", "Tcrit"); // 647.096 K
        string phase = CoolProp.PhaseSI("T", 298.15, "P", 101_325, "Water"); // liquid

        // Several properties at several states: one row for each state, one column for each property.
        double?[,] table = CoolProp.PropsSImulti(["D", "Cpmass"], "T", [280, 320], "P", [1e5, 1e5], "Water");
        double? heatCapacityAt320 = table[1, 1]; // 4180.54 J/(kg K)
        #endregion

        DocumentedExample.Check([density, boiling, critical, phase, heatCapacityAt320]);
        Assert.AreEqual(99.974, boiling - 273.15, 0.001, "normal boiling point of water in °C, IAPWS-95");
        Assert.AreEqual(647.096, critical, 1e-9, "critical temperature of water, IAPWS");
    }

    [TestMethod]
    public void AbstractStateInSharp()
    {
        #region AbstractStateInSharp
        // Python: AS = CoolProp.AbstractState("HEOS", "R134a")
        FluidModel r134a = Fluid.Load("R134a");

        // Python: AS.update(CoolProp.PT_INPUTS, 1e6, 330)
        FluidState hot = r134a.StateAt(Property.Pressure, 1e6, Property.Temperature, 330);

        // Python: AS.hmass(), AS.first_partial_deriv(CoolProp.iHmass, CoolProp.iP, CoolProp.iT)
        double enthalpy = hot.MassEnthalpy; // 438202 J/kg
        double slope = hot.PartialDerivative(Property.MassEnthalpy, Property.Pressure, Property.Temperature); // -0.01869 J/(kg Pa)

        // Python would call update again. Here you get a second state, and the first one stays as it is.
        FluidState cold = r134a.StateAt(Property.Pressure, 1e6, Property.Temperature, 280);
        double released = hot.MassEnthalpy - cold.MassEnthalpy; // 228814 J/kg
        #endregion

        DocumentedExample.Check([enthalpy, slope, released]);
    }

    [TestMethod]
    public void ListOfProperties()
    {
        #region ListOfProperties
        Property[] all = Enum.GetValues<Property>();
        int count = all.Length; // 130

        // The names for PropsSI, and what one of them means:
        IReadOnlyList<string> names = CoolProp.PropertyNames;
        PropertyDescription description = CoolProp.DescribeProperty("L");
        string meaning = description.Meaning; // Thermal conductivity
        string units = description.Units; // W/m/K
        Property inStates = description.Property; // ThermalConductivity
        #endregion

        Assert.IsTrue(names.Contains("L"));
        DocumentedExample.Check([count, meaning, units, inStates]);
    }

    [TestMethod]
    public void ConstantsOfAFluid()
    {
        #region ConstantsOfAFluid
        FluidModel r32 = Fluid.Load("R32");
        double criticalPressure = r32.Constant(Property.CriticalPressure); // 5782645 Pa
        double warming = r32.Constant(Property.GlobalWarmingPotential100); // 675
        double molarMass = r32.MolarMass; // 0.052024 kg/mol
        string? cas = r32.Description.CasNumber; // 75-10-5
        string? publication = r32.Description.References.EquationOfState; // TillnerRoth-JPCRD-1997

        // All fluids that you can load by name:
        int count = Fluid.Names.Count; // 148
        #endregion

        DocumentedExample.Check([criticalPressure, warming, molarMass, cas, publication, count]);
        Assert.AreEqual(5.782e6, criticalPressure, 1e3, "critical pressure of R32, R. Tillner-Roth and A. Yokozeki (1997)");
    }

    [TestMethod]
    public void OtherInputs()
    {
        #region OtherInputs
        FluidModel ammonia = Fluid.Load("Ammonia");

        FluidState inlet = ammonia.StateAt(Property.Pressure, 2e5, Property.Temperature, 260);

        // Compression without losses: the pressure rises and the entropy stays the same.
        FluidState outlet = ammonia.StateAt(Property.Pressure, 10e5, Property.MassEntropy, inlet.MassEntropy);
        double temperature = outlet.Temperature; // 375.75 K

        // A valve: the pressure falls and the enthalpy stays the same.
        FluidState throttled = ammonia.StateAt(Property.Pressure, 2e5, Property.MassEnthalpy, outlet.MassEnthalpy);
        double colder = throttled.Temperature; // 365.11 K
        #endregion

        DocumentedExample.Check([temperature, colder]);
    }

    [TestMethod]
    public void Saturation()
    {
        #region Saturation
        FluidModel r134a = Fluid.Load("R134a");

        FluidState liquid = r134a.StateAt(Property.Temperature, 273.15, Property.MolarQuality, 0);
        FluidState vapour = r134a.StateAt(Property.Temperature, 273.15, Property.MolarQuality, 1);

        double pressure = liquid.Pressure; // 292803 Pa
        double evaporation = vapour.MassEnthalpy - liquid.MassEnthalpy; // 198603 J/kg
        double same = liquid.MassHeatOfVaporisation; // 198603 J/kg
        double tension = liquid[Property.SurfaceTension]; // 0.01143 N/m

        // The dew point at a pressure, and a superheated vapour 5 K above it:
        double dewPoint = r134a.StateAt(Property.Pressure, 1e6, Property.MolarQuality, 1).Temperature; // 312.54 K
        FluidState superheated = r134a.StateAt(Property.Pressure, 1e6, Property.Temperature, dewPoint + 5);
        #endregion

        DocumentedExample.Check([pressure, evaporation, same, tension, dewPoint]);
        Assert.AreEqual(292.8e3, pressure, 100, "vapour pressure of R134a at 0 °C in most refrigerant tables");
        Assert.AreEqual(200e3, liquid.MassEnthalpy, 5, "reference state of the IIR");
        Assert.AreEqual(Phase.Gas, superheated.Phase);
    }

    [TestMethod]
    public void BoilingFluid()
    {
        #region BoilingFluid
        FluidModel r134a = Fluid.Load("R134a");
        FluidState evaporator = r134a.StateAt(Property.Pressure, 3e5, Property.MassEnthalpy, 250_000);

        Phase phase = evaporator.Phase; // TwoPhase
        double quality = evaporator.VapourQuality!.Value; // 0.2478 mol/mol
        double density = evaporator.MassDensity; // 57.60 kg/m3

        // What belongs to one phase comes from the saturated liquid or vapour.
        FluidState liquid = r134a.StateAt(Property.Pressure, 3e5, Property.MolarQuality, 0);
        double viscosityOfLiquid = liquid.Viscosity; // 2.642e-4 Pa s

        // A single phase has no quality.
        double? none = r134a.StateAt(Property.Pressure, 3e5, Property.Temperature, 300).VapourQuality;
        #endregion

        Assert.IsNull(none);
        DocumentedExample.Check([phase, quality, density, viscosityOfLiquid]);
    }

    [TestMethod]
    public void ImposedPhase()
    {
        #region ImposedPhase
        FluidModel water = Fluid.Load("Water");

        // Water at 105 °C and 1 atm is steam. Without bubbles it can stay liquid for some time.
        FluidState steam = water.StateAt(Property.Temperature, 378.15, Property.Pressure, 101_325);
        FluidState liquid = water.StateAt(
            Property.Temperature, 378.15, Property.Pressure, 101_325, Phase.Liquid);
        double densityOfSteam = steam.MassDensity; // 0.5891 kg/m3
        double densityOfLiquid = liquid.MassDensity; // 954.695 kg/m3

        // The same with a name:
        double same = CoolProp.PropsSI("D", "T|liquid", 378.15, "P", 101_325, "Water"); // 954.695 kg/m3
        #endregion

        DocumentedExample.Check([densityOfSteam, densityOfLiquid, same]);
    }

    [TestMethod]
    public void Derivatives()
    {
        #region Derivatives
        FluidModel air = Fluid.Load("Air");
        FluidState state = air.StateAt(Property.Temperature, 300, Property.Pressure, 101_325);

        // (dh/dT) at constant pressure is the heat capacity cp.
        double heatCapacity = state.PartialDerivative(
            Property.MassEnthalpy, Property.Temperature, Property.Pressure); // 1006.37 J/(kg K)
        double byName = CoolProp.PropsSI("d(Hmass)/d(T)|P", "T", 300, "P", 101_325, "Air"); // 1006.37 J/(kg K)

        // Slope of the vapour pressure of water at 100 °C:
        FluidState boiling = Fluid.Load("Water").StateAt(Property.Temperature, 373.15, Property.MolarQuality, 0);
        double slope = boiling.SaturationDerivative(Property.Pressure, Property.Temperature); // 3619.3 Pa/K
        #endregion

        DocumentedExample.Check([heatCapacity, byName, slope]);
        Assert.AreEqual(state.MassIsobaricHeatCapacity, heatCapacity, 1e-9 * heatCapacity);
    }
}
