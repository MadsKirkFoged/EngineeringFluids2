using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace CoolPropSharp.Tables.Surfaces;

/// <summary>
/// A checksum of everything that the tables of a surface depend on. Stored tables with another fingerprint are useless.
/// </summary>
/// <remarks>
/// It contains the grid, the settings of the source, the borders of the regions and the exact properties at a few nodes of each
/// region. A change of the coefficients of a fluid, of its reference state or of an equation changes at least one of them.
/// That is safer than a list of all the data that a model uses, which would have to be kept up to date.
/// </remarks>
internal static class SurfaceFingerprint
{
    /// <summary>Number of sampled positions in each direction of a region.</summary>
    private const int SampleCount = 7;

    public static byte[] Of(SurfacePlan plan)
    {
        List<double> values = [plan.Across.Count, plan.Along.Count, plan.Rank, plan.Regions.Length];
        values.AddRange(plan.Properties.Select(property => (double)property));
        values.AddRange(SourceSettings.Of(plan.Source.Model).Select(character => (double)character));
        values.AddRange(plan.Regions.AsParallel().AsOrdered().SelectMany(region => Describe(plan, region)));
        return SHA256.HashData(MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(values)));
    }

    private static IEnumerable<double> Describe(SurfacePlan plan, Region region)
    {
        yield return region.Primary.Lower;
        yield return region.Primary.Upper;
        for (int i = 0; i < SampleCount; i++)
        {
            // Positions inside of the region, where every fluid has a state.
            double along = (i + 0.5) / SampleCount;
            (double lower, double upper) = region.BordersAt(region.Primary.FromUnit(along));
            yield return lower;
            yield return upper;
            for (int j = 0; j < SampleCount; j++)
            {
                var position = new UnitPoint(along, (j + 0.5) / SampleCount);
                foreach (double value in NodeRow.CalculateNode(plan, region, position))
                {
                    yield return value;
                }
            }
        }
    }
}
