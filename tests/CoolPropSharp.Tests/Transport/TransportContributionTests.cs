using Microsoft.VisualStudio.TestTools.UnitTesting;
using static CoolPropSharp.Tests.PureFluids.Close;

namespace CoolPropSharp.Tests.Transport;

/// <summary>
/// Compares the separate contributions with those printed in the publications. A wrong enhancement near the critical
/// point could otherwise hide behind a wrong background.
/// </summary>
[TestClass]
public class TransportContributionTests
{
    /// <summary>
    /// Conductivities in mW/(m·K). Ethylene and propylene: M. J. Assael et al., J. Phys. Chem. Ref. Data 45 (2016)
    /// 033104; cyclohexane: A. Koutian et al., J. Phys. Chem. Ref. Data 46 (2017) 013102.
    /// </summary>
    /// <param name="viscosity">The viscosity in µPa·s with which the authors calculated the enhancement.</param>
    [TestMethod]
    [DataRow("Ethylene", 300, 300, 21.01, 44.48, 4.12, 33.791)]
    [DataRow("Propylene", 350, 385, 23.07, 53.88, 4.52, 53.841)]
    [DataRow("CycloHexane", 554, 350, 43.09, 22.03, 14.54, 44.42)]
    public void Contributions_are_the_published_ones(
        string fluid, double temperature, double density, double dilute, double residual, double critical,
        double viscosity)
    {
        const double HalfOfLastDigit = 0.005;
        PureFluidState state = At(fluid, temperature, density);

        TransportContributions parts = state.ConductivityContributions();

        // The enhancement is inversely proportional to the viscosity, and the viscosities differ a little.
        double withTheirViscosity = parts.Critical * state.Viscosity / (viscosity * 1e-6);
        Assert.AreEqual(dilute, parts.Dilute * 1e3, HalfOfLastDigit);
        Assert.AreEqual(residual, parts.Residual * 1e3, HalfOfLastDigit);
        Assert.AreEqual(critical, withTheirViscosity * 1e3, HalfOfLastDigit);
        Assert.AreEqual(0, parts.InitialDensity);
    }

    /// <summary>S. A. Monogenidou et al., J. Phys. Chem. Ref. Data 47 (2018) 043101.</summary>
    [TestMethod]
    public void Contributions_of_ammonia_are_the_published_ones()
    {
        TransportContributions parts = At("Ammonia", 390, 415).ConductivityContributions();

        AssertAreClose(35.969501e-3, parts.Dilute, 1e-6);
        AssertAreClose(218.750277e-3, parts.Residual, 1e-6);
        AssertAreClose(9.409965e-3, parts.Critical, 1e-6);
    }

    /// <summary>D. Velliadou et al., Int. J. Thermophys. 42 (2021) 51.</summary>
    [TestMethod]
    public void Contributions_of_xenon_are_the_published_ones()
    {
        TransportContributions parts = At("Xenon", 300, 1200).ConductivityContributions();

        AssertAreClose(5.4993e-3, parts.Dilute, 1e-4);
        AssertAreClose(11.0621e-3, parts.Residual, 1e-4);
        AssertAreClose(6.2061e-3, parts.Critical, 1e-4);
    }

    /// <summary>S. G. Sotiriadou et al., Int. J. Thermophys. 46 (2025) 42.</summary>
    [TestMethod]
    public void The_critical_enhancement_of_nitrogen_is_the_published_one() =>
        AssertAreClose(353.3371e-3, At("Nitrogen", 126.2, 320).ConductivityContributions().Critical, 1e-5);

    /// <summary>
    /// Conductivities in mW/(m·K) without the enhancement. R161: S. A. Tsolakidou et al., J. Phys. Chem. Ref. Data 46
    /// (2017) 023103; R245fa, Novec 649 and R1233zd(E): R. A. Perkins et al., J. Chem. Eng. Data 61 (2016) 3286, 63
    /// (2018) 2783 and 62 (2017) 2659; n-undecane: M. J. Assael et al., J. Phys. Chem. Ref. Data 46 (2017) 033103.
    /// </summary>
    [TestMethod]
    [DataRow("R161", 375, 229, 32.433)]
    [DataRow("R245fa", 430, 530, 36.73)]
    [DataRow("Novec649", 445, 685, 24.976)]
    [DataRow("R1233zd(E)", 445, 168.52, 23.992)]
    [DataRow("n-Undecane", 635, 325, 69.829)]
    public void The_background_is_the_published_one(
        string fluid, double temperature, double density, double expected)
    {
        TransportContributions parts = At(fluid, temperature, density).ConductivityContributions();

        AssertAreClose(expected, (parts.Dilute + parts.InitialDensity + parts.Residual) * 1e3, 1e-4);
        Assert.IsTrue(parts.Critical > 0);
    }

    [TestMethod]
    public void The_total_is_the_sum_of_the_contributions()
    {
        PureFluidState state = At("n-Propane", 380, 200);

        Assert.AreEqual(state.Viscosity, state.ViscosityContributions().Total);
        Assert.AreEqual(state.ThermalConductivity, state.ConductivityContributions().Total);
    }

    [TestMethod]
    public void A_model_in_one_piece_has_no_separate_contributions()
    {
        PureFluidState water = At("Water", 300, 996);

        Assert.ThrowsException<PropertyNotAvailableException>(() => water.ViscosityContributions());
        Assert.ThrowsException<PropertyNotAvailableException>(() => water.ConductivityContributions());
    }

    private static PureFluidState At(string fluid, double temperature, double density) =>
        Fluid.LoadPure(fluid).StateAt(Property.Temperature, temperature, Property.MassDensity, density);
}
