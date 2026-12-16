using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Forms;

public sealed class CheckboxGridTests(GalleryFixture gallery)
{
    private const string Grid = "Permissions of the Editors role";

    [Theory]
    [ModeData]
    public async Task KeyboardTicksAColumnARowAndALockedBoxAndThePagePassesTheChecks(RenderMode mode)
    {
        await Accessibility.AssertNoViolationsAsync(gallery, mode, "checkbox-grid");

        await using GalleryPage sample = await gallery.OpenAsync(mode, "checkbox-grid");
        IPage page = sample.Page;
        ILocator region = page.GetByRole(AriaRole.Region, new() { Name = Grid, Exact = true });
        ILocator grid = region.GetByRole(AriaRole.Table, new() { Name = Grid, Exact = true });
        ILocator Box(string name) => grid.GetByRole(AriaRole.Checkbox, new() { Name = name, Exact = true });
        KeyboardDriver keys = page.Keys();

        await Expect(Box("All in Read")).ToBeVisibleAsync();
        await region.FocusAsync();
        await keys.TabAsync();
        await Expect(Box("All in Read")).ToBeFocusedAsync();
        await keys.PressAsync("Space");
        foreach (string row in new[] { "Articles", "Pages", "Media", "Comments" })
        {
            await Expect(Box($"{row} Read")).ToBeCheckedAsync();
        }
        await Expect(Box("All in Read")).ToBeCheckedAsync();
        await Expect(Box("All in Media")).ToHaveJSPropertyAsync("indeterminate", true);

        await keys.TabToAsync("input[aria-label='All in Comments']");
        await keys.PressAsync("Space");
        await Expect(Box("Comments Delete")).ToBeCheckedAsync();
        await Expect(Box("All in Delete")).ToHaveJSPropertyAsync("indeterminate", true);
        await keys.PressAsync("Space");
        await Expect(Box("Comments Delete")).Not.ToBeCheckedAsync();
        await Expect(Box("Comments Read")).Not.ToBeCheckedAsync();
        await Expect(Box("All in Read")).ToHaveJSPropertyAsync("indeterminate", true);

        // A locked box takes focus, says why, and does not change; a row or a column leaves it as it is.
        await page.Locator("#checkbox-grid-roles input[value='media:edit']").FocusAsync();
        await keys.TabAsync();
        await keys.TabAsync();
        ILocator locked = Box("Media Delete");
        await Expect(locked).ToBeFocusedAsync();
        await Expect(locked).ToHaveAccessibleDescriptionAsync("Only an owner can grant this");
        await keys.PressAsync("Space");
        await Expect(locked).Not.ToBeCheckedAsync();
        await Expect(Box("Pages Read")).ToHaveAccessibleDescriptionAsync("Given by the Readers role");

        // The action beside a ticked box opens its limits.
        await page.Locator("#checkbox-grid-roles input[value='articles:edit']").FocusAsync();
        await keys.TabAsync();
        await keys.AssertFocusNameAsync("Limits of Articles Edit");
        await keys.PressAsync("Enter");
        await Expect(page.Locator("#checkbox-grid-limits")).ToBeVisibleAsync();
        await keys.PressAsync("Escape");
        await Expect(page.Locator("#checkbox-grid-limits")).ToBeHiddenAsync();

        if (mode != RenderMode.Static)
        {
            await Expect(page.Locator("#checkbox-grid-checked")).ToHaveTextAsync("articles:create, articles:edit, articles:read, media:read, pages:publish, pages:read");
        }

        foreach (string density in new[] { "comfortable", "compact" })
        {
            await using GalleryPage narrow = await gallery.OpenAsync(mode, "checkbox-grid", new GalleryOptions
            {
                Width = 320, Height = 640, Density = density, Direction = "rtl",
            });
            ILocator scroller = narrow.Page.Locator("#checkbox-grid-roles").Locator("xpath=..");
            await Expect(narrow.Page.Locator("#checkbox-grid-roles input[aria-label='All in Read']")).ToBeVisibleAsync();
            // The column of types stays at the start edge, the right in this direction, while the region scrolls.
            bool sticky = await scroller.EvaluateAsync<bool>("""
                region => {
                  const head = region.querySelector('tbody th');
                  const before = head.getBoundingClientRect().right;
                  region.scrollLeft = -region.scrollWidth;
                  return region.scrollWidth > region.clientWidth && Math.abs(head.getBoundingClientRect().right - before) < 1;
                }
                """);
            Assert.True(sticky);
            await Wcag.AssertNoHorizontalScrollAsync(narrow.Page);
            await Wcag.AssertTargetSizesAsync(narrow.Page);
        }
    }

