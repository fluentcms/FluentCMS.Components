using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Forms;

internal static class FormsPage
{
    // FocusOnNavigate moves focus to the heading after the first interactive render. Wait for it before a
    // test places focus, or the late call takes the focus back.
    internal static Task FocusSettledAsync(IPage page, RenderMode mode) =>
        mode.IsInteractive() ? Expect(page.Locator("main h1")).ToBeFocusedAsync() : Task.CompletedTask;

    // In static mode nothing waits for the library's initializer, which blazor.web.js imports after the
    // document loads. Wait until its module has been fetched and a task has run, before using an action.
    internal static async Task ScriptReadyAsync(IPage page)
    {
        await page.WaitForFunctionAsync("""
            () => performance.getEntriesByType('resource').some(entry => /\/FluentCMS\.Components[^/]*\.lib\.module\.js/.test(entry.name))
            """);
        await page.EvaluateAsync("() => new Promise(resolve => requestAnimationFrame(() => setTimeout(resolve)))");
    }
}
