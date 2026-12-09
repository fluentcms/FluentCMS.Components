using Deque.AxeCore.Commons;
using Deque.AxeCore.Playwright;
using Microsoft.Playwright;

namespace FluentCMS.Components.Browser.Harness;

public static class Accessibility
{
    // The three looks every page must pass in: light, dark, and right to left (in light).
    private static readonly (string Name, GalleryOptions Options)[] Schemes =
    [
        ("light", new GalleryOptions { Theme = "light", Direction = "ltr" }),
        ("dark", new GalleryOptions { Theme = "dark", Direction = "ltr" }),
        ("right to left", new GalleryOptions { Theme = "light", Direction = "rtl" }),
    ];

    // All three looks, or light alone for the interactive smoke row of a page in StaticPages, whose
    // other looks the static row covers.
    public static IEnumerable<(string Name, GalleryOptions Options)> Looks(RenderMode mode, string path) =>
        mode.IsInteractive() && StaticPages.Contains(path) ? Schemes.Take(1) : Schemes;

    // Opens the page in each of its looks and runs axe-core on it. Any violation fails the test,
    // with one block for each rule that names the rule, the targets and the help address.
    public static async Task AssertNoViolationsAsync(GalleryFixture gallery, RenderMode mode, string path)
    {
        List<string> report = [];
        foreach ((string name, GalleryOptions options) in Looks(mode, path))
        {
            await using GalleryPage page = await gallery.OpenAsync(mode, path, options);
            List<string> violations = await ViolationsAsync(page.Page);
            if (violations.Count > 0)
            {
                report.Add($"{mode} /{path} in {name}:");
                report.AddRange(violations);
            }
        }

        if (report.Count > 0)
        {
            Assert.Fail(Describe(report));
        }
    }

    // The same check for a page that is already open, in the look it is in.
    public static async Task AssertNoViolationsAsync(IPage page)
    {
        List<string> violations = await ViolationsAsync(page);
        if (violations.Count > 0)
        {
            Assert.Fail(Describe(violations));
        }
    }

    // The same check for one part of an open page.
    public static async Task AssertNoViolationsAsync(ILocator part)
    {
        List<string> violations = Lines(await part.RunAxe());
        if (violations.Count > 0)
        {
            Assert.Fail(Describe(violations));
        }
    }

    private static string Describe(List<string> lines) =>
        string.Join(Environment.NewLine, ["axe-core found violations.", .. lines]);

    private static async Task<List<string>> ViolationsAsync(IPage page) => Lines(await page.RunAxe());

    private static List<string> Lines(AxeResult result)
    {
        List<string> lines = [];
        foreach (AxeResultItem violation in result.Violations)
        {
            lines.Add($"  {violation.Id} ({violation.Impact}): {violation.Help}");
            lines.Add($"    help: {violation.HelpUrl}");
            foreach (AxeResultNode node in violation.Nodes)
            {
                lines.Add($"    target: {string.Join(" ", node.Target)}");
                // The measured values, such as the colours and the ratio of a contrast failure.
                lines.AddRange(node.Any.Concat(node.All).Concat(node.None).Select(check => check.Message)
                    .Where(message => !string.IsNullOrWhiteSpace(message)).Select(message => $"      {message}"));
            }
        }

        return lines;
    }
}
