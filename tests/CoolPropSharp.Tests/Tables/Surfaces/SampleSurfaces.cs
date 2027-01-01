namespace CoolPropSharp.Tests.Tables.Surfaces;

/// <summary>Models with small tables that several tests share. Each table is made when a test needs it.</summary>
internal static class SampleSurfaces
{
    /// <summary>A grid that is made in a few seconds and still accurate to four digits or more.</summary>
    public static SurfaceOptions SmallGrid { get; } = new() { NodesAcross = 80, NodesAlong = 240, Rank = 16 };

    /// <summary>For tests that need tables, but no accurate numbers.</summary>
    public static SurfaceOptions TinyGrid { get; } = new() { NodesAcross = 10, NodesAlong = 14, Rank = 6 };

    private static readonly Lazy<SurfaceModel> s_propane = new(() => Create("n-Propane", SmallGrid));
    private static readonly Lazy<SurfaceModel> s_water = new(() => Create("Water", SmallGrid));
    private static readonly Lazy<SurfaceModel> s_industrialWater =
        new(() => SurfaceModel.Create(Fluid.Load("IF97::Water"), SmallGrid));

    /// <summary>Propane from the Helmholtz energy equation.</summary>
    public static SurfaceModel Propane => s_propane.Value;

    /// <summary>Water from the Helmholtz energy equation.</summary>
    public static SurfaceModel Water => s_water.Value;

    /// <summary>Water from the industrial formulation.</summary>
    public static SurfaceModel IndustrialWater => s_industrialWater.Value;

    /// <summary>Makes a model of its own for a test.</summary>
    public static SurfaceModel Create(string fluid, SurfaceOptions options) =>
        SurfaceModel.Create(Fluid.LoadPure(fluid), options);
}
