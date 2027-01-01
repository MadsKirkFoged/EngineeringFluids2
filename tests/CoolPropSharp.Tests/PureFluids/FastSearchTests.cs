using CoolPropSharp.PureFluids;
using CoolPropSharp.PureFluids.Flashes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;
using static CoolPropSharp.Tests.PureFluids.Symbols;

namespace CoolPropSharp.Tests.PureFluids;

/// <summary>
/// States at which a fast search once ended at a wrong place, or failed without asking the thorough one. The expected temperatures
/// and densities are those of the DLL of CoolProp 8.1.0 unless a comment says otherwise.
/// </summary>
[TestClass]
public sealed class FastSearchTests
{
    /// <summary>The wrong results had the wanted energy too, but their densities lay between liquid and vapour.</summary>
    [TestMethod]
    [DataRow("DimethylEther", 5334846.821800004, U, -11492.301430633377, 133.36129337556565, 19153.638512836686)]
    [DataRow("CarbonDioxide", 7377274.225071959, U, 7340.476665150767, 262.82450991915715, 22962.124823071135)]
    [DataRow("Ethylene", 5041735.197027989, U, 2567.65866270553, 208.92217046206957, 18337.41575687203)]
    [DataRow("n-Pentane", 3365796.849628338, U, -21079.6029250829, 171.7219551748109, 10250.277023476661)]
    [DataRow("R236FA", 3188456.7339581135, H, 16167.967519136992, 192.0570641687432, 11043.869548334149)]
    [DataRow("n-Octane", 2471858.079735793, S, -82.81543694240115, 295.78983881127, 6150.53017362123)]
    [DataRow("Novec649", 1787898.3931398862, S, 191.93326474015873, 191.4060121157708, 6014.937012383029)]
    public void A_cold_liquid_close_below_the_critical_pressure_is_found(
        string fluid, double pressure, Property energy, double value, double temperature, double density)
    {
        PureFluidState state = Fluid.LoadPure(fluid).StateAt(P, pressure, energy, value);

        AssertAreClose(temperature, state.Temperature, 1e-10);
        AssertAreClose(density, state.MolarDensity, 1e-10);
    }

    /// <summary>
    /// Once, only the thorough search found them: the density of the liquid changes too fast next to the saturated state, and in the
    /// steam the pressure rises faster than the density.
    /// </summary>
    [TestMethod]
    [DataRow("R134a", 0.98, 0.95)]
    [DataRow("R134a", 0.999, 0.7)]
    [DataRow("Water", 0.95, 0.985)]
    [DataRow("Water", 0.95, 0.5)]
    [DataRow("Water", 0.01, 2.6)]
    [DataRow("Water", 0.5, 2.9)]
    public void A_liquid_close_below_the_critical_pressure_and_very_hot_steam_are_found(
        string name, double reducedPressure, double reducedTemperature)
    {
        PureFluidModel fluid = Fluid.LoadPure(name);
        PureFluidState wanted = fluid.StateAt(
            T,
            reducedTemperature * fluid.Constant(Property.CriticalTemperature),
            P,
            reducedPressure * fluid.Constant(Property.CriticalPressure));
        foreach (Property energy in new[] { H, S, U })
        {
            PureFluidState found = fluid.StateAt(P, wanted.Pressure, energy, wanted[energy]);

            Assert.AreEqual(wanted.Phase, found.Phase);
            AssertAreClose(wanted.Temperature, found.Temperature, 1e-10, $"{energy}");
            AssertAreClose(wanted.MolarDensity, found.MolarDensity, 1e-9, $"{energy}");
        }
    }

    /// <summary>The melting line is only searched for fluids colder than the warmest solid. Both ways must refuse the same ones.</summary>
    [TestMethod]
    [DataRow("Water")]
    [DataRow("CarbonDioxide")]
    [DataRow("n-Propane")]
    public void The_short_way_to_exclude_a_solid_agrees_with_the_melting_line(string name)
    {
        PureFluidModel fluid = Fluid.LoadPure(name);
        PhaseFinder phases = fluid.Equations.Phases;
        double triple = fluid.Equations.Limits.TripleTemperature;
        foreach (double reducedPressure in new[] { 0.1, 1, 5, 9.9, 12 })
        {
            double pressure = reducedPressure * fluid.Constant(Property.CriticalPressure);
            foreach (double temperature in Enumerable.Range(-40, 100).Select(i => triple * (1 + i * 0.002)))
            {
                Assert.AreEqual(
                    temperature >= phases.LowestLiquidTemperature(pressure),
                    phases.IsWarmEnoughForLiquid(temperature, pressure),
                    $"{temperature} K, {pressure} Pa");
            }
        }
    }

