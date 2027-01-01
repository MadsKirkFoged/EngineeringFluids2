using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolPropSharp.Tests.Documentation;

/// <summary>Examples of the chapters about humid air, liquids, IF97, simple equations, natural gas, tables and processes.</summary>
[TestClass]
public class OtherModelExamples
{
    [TestMethod]
    public void HumidAir()
    {
        #region HumidAir
        // Pressure first, then two other properties: here 25 °C and a relative humidity of 50 %.
        HumidAirState room = HumidAirState.At(
            101_325, HumidAirProperty.DryBulbTemperature, 298.15, HumidAirProperty.RelativeHumidity, 0.5);

        double humidityRatio = room.HumidityRatio; // 0.009926 kg/kg
        double dewPoint = room.DewPointTemperature; // 287.017 K
        double wetBulb = room.WetBulbTemperature; // 291.033 K
        double enthalpy = room.EnthalpyPerDryAir; // 50423 J/kg

        // Cooled to 10 °C, the air is saturated and water condenses.
        HumidAirState cooled = HumidAirState.At(
            101_325, HumidAirProperty.DryBulbTemperature, 283.15, HumidAirProperty.RelativeHumidity, 1);
        double condensate = room.HumidityRatio - cooled.HumidityRatio; // 0.002263 kg/kg

        // The heat that a cooling coil takes out. The water leaves it at 10 °C.
        FluidState water = Fluid.Load("Water").StateAt(Property.Temperature, 283.15, Property.Pressure, 101_325);
        double heat = room.EnthalpyPerDryAir - cooled.EnthalpyPerDryAir - condensate * water.MassEnthalpy; // 20974 J/kg

        // With the function of CoolProp. "D" is the dew point here, not the density.
        double same = CoolProp.HAPropsSI("D", "T", 298.15, "P", 101_325, "R", 0.5); // 287.017 K
        #endregion

        DocumentedExample.Check([humidityRatio, dewPoint, wetBulb, enthalpy, condensate, heat, same]);
        Assert.AreEqual(0.0099, humidityRatio, 0.0001, "psychrometric chart of ASHRAE for sea level");
        Assert.AreEqual(17.9, wetBulb - 273.15, 0.1, "the same chart");
    }

    [TestMethod]
    public void Brine()
    {
        #region Brine
        // Ethylene glycol in water, 30 % by mass.
        FluidModel brine = Fluid.Load("INCOMP::MEG[0.3]");
        FluidState cold = brine.StateAt(Property.Temperature, 268.15, Property.Pressure, 2e5);

        double density = cold.MassDensity; // 1046.31 kg/m3
        double heatCapacity = cold.MassIsobaricHeatCapacity; // 3642.6 J/(kg K)
        double viscosity = cold.Viscosity; // 5.254e-3 Pa s
        double freezing = brine.Constant(Property.FreezingTemperature); // 258.57 K

        // What the short names mean, and which concentrations are possible:
        IncompressibleLiquid glycol = IncompressibleLiquid.Find("MEG");
        string meaning = glycol.Description; // Ethylene Glycol - aq
        double highestFraction = glycol.MaximumFraction; // 0.6
        CompositionBasis? basis = glycol.Basis; // Mass
        #endregion

        DocumentedExample.Check(
            [density, heatCapacity, viscosity, freezing, meaning, highestFraction, basis]);
    }

    [TestMethod]
    public void IndustrialWater()
    {
        #region IndustrialWater
        FluidModel water = Fluid.Load("IF97::Water");
        FluidState state = water.StateAt(Property.Temperature, 300, Property.Pressure, 3e6);
        double volume = 1 / state.MassDensity; // 0.00100215168 m3/kg
        double enthalpy = state.MassEnthalpy; // 115331.273 J/kg
        #endregion

        DocumentedExample.Check([volume, enthalpy]);
        Assert.AreEqual(0.100215168e-2, volume, 1e-11, "IAPWS R7-97(2012), table 5");
        Assert.AreEqual(0.115331273e6, enthalpy, 1e-3, "the same table");
    }

    [TestMethod]
    public void SimpleEquations()
    {
        #region SimpleEquations
        // The same question for four equations: density of liquid propane in kg/m3.
        static double DensityFrom(string fluid) => Fluid.Load(fluid)
            .StateAt(Property.Temperature, 300, Property.Pressure, 2e6).MassDensity;

        double reference = DensityFrom("Propane"); // 492.62
        double soave = DensityFrom("SRK::Propane"); // 453.47
        double pengRobinson = DensityFrom("PR::Propane"); // 514.00
        double pcSaft = DensityFrom("PCSAFT::PROPANE"); // 492.80
        #endregion

        DocumentedExample.Check([reference, soave, pengRobinson, pcSaft]);
    }

