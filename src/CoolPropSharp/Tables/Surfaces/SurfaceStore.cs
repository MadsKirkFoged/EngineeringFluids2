namespace CoolPropSharp.Tables.Surfaces;

/// <summary>Keeps surfaces in a folder. <see cref="TableFile"/> describes the files.</summary>
/// <remarks>
/// The regions are not in the file. Calculating them takes little time, and comparing them shows whether the model has
/// changed.
/// </remarks>
/// <param name="folder">The folder.</param>
/// <exception cref="InvalidTableOptionsException">The folder cannot be used.</exception>
internal sealed class SurfaceStore(string folder)
{
    private readonly string _folder = TableFile.OpenFolder(folder);

    /// <summary>Returns a surface from its file, or builds it when there is no usable file.</summary>
    public Surface GetOrBuild(SurfacePlan plan, SurfaceBuilder builder)
    {
        var file = new TableFile(_folder, NameOf(plan), SurfaceFingerprint.Of(plan));
        return file.ReadOrCalculate(
            NumberCountOf(plan),
            numbers => SurfaceBuilder.Assemble(plan, TablesFrom(plan, numbers)),
            () => builder.Build(plan),
            surface => CurvesOf(surface, plan).SelectMany(curve => curve));
    }

    /// <summary>For example "Water-HEOS-PressureEnthalpy-200x800x20".</summary>
    private static string NameOf(SurfacePlan plan) => InvariantText.Of(
        $"{plan.Source.Model.Name}-{plan.Source.Name}-{plan.Kind}-{plan.Across.Count}x{plan.Along.Count}x{plan.Rank}");

    private static int NumberCountOf(SurfacePlan plan) =>
        plan.Regions.Length * plan.Properties.Length * plan.Rank * (plan.Across.Count + plan.Along.Count);

    /// <summary>The curves of all tables, in the order in which they are stored.</summary>
    private static IEnumerable<double[]> CurvesOf(Surface surface, SurfacePlan plan) =>
        from region in surface.Regions
        from property in plan.Properties
        let table = region.Tables[property]
        from curve in table.Across.Curves.Concat(table.Along.Curves)
        select curve;

    private static List<DecomposedTable> TablesFrom(SurfacePlan plan, double[] numbers)
    {
        int position = 0;
        TermCurves NextCurves(NodeLine nodes)
        {
            var curves = new double[plan.Rank][];
            for (int k = 0; k < curves.Length; k++)
            {
                curves[k] = numbers[position..(position + nodes.Count)];
                position += nodes.Count;
            }

            return new TermCurves(nodes, curves);
        }

        var tables = new List<DecomposedTable>();
        for (int region = 0; region < plan.Regions.Length; region++)
        {
            foreach (Property property in plan.Properties)
            {
                TermCurves across = NextCurves(plan.Across);
                TermCurves along = NextCurves(plan.Along);
                tables.Add(new DecomposedTable(SurfaceKind.IsLogarithmic(property), across, along));
            }
        }

        return tables;
    }
}