    /// <summary>
    /// The enthalpy of a liquid falls and rises again while it is compressed, so two pressures have the same one. The start of the
    /// search decides which is found: the lower pressure for the first two, and the higher one for the last.
    /// </summary>
    [TestMethod]
    [DataRow(21700, 14130.376408358552)]
    [DataRow(21787.811494120484, 13726.672677885575)]
    [DataRow(21900, 16002.533526766401)]
    public void The_same_one_of_two_compressed_liquids_is_found_for_a_blend(double enthalpy, double density)
    {
        PureFluidState state = Fluid.LoadPure("R410A").StateAt(T, 338.3314962961747, H, enthalpy);

        AssertAreClose(density, state.MolarDensity, 1e-9);
    }

    /// <summary>The original finds none of these states. They were calculated from the temperatures.</summary>
    [TestMethod]
    [DataRow("R40", 6898585.387817692, 1021.6264450423595, 259.6274498710744)]
    [DataRow("MDM", 1437319.9037599603, 36702.031242822195, 495.90696213031435)]
    [DataRow("R13", 3958170.5667591835, 16802.746870913936, 237.43943160406482)]
    [DataRow("R114", 3341460.368602003, 44758.31605254031, 334.47366776337464)]
    public void A_failure_of_the_fast_search_does_not_reach_the_user(
        string name, double pressure, double enthalpy, double temperature)
    {
        PureFluidModel fluid = Fluid.LoadPure(name);

        PureFluidState state = fluid.StateAt(P, pressure, H, enthalpy);

        AssertAreClose(temperature, state.Temperature, 1e-10);
        AssertAreClose(enthalpy, fluid.StateAt(T, temperature, P, pressure)[H], 1e-9);
    }

    [TestMethod]
    [DataRow("Methanol", 46027.931491873096, -17.54645246669019, 364.3236944407811, 34594.22700792657)]
    [DataRow("R123", 19451.533344597858, 77.1292676466515, 168.54143641455903, 11907.354395442315)]
    [DataRow("R123", 19811.535911603205, 77.59278948452146, 169.48016636208015, 11914.316793221346)]
    [DataRow("Air", 4443.3827311320165, 39.19443358410573, 132.50206821309706, 12277.74239851262)]
    [DataRow("R404A", 33610.49407945048, 141.2060896131626, 345.26983723111806, 4957.805418963871)]
    public void A_stable_fluid_is_found_from_enthalpy_and_entropy(
        string fluid, double enthalpy, double entropy, double temperature, double density)
    {
        PureFluidState state = Fluid.LoadPure(fluid).StateAt(H, enthalpy, S, entropy);

        AssertAreClose(temperature, state.Temperature, 1e-9);
        AssertAreClose(density, state.MolarDensity, 1e-9);
    }

    /// <summary>
    /// Rounding led the thorough search away from the solution to a jump of the curves. The temperatures of CoolProp are the same,
    /// but it returns a density that differs by up to 1e-7.
    /// </summary>
    [TestMethod]
    [DataRow("R507A", 33898.65860838494, 142.64777362480578, 343.71423917443144)]
    [DataRow("R410A", 26749.379120471214, 110.18544872234786, 344.4921082061305)]
    public void A_boiling_blend_next_to_its_critical_point_is_found_from_enthalpy_and_entropy(
        string fluid, double enthalpy, double entropy, double temperature)
    {
        PureFluidState state = Fluid.LoadPure(fluid).StateAt(H, enthalpy, S, entropy);

        Assert.AreEqual(Phase.TwoPhase, state.Phase);
        AssertAreClose(temperature, state.Temperature, 1e-9);
        AssertAreClose(enthalpy, state[H], 1e-9);
        AssertAreClose(entropy, state[S], 1e-9);
    }