    [TestMethod]
    public void NaturalGas()
    {
        #region NaturalGas
        string[] names = ["Methane", "Nitrogen", "CarbonDioxide", "Ethane"];
        var composition = new Composition(0.93, 0.02, 0.01, 0.04);
        GergModel gas = GergModel.Create(GergEdition.Gerg2008, names, composition);

        MixtureState pipeline = gas.StateAt(Property.Temperature, 288.15, Property.Pressure, 6e6);
        double density = pipeline.MassDensity; // 48.827 kg/m3
        double compressibility = pipeline[Property.CompressibilityFactor]; // 0.87823

        // DETAIL equation of AGA 8. It is only for gases, so say that this is one.
        Aga8DetailModel detail = Aga8DetailModel.Create(names, composition);
        double same = detail.StateAt(
            Property.Temperature, 288.15, Property.Pressure, 6e6, Phase.Gas).MassDensity; // 48.828 kg/m3

        // Combustion at 25 °C, volume at 0 °C and 101325 Pa.
        GasQuality quality = GasQuality.Of(gas, ReferenceConditions.Celsius25And0);
        double perKilogram = quality.MassGrossHeatingValue; // 52.018e6 J/kg
        double perCubicMetre = quality.RealGas.GrossHeatingValue; // 39.840e6 J/m3
        double wobbeIndex = quality.RealGas.GrossWobbeIndex; // 51.766e6 J/m3
        double methane = CoolProp.Props1SI("Methane", "HHVmolar"); // 890605 J/mol
        #endregion

        DocumentedExample.Check(
            [density, compressibility, same, perKilogram, perCubicMetre, wobbeIndex, methane]);
        Assert.AreEqual(890.63e3, methane, 100, "ISO 6976:1995, table 3");
    }

    [TestMethod]
    public void TransportOfABlend()
    {
        #region TransportOfABlend
        string[] names = ["R32", "R125"];
        var r410a = new Composition(0.6976, 0.3024);
        var options = new MixtureOptions { UseNewerTransportModels = true };

        MixtureModel rough = Fluid.LoadMixture(names, r410a);
        MixtureModel better = Fluid.LoadMixture(names, r410a, options);

        // Conductivity of the boiling liquid at 280 K: estimate of CoolProp, newer method, and correlation for R410A.
        double estimate = rough.StateAt(Property.Temperature, 280, Property.MolarQuality, 0).ThermalConductivity; // 0.1506 W/(m K)
        double newer = better.StateAt(Property.Temperature, 280, Property.MolarQuality, 0).ThermalConductivity; // 0.1012 W/(m K)
        double own = CoolProp.PropsSI("conductivity", "T", 280, "Q", 0, "R410A"); // 0.0993 W/(m K)
        #endregion

        DocumentedExample.Check([estimate, newer, own]);
    }

    [TestMethod]
    public void Tables()
    {
        #region Tables
        // Calculating the tables takes seconds, so do it once and keep the model. These are smaller than usual.
        var small = new SurfaceOptions { NodesAcross = 60, NodesAlong = 200 };
        SurfaceModel fast = SurfaceModel.Create(Fluid.Load("R134a"), small);

        double fromTables = fast.StateAt(Property.Pressure, 1e6, Property.MassEnthalpy, 430_000).Temperature; // 322.33 K
        double exact = CoolProp.PropsSI("T", "P", 1e6, "H", 430_000, "R134a"); // 322.33 K
        #endregion

        DocumentedExample.Check([fromTables, exact]);
    }

    [TestMethod]
    public void Exergy()
    {
        #region Exergy
        FluidModel water = Fluid.Load("Water");
        var environment = new DeadState(water.StateAt(Property.Temperature, 298.15, Property.Pressure, 101_325));

        FluidState steam = water.StateAt(Property.Temperature, 800, Property.Pressure, 10e6);
        double exergy = environment.MassFlowExergyOf(steam); // 1454661 J/kg
        #endregion

        DocumentedExample.Check([exergy]);
        FluidState dead = environment.State;
        Assert.AreEqual(
            steam.MassEnthalpy - dead.MassEnthalpy - 298.15 * (steam.MassEntropy - dead.MassEntropy), exergy, 1e-6);
    }

    [TestMethod]
    public void ChokedFlow()
    {
        #region ChokedFlow
        FluidState vessel = Fluid.Load("Nitrogen").StateAt(Property.Pressure, 1e6, Property.Temperature, 300);
        CriticalFlow flow = CriticalFlow.From(vessel);

        double massFlux = flow.MassFlux; // 2302.6 kg/(m2 s)
        double speed = flow.Speed; // 322.29 m/s
        double pressureInThroat = flow.Throat.Pressure; // 527026 Pa
        #endregion

        DocumentedExample.Check([massFlux, speed, pressureInThroat]);
        Assert.AreEqual(0.685, flow.CriticalFlowFactor, 0.003, "ideal gas with cp/cv = 1.4");
        Assert.AreEqual(0.528, pressureInThroat / 1e6, 0.002, "the same: (2 / 2.4)^3.5");
    }

    [TestMethod]
    public void IceAndDryIce()
    {
        #region IceAndDryIce
        double dryIce = CoolProp.SublimationTemperature("CO2", 101_325); // 194.686 K
        double ice = CoolProp.MeltingTemperature("Water", 100e6); // 264.209 K
        bool isSolid = CoolProp.IsSolid("CO2", 190, 101_325); // true
        #endregion

        DocumentedExample.Check([dryIce, ice, isSolid]);
        Assert.AreEqual(-78.5, dryIce - 273.15, 0.1, "handbooks: dry ice sublimates at -78.5 °C");
        Assert.AreEqual(-9, ice - 273.15, 0.1, "Bridgman: ice melts at about -9 °C under 100 MPa");
    }
}