    [Theory]
    [ModeData]
    public async Task NativeResetOfABoundGridShowsTheBoxesTheHostHolds(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "checkbox-grid");
        IPage page = sample.Page;
        ILocator grid = page.GetByRole(AriaRole.Table, new() { Name = Grid, Exact = true });
        ILocator Box(string name) => grid.GetByRole(AriaRole.Checkbox, new() { Name = name, Exact = true });
        const string Held = "articles:create, articles:edit, articles:read, comments:edit, pages:publish, pages:read";
        const string Posted = "articles:read,articles:create,articles:edit,pages:read,pages:publish";
        bool interactive = mode != RenderMode.Static;

        await Expect(Box("All in Comments")).ToBeVisibleAsync();
        await Box("Comments Edit").CheckAsync();
        await Expect(Box("All in Comments")).ToHaveJSPropertyAsync("indeterminate", true);
        if (interactive)
        {
            await Expect(page.Locator("#checkbox-grid-checked")).ToHaveTextAsync(Held);
        }

        ILocator form = page.Locator("#checkbox-grid-roles").Locator("xpath=ancestor::form");
        foreach (bool cancel in new[] { true, false })
        {
            await form.EvaluateAsync("""
                async (form, cancel) => {
                  if (cancel) form.addEventListener('reset', event => event.preventDefault(), { once: true });
                  form.reset();
                  await new Promise(resolve => setTimeout(resolve, 0));
                }
                """, cancel);
            // A cancelled reset changes nothing; the host keeps a bound grid, and a static one goes back to what it rendered.
            bool kept = cancel || interactive;
            await Expect(Box("Comments Edit")).ToBeCheckedAsync(new() { Checked = kept });
            await Expect(Box("All in Comments")).ToHaveJSPropertyAsync("indeterminate", kept);
            await Expect(Box("All in Edit")).ToHaveJSPropertyAsync("indeterminate", true);
            Assert.Equal(kept ? $"{Posted},comments:edit" : Posted,
                await form.EvaluateAsync<string>("form => String(new FormData(form).getAll('grants'))"));
            Assert.Equal(interactive || !cancel, await grid.EvaluateAsync<bool>("""
                grid => [...grid.querySelectorAll('[data-fl-grid-checked]')].every(box => box.checked === (box.getAttribute('data-fl-grid-checked') === 'true'))
                """));
            if (interactive)
            {
                await Expect(page.Locator("#checkbox-grid-checked")).ToHaveTextAsync(Held);
            }
        }
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithNoScriptEachBoxPostsAndTheBoxesThatTickAllStayHidden(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/checkbox-grid?dir=rtl");
        Assert.True((await page.GotoAsync(address.AbsoluteUri))?.Ok);
        ILocator grid = page.GetByRole(AriaRole.Table, new() { Name = Grid, Exact = true });

        await Expect(grid.Locator("input[data-fl-grid-all]").First).ToBeHiddenAsync();
        ILocator settings = page.Locator("#checkbox-grid-tick-all-grid tbody tr").Last.Locator("th");
        await Expect(settings.Locator("input")).ToBeHiddenAsync();
        await Expect(settings.Locator("svg.fl-checkbox-grid__lock")).ToBeHiddenAsync();
        await Expect(settings.Locator(".fl-visually-hidden")).ToBeHiddenAsync();
        await Expect(grid.GetByRole(AriaRole.Checkbox, new() { Name = "Articles Read", Exact = true })).ToBeCheckedAsync();
        await grid.GetByRole(AriaRole.Checkbox, new() { Name = "Articles Read", Exact = true }).UncheckAsync();
        await grid.GetByRole(AriaRole.Checkbox, new() { Name = "Comments Edit", Exact = true }).CheckAsync();

        IResponse posted = await page.RunAndWaitForResponseAsync(() => page.GetByRole(AriaRole.Button, new() { Name = "Save permissions" }).ClickAsync(),
            response => response.Request.IsNavigationRequest && response.Request.Method == "POST");
        Assert.True(posted.Ok);
        Assert.Contains("grants=comments%3Aedit", posted.Request.PostData, StringComparison.Ordinal);
        Assert.Contains("grants=pages%3Apublish", posted.Request.PostData, StringComparison.Ordinal);
        Assert.DoesNotContain("articles%3Aread", posted.Request.PostData, StringComparison.Ordinal);
        await Expect(page.Locator("#checkbox-grid-received")).ToHaveTextAsync("articles:create, articles:edit, pages:read, pages:publish, comments:edit");
        await Expect(grid.GetByRole(AriaRole.Checkbox, new() { Name = "Comments Edit", Exact = true })).ToBeCheckedAsync();
    }