    /// <summary>
    /// The published critical temperature of R40, 416.3 K, is lower than that of its equation. A mixture at 416.126 K has the same
    /// enthalpy and entropy, but as in the original the single phase is preferred.
    /// </summary>
    [TestMethod]
    public void A_single_phase_is_preferred_to_a_mixture_next_to_the_critical_point()
    {
        PureFluidModel fluid = Fluid.LoadPure("R40", new PureFluidOptions { UseSuperancillaries = false });

        PureFluidState state = fluid.StateAt(H, 17595.786315984657, S, 50.57929201000328);

        AssertAreClose(416.30008470987593, state.Temperature, 1e-9);
        AssertAreClose(8486.24660194229, state.MolarDensity, 1e-7);
    }

    /// <summary>Only an unstable fluid has these values. The original refuses them as well.</summary>
    [TestMethod]
    [DataRow("R22", 59280.79241446029, 188.95311471785328)]
    [DataRow("R22", 57971.799827078874, 186.9459275671372)]
    [DataRow("R22", 63319.90980209634, 179.54594026026075)]
    public void An_unstable_fluid_is_not_returned_for_enthalpy_and_entropy(string fluid, double enthalpy, double entropy) =>
        Assert.ThrowsException<OutOfRangeException>(() => Fluid.LoadPure(fluid).StateAt(H, enthalpy, S, entropy));

    /// <summary>Once, a superheated liquid was returned, whose pressure is lower than that of the boiling liquid by rounding.</summary>
    [TestMethod]
    [DataRow("Methanol", -11917.758893233586, -46.61347599096471, 182.99186)]
    [DataRow("MethylLinolenate", -175131.16859598874, -346.3081934075189, 391.04144)]
    [DataRow("Fluorine", -1326.0383496864795, -18.198921382877657, 61.59592181737771)]
    [DataRow("Fluorine", -1021.3087756366939, -13.45980698162104, 67.03119747850356)]
    [DataRow("Fluorine", -1111.926063218476, -14.827534786229986, 65.41787453205478)]
    public void A_cold_liquid_with_a_trace_of_vapour_is_found_from_enthalpy_and_entropy(
        string fluid, double enthalpy, double entropy, double temperature)
    {
        PureFluidState state = Fluid.LoadPure(fluid).StateAt(H, enthalpy, S, entropy);

        Assert.AreEqual(Phase.TwoPhase, state.Phase);
        AssertAreClose(temperature, state.Temperature, 1e-7);
        AssertAreClose(enthalpy, state[H], 1e-11);
        AssertAreClose(entropy, state[S], 1e-11);
    }

    /// <summary>
    /// At a higher temperature a mixture with a negative quality has the same values, or the saturated vapour has more entropy there
    /// than at the temperature at which the search begins.
    /// </summary>
    [TestMethod]
    [DataRow("Ammonia", 0.6, 0.02)]
    [DataRow("R134a", 0.6, 0.05)]
    [DataRow("Water", 0.6, 0.001)]
    [DataRow("n-Dodecane", 0.5, 0.02)]
    [DataRow("n-Dodecane", 0.9, 0.5)]
    [DataRow("n-Dodecane", 0.9, 0.99)]
    [DataRow("MethylLinolenate", 0.9, 0.99)]
    public void The_saturation_curve_leads_to_every_mixture(string name, double reducedTemperature, double quality)
    {
        PureFluidModel fluid = Fluid.LoadPure(name);
        double temperature = reducedTemperature * fluid.Constant(Property.CriticalTemperature);
        PureFluidState mixture = fluid.StateAt(T, temperature, Q, quality);

        FlashResult? found = new SaturationSearch(fluid.Equations).Find(mixture[H], mixture[S]);

        Assert.IsNotNull(found?.Boiling);
        AssertAreClose(temperature, found.Temperature, 1e-9);
        AssertAreClose(quality, found.Boiling.Quality, 1e-6);
    }

    /// <summary>
    /// Once, these gases and liquids were too far from every start, so that a thorough search had to find them. It takes 100 times
    /// longer.
    /// </summary>
    [TestMethod]
    [DataRow("Helium", 300, 101325)]
    [DataRow("Helium", 300, 5e6)]
    [DataRow("Hydrogen", 441.54, 17.9e6)]
    [DataRow("OrthoHydrogen", 537, 5.4e6)]
    [DataRow("D4", 1059.7, 0.8e6)]
    [DataRow("Air", 1675, 14.5e6)]
    [DataRow("Air", 1544, 37.5e6)]
    [DataRow("Air-SRK", 1635.7, 4.1e6)]
    [DataRow("SES36-SRK", 236.35, 1.57e6)]
    [DataRow("R407C-SRK", 207.5, 4.5e6)]
    public void Very_hot_and_very_cold_fluids_are_found_from_enthalpy_and_entropy_without_a_thorough_search(
        string name, double temperature, double pressure)
    {
        var fluid = (PureFluidModel)Fluid.Load(name);
        PureFluidState wanted = fluid.StateAt(T, temperature, P, pressure);

        FlashResult? found = new UniformSearch(fluid.Equations).FindFromTypicalStates(wanted[H], wanted[S]);

        Assert.IsNotNull(found);
        AssertAreClose(temperature, found.Temperature, 1e-10);
        AssertAreClose(wanted.MolarDensity, found.Density, 1e-10);
    }

