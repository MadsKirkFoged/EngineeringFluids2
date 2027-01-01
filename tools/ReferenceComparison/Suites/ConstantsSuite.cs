namespace ReferenceComparison.Suites;

/// <summary>
/// Values that belong to the fluid itself. Both libraries must also agree about which ones are unknown.
/// </summary>
internal static class ConstantsSuite
{
    public static IEnumerable<Case> Cases(SuiteContext context) =>
        ParameterTable.Constants.Select(name => context.Case("constant", name, Inputs.None));
}