    [Theory]
    [ModeData]
    public async Task AHeadBoxWithNothingToTickSaysWhyAndTheHostHearsWhichOneWasUsed(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "checkbox-grid");
        IPage page = sample.Page;
        ILocator grid = page.GetByRole(AriaRole.Table, new() { Name = "Permissions of the Reviewers role", Exact = true });
        ILocator Box(string name) => grid.GetByRole(AriaRole.Checkbox, new() { Name = name, Exact = true });
        KeyboardDriver keys = page.Keys();
        async Task AssertReportAsync(string text)
        {
            if (mode != RenderMode.Static)
            {
                await Expect(page.Locator("#checkbox-grid-tick-all-report")).ToHaveTextAsync(text);
            }
        }

        ILocator settings = Box("All in Settings");
        await Expect(settings).ToBeVisibleAsync();
        await Expect(grid.Locator("th svg.fl-checkbox-grid__lock")).ToBeVisibleAsync();

        // The tick-all of Media changes Read alone, and is still told from a click on Read.
        await Box("All in Media").FocusAsync();
        await keys.PressAsync("Space");
        await Expect(Box("Media Read")).ToBeCheckedAsync();
        await Expect(Box("Media Edit")).Not.ToBeCheckedAsync();
        await AssertReportAsync("Media ticked, 2 left out");

        // The box of Settings is a Tab stop that says why, and neither Space nor a click changes a box.
        await Box("Media Delete").FocusAsync();
        await keys.TabAsync();
        await Expect(settings).ToBeFocusedAsync();
        await Expect(settings).ToHaveAccessibleDescriptionAsync("You hold none of these permissions, so tick them one by one");
        await grid.EvaluateAsync("grid => { grid.changes = 0; grid.addEventListener('change', () => grid.changes++); }");
        await keys.PressAsync("Space");
        await settings.ClickAsync(new() { Force = true });
        await Expect(settings).Not.ToBeCheckedAsync();
        await Expect(settings).ToHaveJSPropertyAsync("indeterminate", false);
        await Expect(Box("Settings Read")).ToBeCheckedAsync();
        await Expect(Box("Settings Edit")).Not.ToBeCheckedAsync();
        await Expect(Box("Settings Delete")).Not.ToBeCheckedAsync();
        Assert.Equal(0, await grid.EvaluateAsync<int>("grid => grid.changes"));
        await AssertReportAsync("Media ticked, 2 left out");