    [TestMethod]
    public void A_mixture_next_to_the_critical_point_is_found_although_its_slope_is_only_rounding()
    {
        PureFluidModel fluid = Fluid.LoadPure("Deuterium", new PureFluidOptions { UseSuperancillaries = false });

        PureFluidState state = fluid.StateAt(Rho, 17179.142169956078, H, 841.3673971698945);

        AssertAreClose(38.339795963940894, state.Temperature, 1e-10);
    }

    /// <summary>Once, the state at the lowest temperature of the saturation curve was returned instead.</summary>
    [TestMethod]
    [DataRow("Ammonia", 150, 15000)]
    [DataRow("Acetone", 149.23314069506392, -14520.682656106961)]
    [DataRow("CarbonDioxide", 193.11567738711636, 6854.786290469904)]
    [DataRow("1-Butene", 72.6527870593466, -19475.647130467492)]
    public void A_mixture_colder_than_the_saturation_curve_is_refused(string fluid, double temperature, double enthalpy) =>
        Assert.ThrowsException<OutOfRangeException>(() => Fluid.LoadPure(fluid).StateAt(T, temperature, H, enthalpy));

    /// <summary>
    /// With a cubic equation the slopes at the critical point are exactly zero or infinite, where a real fluid leaves some rounding.
    /// Searches failed because of this, or they ended at the critical point with another enthalpy. The temperatures of CoolProp
    /// differ by up to 7e-4 so close to the critical point, or it finds none, so only the wanted values are compared.
    /// </summary>
    [TestMethod]
    [DataRow("1-Butene", P, 4005105.8570469986, H, 28521.613860339785)]
    [DataRow("R143a", P, 3761005.503918497, H, 34748.23178241261)]
    [DataRow("Neon", P, 2661630.7994161854, H, 1604.1986822838642)]
    [DataRow("VinylChloride", P, 5600301.864355892, H, 22536.27049600521)]
    [DataRow("1-Butene", P, 4005105.8693183656, H, 22022.090989386703)]
    [DataRow("Argon", P, 4863029.314455419, H, 623.8304904133985)]
    [DataRow("CarbonDioxide", P, 7377344.4736819975, S, 74.49791874402507)]
    [DataRow("R236EA", P, 3415705.7163337003, Rho, 3879.6086449692434)]
    [DataRow("R143a", P, 3761005.511015042, Rho, 4664.81423255754)]
    [DataRow("Nitrogen", P, 3395820.499144592, Rho, 9225.10234220607)]
    [DataRow("Ammonia", P, 11363391.138875615, Rho, 6919.337723465098)]
    [DataRow("Air", T, 135.44079420741815, S, 14.757415670692835)]
    [DataRow("Ammonia", T, 519.9355310456197, S, 46.87093027664904)]
    [DataRow("Benzene", T, 658.488001889499, S, 81.26868510754734)]
    public void A_state_with_SRK_has_the_wanted_properties(
        string fluid, Property first, double firstValue, Property second, double secondValue)
    {
        PureFluidState state = Fluid.Load(fluid + "-SRK").StateAt(first, firstValue, second, secondValue) as PureFluidState
            ?? throw new AssertFailedException("This is not a pure fluid.");

        AssertAreClose(firstValue, state[first], 1e-10);
        AssertAreClose(secondValue, state[second], 1e-10);
    }

