using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Screens;

// Checks the reference screens share: the frame around them, and what a short window must not do to focus.
internal static class ScreenChecks
{
    // The sample the screens are drawn from: gallery/Gallery.Client/Screens/SampleContent.cs.
    public const int Articles = 128;
    public const int Drafts = 7;
    public const int Scheduled = 3;
    public const int Untranslated = 18;

    public static ILocator Rows(this IPage page) => page.Locator("#list-table > tbody > tr[data-fl-table-row]");

    public static ILocator Row(this IPage page, string id) => page.Locator($"#list-table > tbody > tr[data-fl-table-row='{id}']");

    public static ILocator Range(this IPage page) => page.Locator("#list-pages .fl-pagination__range");

    // The screen is drawn in the shared shell, in the mode asked for, with its link of the navigation marked.
    public static async Task AssertFrameAsync(IPage page, RenderMode mode, string heading, string current)
    {
        await Expect(page.Locator("#screen.fl-app-shell")).ToHaveAttributeAsync("data-render-mode", mode.Segment());
        await Expect(page.GetByRole(AriaRole.Main)).ToHaveCountAsync(1);
        await Expect(page.GetByRole(AriaRole.Main).GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync(heading);
        // By its id, since a narrow window keeps the navigation in the closed drawer, out of the accessibility tree.
        ILocator navigation = page.Locator("nav#screen-nav[aria-label=Main]");
        await Expect(navigation.Locator("[aria-current=page]")).ToHaveTextAsync(new System.Text.RegularExpressions.Regex("^" + current));
        // The search is a form of the header, or below 80rem the button that opens it in a popover.
        await Expect(page.Locator("#screen-search:visible, #screen-search-open:visible")).ToHaveCountAsync(1);
        await Expect(page.GetByRole(AriaRole.Search)).ToHaveCountAsync(await page.Locator("#screen-search:visible").CountAsync());
    }

    // The page of results is a screen of the frame that no link of the navigation stands for. It has the search of the
    // header, where the header shows it, and its own form to search again.
    public static async Task AssertResultsFrameAsync(IPage page, RenderMode mode)
    {
        await Expect(page.Locator("#screen.fl-app-shell")).ToHaveAttributeAsync("data-render-mode", mode.Segment());
        await Expect(page.GetByRole(AriaRole.Main)).ToHaveCountAsync(1);
        await Expect(page.GetByRole(AriaRole.Main).GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Search");
        await Expect(page.Locator("nav#screen-nav[aria-label=Main] [aria-current=page]")).ToHaveCountAsync(0);
        await Expect(page.Locator("#screen-search:visible, #screen-search-open:visible")).ToHaveCountAsync(1);
        await Expect(page.GetByRole(AriaRole.Search)).ToHaveCountAsync(1 + await page.Locator("#screen-search:visible").CountAsync());
        await Expect(page.GetByRole(AriaRole.Main).GetByRole(AriaRole.Search)).ToHaveAccessibleNameAsync("Search again");
    }

    // Opens the menu or the popover of a button with a key. The script of the package gives such a button its
    // aria-expanded; a key that is sent before the script has started opens the popover and finds nothing that moves focus
    // into it, which a page that is not interactive has no other sign of.
    public static async Task OpenWithKeyAsync(this IPage page, string button, string key = "Enter")
    {
        ILocator opener = page.Locator(button);
        await Expect(opener).ToHaveAttributeAsync("aria-expanded", "false");
        await opener.FocusAsync();
        await page.Keyboard.PressAsync(key);
    }

    // Where .NET keeps the open state of an overlay, it hears of an opening a moment after the page shows it. An action
    // inside the overlay that closes it sooner can be overtaken by that report, which opens the overlay again (record 0006).
    public static Task HeardOpenAsync(this IPage page, string overlay, RenderMode mode) => mode.IsInteractive()
        ? Expect(page.Locator(overlay)).ToHaveAttributeAsync("data-fl-overlay-open", new System.Text.RegularExpressions.Regex("^1:"))
        : Task.CompletedTask;

    // Waits until the option a typed text asks for is the active one, so that Enter takes it and not the option before it.
    public static Task AssertActiveOptionAsync(this IPage page, string list, string text) =>
        Expect(page.Locator($"{list} [role=option][data-fl-active]")).ToContainTextAsync(text);

    // The main region of the shell scrolls, not the document, so content that is too wide scrolls that region sideways
    // and Wcag.AssertNoHorizontalScrollAsync does not see it. Call this at the width under test.
    public static async Task AssertMainDoesNotScrollSidewaysAsync(IPage page)
    {
        int[] widths = await page.Locator(".fl-app-shell__main").EvaluateAsync<int[]>("main => [main.scrollWidth, main.clientWidth]");
        Assert.True(widths[0] <= widths[1], $"The main region scrolls sideways: its content is {widths[0]} wide in {widths[1]} (WCAG 2.2, 1.4.10).");
    }

    // WCAG 2.2, 2.4.11: goes through the page with Tab and comes back with Shift+Tab. Each stop must be in the window
    // and must not lie under the header of the shell, a band that stays in view or the bar at the foot of a narrow window.
    public static async Task AssertFocusIsNeverObscuredAsync(IPage page, int maxStops = 160)
    {
        KeyboardDriver keys = page.Keys();
        await keys.StartAtTopAsync();
        List<string> findings = [];
        int stops = 0;
        for (; stops < maxStops; stops++)
        {
            await keys.TabAsync();
            await PaceAsync(page);
            string? finding = await ProbeAtRestAsync(page);
            if (finding == "end")
            {
                break;
            }
            if (finding is not null)
            {
                findings.Add("Tab: " + finding);
            }
        }
        Assert.True(stops > 10, $"Expected the screen to have more than ten Tab stops, found {stops}.");

        for (int back = 0; back < stops; back++)
        {
            await keys.ShiftTabAsync();
            await PaceAsync(page);
            string? finding = await ProbeAtRestAsync(page);
            if (finding == "end")
            {
                break;
            }
            if (finding is not null)
            {
                findings.Add("Shift+Tab: " + finding);
            }
        }

        if (findings.Count > 0)
        {
            Assert.Fail(string.Join(Environment.NewLine, ["Focus was obscured (WCAG 2.2, 2.4.11):", .. findings.Distinct().Select(finding => "  " + finding)]));
        }
    }

    // Firefox animates the scroll to a control that takes focus, and a Tab pressed while it runs is judged against a
    // region still moving: the animation then carries on past the new stop. So in Firefox and WebKit each stop waits
    // for the page to come to rest before the next key, as a person waits to see where focus went. The animation starts
    // in the frame of the key, so three still frames are rest; a stop that looks obscured is still judged after ten.
    private static Task PaceAsync(IPage page) => RunSettings.Browser == "chromium" ? Task.CompletedTask : Scrolling.AtRestAsync(page);

    // Firefox and WebKit may scroll to a control that takes focus over several frames, after the key has been handled.
    // A stop that looks obscured is judged again once no scroll container of the page has moved for ten frames.
    private static async Task<string?> ProbeAtRestAsync(IPage page)
    {
        string? finding = await page.EvaluateAsync<string?>(Probe, RunSettings.Browser == "webkit");
        if (finding is null or "end")
        {
            return finding;
        }
        await Scrolling.AtRestAsync(page, stillFrames: 10);
        return await page.EvaluateAsync<string?>(Probe, RunSettings.Browser == "webkit");
    }

    private const string Probe = """
        webkit => {
          const el = document.activeElement;
          if (!el || el === document.body || el === document.documentElement) return 'end';
          const label = (el.getAttribute('aria-label') || el.textContent || '').replace(/\s+/g, ' ').trim().slice(0, 40);
          const name = `${el.localName}${el.id ? '#' + el.id : ''} "${label}"`;
          const box = el.getBoundingClientRect();
          if (box.bottom <= 0 || box.top >= innerHeight || box.right <= 0 || box.left >= innerWidth) {
            return `${name} is outside the window (${Math.round(box.top)} to ${Math.round(box.bottom)} of ${innerHeight})`;
          }
          let top = Math.max(box.top, 0);
          let bottom = Math.min(box.bottom, innerHeight);
          // A control that is higher than the main region cannot be in view as a whole. The case is the Body field of the
          // editor at 320 by 500: a text field that takes focus from below keeps its last lines in view, where its caret
          // is, and the browser scrolls no further. Of such a control the part inside the region must be as high as a
          // target, and the middle of that part is the point that must not be covered. A control that fits is judged by
          // the middle of what the window shows of it, as before.
          const view = el.closest('.fl-app-shell__main')?.getBoundingClientRect();
          if (view && box.height > view.height) {
            top = Math.max(top, view.top);
            bottom = Math.min(bottom, view.bottom);
            if (bottom - top < 24) return `${name} shows ${Math.round(bottom - top)} px of itself in the main region`;
          }
          const x = Math.min(Math.max((Math.max(box.left, 0) + Math.min(box.right, innerWidth)) / 2, 0), innerWidth - 1);
          const y = Math.min(Math.max((top + bottom) / 2, 0), innerHeight - 1);
          const covers = '.fl-app-shell__header, .fl-app-shell__sidebar, .fl-app-shell__band--sticky, .fl-app-shell__bar';
          const cover = document.elementFromPoint(x, y)?.closest(covers);
          if (!cover || cover.contains(el)) return null;
          // WebKit brings the line of a text area's caret into view, clear of the bar, and not the whole box (the other
          // engines bring the box). There focus shows on that line: after Tab the caret is on the first one, and a text
          // area whose first line is in view, not covered and its own passes. Only in WebKit.
          if (webkit && el.localName === 'textarea' && el.selectionStart === 0) {
            const style = getComputedStyle(el);
            const line = box.top + parseFloat(style.borderTopWidth) + parseFloat(style.paddingTop) + parseFloat(style.lineHeight) / 2;
            if (line > 0 && line < innerHeight && document.elementFromPoint(x, line) === el) return null;
          }
          return `${name} is under ${cover.className}`;
        }
        """;
}
