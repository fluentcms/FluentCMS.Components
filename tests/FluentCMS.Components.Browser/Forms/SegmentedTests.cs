using System.Web;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Forms;

public sealed class SegmentedTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task NoScriptPostRefusesNoChoiceThenSendsExactlyOneValue(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/segmented?dir=rtl&density=compact");
        Assert.True((await page.GotoAsync(address.AbsoluteUri))?.Ok);
        ILocator group = page.Locator("#form").GetByRole(AriaRole.Radiogroup, new() { Name = "Report period", Exact = true });
        await Expect(group.GetByRole(AriaRole.Radio)).ToHaveCountAsync(3);

        var posted = await SubmitAsync(page);
        Assert.Null(posted.GetValues("Report.Period"));
        group = page.Locator("#form").GetByRole(AriaRole.Radiogroup, new() { Name = "Report period", Exact = true });
        await Expect(group).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(group).ToHaveAttributeAsync("aria-required", "true");
        await Expect(group).ToHaveAccessibleDescriptionAsync("Choose a report period. The weeks of the chart.");
        await Expect(page.Locator("#segmented-saved")).ToHaveCountAsync(0);

        await group.GetByRole(AriaRole.Radio, new() { Name = "12 weeks", Exact = true }).CheckAsync();
        posted = await SubmitAsync(page);
        Assert.Equal(["12"], posted.GetValues("Report.Period") ?? []);
        Assert.DoesNotContain(posted.AllKeys, key => key is not ("_handler" or "__RequestVerificationToken" or "Report.Period"));
        await Expect(page.Locator("#segmented-saved")).ToHaveTextAsync("Saved. Report period 12 weeks.");
        group = page.Locator("#form").GetByRole(AriaRole.Radiogroup, new() { Name = "Report period", Exact = true });
        await Expect(group.GetByRole(AriaRole.Radio, new() { Name = "12 weeks" })).ToBeCheckedAsync();
        await Expect(group).Not.ToHaveAttributeAsync("aria-invalid", "true");
    }

    [Theory]
    [ModeData]
    public async Task TabEntersOnTheChoiceAndTheArrowsSkipDisabledChoices(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "segmented", new GalleryOptions { Direction = "rtl" });
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        KeyboardDriver keys = page.Keys();
        ILocator output = page.Locator("#segmented-bound-value");
        await page.Locator("#segmented-view input:checked").FocusAsync();
        await keys.TabToAsync("#segmented-bound input", maxPresses: 80);
        await keys.AssertFocusAsync("#segmented-bound input[value='day']:checked");
        await keys.AssertFocusNameAsync("Day");

        async Task ExpectChoiceAsync(string value)
        {
            await keys.AssertFocusAsync($"#segmented-bound input[value='{value}']:checked");
            await Expect(page.Locator("#segmented-bound input:checked")).ToHaveCountAsync(1);
            await Expect(output).ToHaveTextAsync(mode.IsInteractive() ? value : "day");
        }

        await keys.PressAsync("ArrowDown");
        await Expect(page.Locator("#segmented-bound input[value='week']")).ToBeDisabledAsync();
        await ExpectChoiceAsync("month");
        await keys.PressAsync("ArrowDown");
        await ExpectChoiceAsync("year");

        // At either end the arrow keys do what the same browser does for plain radios: some wrap, some stop.
        (string afterLast, string afterFirst) = await PlainRadioBoundariesAsync(page);
        await keys.PressAsync("ArrowDown");
        await ExpectChoiceAsync(afterLast);
        if (afterLast == "year")
        {
            await keys.PressAsync("ArrowUp");
            await ExpectChoiceAsync("month");
            await keys.PressAsync("ArrowUp");
            await ExpectChoiceAsync("day");
        }
        await keys.PressAsync("ArrowUp");
        await ExpectChoiceAsync(afterFirst);

        await keys.TabAsync();
        await keys.AssertFocusAsync("#segmented-bound-month");
    }

    // The same choices as the bound example, as plain HTML radios in the same document and direction, outside
    // the Blazor root. Returns the value the browser moves to with ArrowDown from the last enabled radio and with
    // ArrowUp from the first, and checks that it skips the disabled one and keeps exactly one checked.
    private static readonly string[] EnabledChoices = ["day", "month", "year"];
    private static readonly string[] Ends = ["day", "year"];

    private static async Task<(string AfterLast, string AfterFirst)> PlainRadioBoundariesAsync(IPage page)
    {
        IElementHandle? previous = await page.EvaluateHandleAsync("() => document.activeElement") as IElementHandle;
        await page.EvaluateAsync("""
            () => {
              const form = document.createElement('form');
              form.id = 'plain-radios';
              for (const [value, disabled] of [['day', false], ['week', true], ['month', false], ['year', false]]) {
                const input = Object.assign(document.createElement('input'), { type: 'radio', name: 'plain-period', value, disabled });
                form.append(input);
              }
              document.body.append(form);
            }
            """);
        async Task<string> FromAsync(string value, string key)
        {
            await page.Locator($"#plain-radios input[value='{value}']").EvaluateAsync("el => { el.checked = true; el.focus(); }");
            await page.Keyboard.PressAsync(key);
            string[] state = await page.EvaluateAsync<string[]>("""
                () => [document.activeElement.value, ...[...document.querySelectorAll('#plain-radios :checked')].map(el => el.value)]
                """);
            Assert.Equal(2, state.Length);
            Assert.Equal(state[0], state[1]);
            Assert.Contains(state[0], EnabledChoices);
            return state[0];
        }

        try
        {
            Assert.Equal("month", await FromAsync("day", "ArrowDown"));
            string afterLast = await FromAsync("year", "ArrowDown");
            string afterFirst = await FromAsync("day", "ArrowUp");
            Assert.Contains(afterLast, Ends);
            Assert.Contains(afterFirst, Ends);
            return (afterLast, afterFirst);
        }
        finally
        {
            await page.EvaluateAsync("() => document.querySelector('#plain-radios').remove()");
            if (previous is not null)
            {
                await previous.EvaluateAsync("el => el.focus()");
            }
        }
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task AHostChangeMovesTheSelectionAndKeepsTheIds(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "segmented");
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        ILocator radios = page.Locator("#segmented-bound input");
        string[] before = await radios.EvaluateAllAsync<string[]>("els => els.map(el => el.id)");
        await page.Locator("#segmented-bound input[value='year']").CheckAsync();
        await Expect(page.Locator("#segmented-bound-value")).ToHaveTextAsync("year");

        await page.Locator("#segmented-bound-month").ClickAsync();
        await Expect(page.Locator("#segmented-bound-value")).ToHaveTextAsync("month");
        await Expect(page.Locator("#segmented-bound input[value='month']")).ToBeCheckedAsync();
        await Expect(page.Locator("#segmented-bound input:checked")).ToHaveCountAsync(1);
        Assert.Equal(before, await radios.EvaluateAllAsync<string[]>("els => els.map(el => el.id)"));
        Assert.All(before, id => Assert.Matches("^segmented-bound__choice-[0-9a-f]+$", id));
    }

    // The hidden part of a label is in the name of its radio and takes no room: an item with one is as wide as its
    // label shows.
    [Theory]
    [ModeData]
    public async Task AHiddenPartOfALabelIsReadAndNotShown(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "segmented");
        IPage page = sample.Page;
        ILocator width = page.GetByRole(AriaRole.Radiogroup, new() { Name = "Width", Exact = true });
        await Expect(width.GetByRole(AriaRole.Radio, new() { Name = "Phone (390 pixels)", Exact = true })).ToBeCheckedAsync();
        await Expect(width.GetByRole(AriaRole.Radio, new() { Name = "Tablet (820 pixels)", Exact = true })).Not.ToBeCheckedAsync();
        await Expect(width.GetByRole(AriaRole.Radio, new() { Name = "Full width", Exact = true })).ToBeVisibleAsync();
        string[] faults = await page.Locator("#segmented-width .fl-segmented__label").EvaluateAllAsync<string[]>("""
            labels => labels.flatMap(label => {
              const hidden = label.querySelector('.fl-visually-hidden');
              if (!hidden) return [];
              const range = document.createRange();
              range.selectNodeContents(label.firstChild);
              const shown = range.getBoundingClientRect().width;
              return label.getBoundingClientRect().width > shown + 1 ? [`${label.textContent} takes ${label.getBoundingClientRect().width}px for ${shown}px of text`] : [];
            })
            """);
        Assert.True(faults.Length == 0, string.Join("; ", faults));

        await width.GetByRole(AriaRole.Radio, new() { Name = "Tablet (820 pixels)", Exact = true }).CheckAsync();
        await Expect(width.GetByRole(AriaRole.Radio, new() { Name = "Tablet (820 pixels)", Exact = true })).ToBeCheckedAsync();
    }

    [Theory]
    [ModeData]
    public async Task IconOnlyAndCountedChoicesAreNamedAndShowTheirSelectionInRtl(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "segmented", new GalleryOptions { Direction = "rtl", Theme = "dark" });
        IPage page = sample.Page;
        ILocator view = page.GetByRole(AriaRole.Radiogroup, new() { Name = "View", Exact = true });
        await Expect(view.GetByRole(AriaRole.Radio)).ToHaveCountAsync(3);
        await Expect(view.GetByRole(AriaRole.Radio, new() { Name = "List", Exact = true })).ToBeCheckedAsync();
        await Expect(view.GetByRole(AriaRole.Radio, new() { Name = "Grid", Exact = true })).Not.ToBeCheckedAsync();
        ILocator counted = page.GetByRole(AriaRole.Radiogroup, new() { Name = "View with counts", Exact = true });
        await Expect(counted.GetByRole(AriaRole.Radio, new() { Name = "List 128", Exact = true })).ToBeCheckedAsync();
        ILocator status = page.GetByRole(AriaRole.Radiogroup, new() { Name = "Status", Exact = true });
        await Expect(status.GetByRole(AriaRole.Radio, new() { Name = "Open 12", Exact = true })).ToBeCheckedAsync();
        await Expect(status.GetByRole(AriaRole.Radio, new() { Name = "Closed 116", Exact = true })).Not.ToBeCheckedAsync();

        string[] fills = await page.Locator("#segmented-status .fl-segmented__item").EvaluateAllAsync<string[]>("items => items.map(item => getComputedStyle(item).backgroundColor)");
        Assert.Equal(fills[0], fills[2]);
        Assert.NotEqual(fills[0], fills[1]);
        Assert.True(await page.Locator("#segmented-status").EvaluateAsync<bool>("el => { const [a, b] = el.querySelectorAll('.fl-segmented__item'); return a.getBoundingClientRect().left > b.getBoundingClientRect().left; }"),
            "In right to left the first choice should sit at the right.");

        await view.GetByRole(AriaRole.Radio, new() { Name = "Grid", Exact = true }).CheckAsync();
        await Expect(view.GetByRole(AriaRole.Radio, new() { Name = "Grid", Exact = true })).ToBeCheckedAsync();
    }

    [Theory]
    [ModeData]
    public async Task InAFieldTheFieldIsTheOneNamedGroup(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "segmented");
        IPage page = sample.Page;
        ILocator density = page.GetByRole(AriaRole.Radiogroup, new() { Name = "Density", Exact = true });
        await Expect(density).ToHaveClassAsync("fl-field");
        await Expect(density).ToHaveAccessibleDescriptionAsync("How close the rows of a table are to each other.");
        await Expect(page.Locator("#in-a-field [role=radiogroup] [role=radiogroup]")).ToHaveCountAsync(0);
        ILocator plan = page.GetByRole(AriaRole.Radiogroup, new() { Name = "Plan", Exact = true });
        await Expect(plan).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(plan).ToHaveAttributeAsync("aria-required", "true");
        await Expect(plan.Locator("input:checked")).ToHaveCountAsync(0);
        ILocator region = page.GetByRole(AriaRole.Radiogroup, new() { Name = "Region", Exact = true });
        foreach (ILocator radio in await region.GetByRole(AriaRole.Radio).AllAsync())
        {
            await Expect(radio).ToBeDisabledAsync();
        }
        await FieldIdentity.AssertAsync(page);
    }

    [Theory]
    [ModeData]
    public async Task OnlyTheMatrixForcesItsStates(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "segmented");
        IPage page = sample.Page;
        await Expect(page.Locator("[data-force]")).ToHaveCountAsync(6);
        await page.WaitForFunctionAsync("""
            () => {
              const rows = document.querySelectorAll('#segmented-matrix tbody tr:first-child .fl-segmented');
              const last = i => getComputedStyle(rows[i].lastElementChild);
              return last(0).backgroundColor !== last(1).backgroundColor && last(2).outlineStyle !== 'none' && last(1).backgroundColor !== last(3).backgroundColor;
            }
            """);
        Assert.True(await page.Locator("#segmented-status").EvaluateAsync<bool>("""
            el => {
              const item = el.lastElementChild;
              const paint = () => [getComputedStyle(item).backgroundColor, getComputedStyle(item).outlineStyle].join('|');
              const rest = paint();
              el.setAttribute('data-force', 'hover active focus-visible');
              const outside = paint();
              el.removeAttribute('data-force');
              return outside === rest;
            }
            """), "The forced-state stylesheet also affected a group outside the matrix.");
    }

    [Theory]
    [ModeData]
    public async Task ReducedMotionHoldsWhileAChoiceIsPressed(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "segmented", new GalleryOptions { ReducedMotion = true });
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        ILocator grid = page.Locator("#segmented-view input[value='grid']");
        await grid.ScrollIntoViewIfNeededAsync();
        await Wcag.AssertNoMotionAsync(page, async () =>
        {
            await grid.HoverAsync(new() { Force = true });
            await page.Mouse.DownAsync();
            await page.Mouse.UpAsync();
            await Expect(grid).ToBeCheckedAsync();
        });
    }

    [Theory]
    [ModeData(Page = "segmented", Check = PageCheck.Look)]
    public async Task ForcedColoursMarkTheChoiceWithHighlight(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "segmented");
        IPage page = sample.Page;
        await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });
        string[] borders = await page.Locator("#segmented-status .fl-segmented__item").EvaluateAllAsync<string[]>("items => items.map(item => getComputedStyle(item).borderColor)");
        Assert.NotEqual(borders[0], borders[1]);
        Assert.Equal(borders[0], borders[2]);
    }

    private static async Task<System.Collections.Specialized.NameValueCollection> SubmitAsync(IPage page)
    {
        IResponse response = await page.RunAndWaitForResponseAsync(
            () => page.Locator("#segmented-submit").PressAsync("Enter"),
            res => res.Request.IsNavigationRequest && res.Request.Frame == page.MainFrame);
        Assert.True(response.Ok);
        Assert.Equal("POST", response.Request.Method);
        var posted = HttpUtility.ParseQueryString(response.Request.PostData!);
        Assert.Equal("segmented-report", posted["_handler"]);
        return posted;
    }
}
