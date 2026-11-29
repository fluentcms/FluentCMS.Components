using System.Reflection;
using Xunit.Sdk;
using Xunit.v3;

namespace FluentCMS.Components.Browser.Harness;

// What a theory checks, which decides the modes a page of the gallery needs.
public enum PageCheck
{
    // Anything that can differ between modes: every mode the attribute names.
    Behaviour,

    // Markup, CSS or layout: static alone on a page in StaticPages.
    Look,

    // axe-core: on a page in StaticPages, static plus one smoke row in server.
    Axe,
}

// One row of a theory for each render mode. A test names the modes it applies to, or none for all three.
// A row whose mode the run leaves out (FLUENTCMS_MODES) is reported as skipped, so a filter never
// leaves a test with no rows. With Pages, a row is a mode and a page of the gallery. A Check other
// than Behaviour needs Page or Pages, and drops the interactive rows that StaticPages makes redundant.
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class ModeDataAttribute(params RenderMode[] modes) : DataAttribute
{
    private readonly RenderMode[] _modes = modes.Length == 0 ? [.. Enum.GetValues<RenderMode>()] : modes;

    public string[]? Pages { get; set; }

    // The one page a theory without a page argument opens; only Check reads it.
    public string? Page { get; set; }

    public PageCheck Check { get; set; }

    public override ValueTask<IReadOnlyCollection<ITheoryDataRow>> GetData(MethodInfo testMethod, DisposalTracker disposalTracker)
    {
        if (Check != PageCheck.Behaviour && Pages is null && Page is null)
        {
            throw new InvalidOperationException($"{testMethod.Name}: Check = {Check} needs Page or Pages.");
        }

        List<ITheoryDataRow> rows = [];
        foreach (string? page in (string?[]?)Pages ?? [Page])
        {
            foreach (RenderMode mode in ModesFor(page))
            {
                string? skip = RunSettings.Modes.Contains(mode) ? null : $"{RunSettings.ModesVariable} leaves out {mode}.";
                rows.Add(Pages is null ? new TheoryDataRow(mode) { Skip = skip } : new TheoryDataRow(mode, page) { Skip = skip });
            }
        }

        return new ValueTask<IReadOnlyCollection<ITheoryDataRow>>(rows);
    }

    private IEnumerable<RenderMode> ModesFor(string? page) =>
        Check == PageCheck.Behaviour || page is null || !StaticPages.Contains(page)
            ? _modes
            : _modes.Where(mode => mode == RenderMode.Static || (Check == PageCheck.Axe && mode == RenderMode.Server));

    public override bool SupportsDiscoveryEnumeration() => true;
}