        await Box("Media Read").ClickAsync();
        await Expect(Box("Media Read")).Not.ToBeCheckedAsync();
        await AssertReportAsync("none");
        await Box("All in Read").ClickAsync();
        await Expect(Box("Media Read")).ToBeCheckedAsync();
        await Expect(Box("All in Read")).ToBeCheckedAsync();
        await AssertReportAsync("Read ticked, 1 left out");
        await Box("All in Read").ClickAsync();
        await Expect(Box("Articles Read")).Not.ToBeCheckedAsync();
        await Expect(Box("Settings Read")).ToBeCheckedAsync();
        await AssertReportAsync("Read cleared, 1 left out");
    }

    [Theory]
    [ModeData]
    public async Task ABoxWithAValueOfItsOwnTicksNothingElseAndTheMarksAreAnnounced(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "checkbox-grid");
        IPage page = sample.Page;
        ILocator grid = page.GetByRole(AriaRole.Table, new() { Name = "Permissions of the Authors role", Exact = true });
        ILocator Box(string name) => grid.GetByRole(AriaRole.Checkbox, new() { Name = name, Exact = true });
        KeyboardDriver keys = page.Keys();

        await Expect(Box("All in Pages")).ToBeVisibleAsync();
        await Expect(Box("All in Articles")).ToBeCheckedAsync();
        await Box("All in Articles").FocusAsync();
        await keys.PressAsync("Space");
        await Expect(Box("All in Articles")).Not.ToBeCheckedAsync();
        await Expect(Box("Articles Delete")).ToBeCheckedAsync();
        await Expect(Box("All in Permissions of the Authors role")).Not.ToBeCheckedAsync();

        // A tickable lock is a box like the others; the text cell has no box and counts for no tick-all.
        ILocator lacked = Box("Articles Delete");
        await Expect(lacked).ToHaveAccessibleDescriptionAsync("You do not hold this permission");
        await lacked.FocusAsync();
        await keys.PressAsync("Space");
        await Expect(lacked).Not.ToBeCheckedAsync();
        await Expect(grid.GetByText("2 grants", new() { Exact = true })).ToBeVisibleAsync();
        await Box("All in Pages").FocusAsync();
        await keys.PressAsync("Space");
        await Expect(Box("Pages Delete")).ToBeCheckedAsync();
        await Expect(Box("All in Pages")).ToBeCheckedAsync();
        await Expect(Box("All in Read")).Not.ToBeCheckedAsync();

        ILocator refused = Box("Pages Read");
        await Expect(refused).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(refused).ToHaveAccessibleDescriptionAsync("The server refused this grant");
    }

    [Theory]
    [ModeData]
    public async Task AHeadBoxCarriesTheMarksOfACellAndABoxTickedAloneLetsItsRowClearAgain(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "checkbox-grid");
        IPage page = sample.Page;
        ILocator grid = page.GetByRole(AriaRole.Table, new() { Name = "Permissions of the Publishers role", Exact = true });
        ILocator Box(string name) => grid.GetByRole(AriaRole.Checkbox, new() { Name = name, Exact = true });
        KeyboardDriver keys = page.Keys();

        await Expect(Box("All in Media")).ToBeVisibleAsync();
        await Expect(Box("All in Articles")).ToHaveAccessibleDescriptionAsync("Given by the Editors role");
        await Expect(Box("All in Pages")).ToHaveAccessibleDescriptionAsync("You do not hold this permission");
        ILocator corner = Box("All in Permissions of the Publishers role");
        await Expect(corner).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(corner).ToHaveAccessibleDescriptionAsync("The server refused this grant");
        await Expect(grid.Locator("thead").GetByText("2 grants", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(grid.Locator("th svg.fl-checkbox-grid__lock")).ToHaveCountAsync(3);

        // A locked head box that is not tickable stays a Tab stop, says why, and does not change.
        await grid.GetByRole(AriaRole.Button, new() { Name = "Limits of *:read", Exact = true }).FocusAsync();
        await keys.TabAsync();
        ILocator owner = Box("All in Edit");
        await Expect(owner).ToBeFocusedAsync();
        await Expect(owner).ToHaveAccessibleDescriptionAsync("Only an owner can grant this");
        await keys.PressAsync("Space");
        await Expect(owner).Not.ToBeCheckedAsync();

        // The action of a ticked head box follows it in the tab order.
        await Box("All in Articles").FocusAsync();
        await keys.TabAsync();
        await keys.AssertFocusNameAsync("Limits of articles:*");

        // A tickable lock in a header is a Tab stop and ticks.
        await Box("All in Pages").FocusAsync();
        await keys.PressAsync("Space");
        await Expect(Box("All in Pages")).Not.ToBeCheckedAsync();

        // Media Delete is ticked alone: the box of Media is full with Read alone and clears it, leaving Delete as it is.
        ILocator media = Box("All in Media");
        await Expect(media).ToBeCheckedAsync();
        await Expect(media).ToHaveJSPropertyAsync("indeterminate", false);
        await media.FocusAsync();
        await keys.PressAsync("Space");
        await Expect(Box("Media Read")).Not.ToBeCheckedAsync();
        await Expect(Box("Media Delete")).ToBeCheckedAsync();
        await Expect(media).Not.ToBeCheckedAsync();
        await keys.PressAsync("Space");
        await Expect(Box("Media Read")).ToBeCheckedAsync();
        await Expect(Box("Media Delete")).ToHaveAccessibleDescriptionAsync("You do not hold this permission");
        await Box("Media Delete").FocusAsync();
        await keys.PressAsync("Space");
        await Expect(Box("Media Delete")).Not.ToBeCheckedAsync();
        await Expect(media).ToBeCheckedAsync();
        await Expect(Box("All in Delete")).ToHaveJSPropertyAsync("indeterminate", false);
    }
}
