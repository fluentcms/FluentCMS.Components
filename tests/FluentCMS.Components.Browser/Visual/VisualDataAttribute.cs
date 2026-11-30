using System.Reflection;
using FluentCMS.Components.Browser.Harness;
using Xunit.Sdk;
using Xunit.v3;

namespace FluentCMS.Components.Browser.Visual;

// One row for each route of a group of the inventory, in each mode and appearance it is captured in.
// A row is skipped, with the reason, when the run does not compare baselines or leaves out its mode.
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class VisualDataAttribute(VisualGroup group) : DataAttribute
{
    public override ValueTask<IReadOnlyCollection<ITheoryDataRow>> GetData(MethodInfo testMethod, DisposalTracker disposalTracker)
    {
        List<ITheoryDataRow> rows = [];
        foreach ((VisualRoute route, RenderMode mode, Appearance appearance) in VisualInventory.Captures(group))
        {
            rows.Add(new TheoryDataRow(route.Path, mode, appearance.Name) { Skip = SkipFor(mode) });
        }

        return new ValueTask<IReadOnlyCollection<ITheoryDataRow>>(rows);
    }

    public static string? SkipFor(RenderMode mode) =>
        VisualRun.Skip ?? (RunSettings.Modes.Contains(mode) ? null : $"{RunSettings.ModesVariable} leaves out {mode}.");

    public override bool SupportsDiscoveryEnumeration() => true;
}