    /// <summary>
    /// The vapour is so thin that a quality of 1e-15 changes the density. No energy is exact enough for that.
    /// </summary>
    [TestMethod]
    [DataRow("PropyleneGlycol", 213.1404604048995, S, -152.3360756999034, 14412.638476419)]
    [DataRow("1-Butene", 87.90043622822539, H, -19741.643794337615, 14579.875053791)]
    public void A_quality_that_is_only_rounding_counts_as_liquid(
        string fluid, double temperature, Property energy, double value, double density)
    {
        PureFluidState state = Fluid.LoadPure(fluid).StateAt(T, temperature, energy, value);

        Assert.AreEqual(0, state.VapourQuality);
        AssertAreClose(density, state.MolarDensity, 1e-11);
    }

    /// <summary>
    /// Far below the triple point, the vapour of the equation has an absurd energy. A quality of 1e-13 then changes the enthalpy
    /// from -44 kJ/mol to -12 kJ/mol.
    /// </summary>
    [TestMethod]
    [DataRow(H, -12299.874172355545)]
    [DataRow(S, -34658.29480077504)]
    public void A_tiny_quality_counts_if_the_energy_depends_on_it(Property energy, double value)
    {
        PureFluidModel methanol = Fluid.LoadPure("Methanol", new PureFluidOptions { CheckLimits = false });

        PureFluidState state = methanol.StateAt(T, 114.58751174164433, energy, value);

        AssertAreClose(value, state[energy], 1e-10);
    }

    /// <summary>The melting line of fluorine ends at 48.27 MPa. Above, nobody knows whether it is solid.</summary>
    [TestMethod]
    public void A_pressure_beyond_the_melting_line_is_refused() =>
        Assert.ThrowsException<OutOfRangeException>(() => Fluid.LoadPure("Fluorine").StateAt(T, 126.96548, P, 51.84e6));

    [TestMethod]
    public void A_liquid_that_boils_below_the_range_of_the_equation_is_found_from_pressure_and_density()
    {
        PureFluidState state = Fluid.LoadPure("DiethylEther").StateAt(P, 21282.194103464375, Rho, 9984.849525964526);

        AssertAreClose(269.1435904851852, state.Temperature, 1e-11);
    }

    /// <summary>The triple-point pressure in the data does not fit to the saturation curve, so this gas seems to be condensing.</summary>
    [TestMethod]
    [DataRow(5.374987157208546E-09, 3.0115585760670397E-12, 214.6603983967824)]
    [DataRow(5.884812761274301E-05, 3.316896051659301E-08, 213.38633436245678)]
    public void A_gas_is_found_from_pressure_and_density_although_its_data_are_not_consistent(
        double pressure, double density, double temperature)
    {
        PureFluidState state = Fluid.LoadPure("PropyleneGlycol").StateAt(P, pressure, Rho, density);

        AssertAreClose(temperature, state.Temperature, 1e-11);
    }

    [TestMethod]
    [DataRow(H)]
    [DataRow(S)]
    public void A_pressure_at_which_the_fluid_is_always_solid_is_refused(Property energy) =>
        Assert.ThrowsException<OutOfRangeException>(
            () => Fluid.LoadPure("Ethanol").StateAt(P, 283483633758.39667, energy, 7055890.652885788));

    /// <summary>Close to the critical point the density changes so fast that a step of Newton's method was taken for rounding.</summary>
    [TestMethod]
    [DataRow("D5", 802.9003250268547, 1, 618.2999882376849)]
    [DataRow("m-Xylene", 2638.3153304823572, 1, 616.8899962720529)]
    [DataRow("m-Xylene", 2689.921433867478, 0, 616.8899935645724)]
    [DataRow("DimethylCarbonate", 3947.5266707270034, 1, 556.9999857657828)]
    [DataRow("DimethylCarbonate", 3955.691337027511, 1, 556.9999933246792)]
    public void A_nearly_critical_saturated_phase_has_the_wanted_density(
        string fluid, double density, double quality, double temperature)
    {
        PureFluidState state = Fluid.LoadPure(fluid).StateAt(Rho, density, Q, quality);

        AssertAreClose(density, state.MolarDensity, 1e-12);
        AssertAreClose(temperature, state.Temperature, 1e-13);
    }

    [TestMethod]
    [DataRow(304.2042877108842, 7390265.4313113, 10625.096750879979)]
    [DataRow(306.1162422866203, 7716683.572543454, 10624.807543696657)]
    public void The_density_next_to_the_critical_point_is_exact(double temperature, double pressure, double density)
    {
        PureFluidState state = Fluid.LoadPure("CarbonDioxide").StateAt(T, temperature, P, pressure);

        AssertAreClose(density, state.MolarDensity, 1e-11);
    }
}
