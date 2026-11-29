using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Layout;

public sealed class DisclosureTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithNoJavaScriptKeyboardTogglesNativeGroupAndReachesIndependentAction(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/disclosure");
        Assert.True((await page.GotoAsync(address.AbsoluteUri))?.Ok);
        await Expect(page.Locator("main")).ToHaveAttributeAsync("data-interactive", "false");

        const string webhook = "#disclosure-webhook";
        ILocator details = page.Locator(webhook);
        KeyboardDriver keys = page.Keys();
        await keys.StartAtTopAsync();
        await keys.TabToAsync($"{webhook} summary");
        await keys.AssertFocusNameAsync("Webhook for new files");
        await Expect(details.Locator(".fl-disclosure__content")).ToBeHiddenAsync();
        await keys.PressAsync("Enter");
        await Expect(details.Locator(".fl-disclosure__content")).ToBeVisibleAsync();
        await keys.AssertFocusAsync($"{webhook} summary");
        await keys.PressAsync("Space");
        await Expect(details.Locator(".fl-disclosure__content")).ToBeHiddenAsync();
        await keys.TabAsync();
        await keys.AssertFocusAsync("#disclosure-webhook-test");
        await keys.PressAsync("Enter");
        Assert.False(await details.EvaluateAsync<bool>("el => el.open"));

        ILocator first = page.Locator("#disclosure-general");
        ILocator second = page.Locator("#disclosure-access");
        await keys.TabToAsync("#disclosure-general summary");
        Assert.True(await first.EvaluateAsync<bool>("el => el.open"));
        await keys.TabAsync();
        await keys.AssertFocusAsync("#disclosure-access summary");
        await keys.PressAsync("Space");
        Assert.False(await first.EvaluateAsync<bool>("el => el.open"));
        Assert.True(await second.EvaluateAsync<bool>("el => el.open"));
        await keys.PressAsync("Enter");
        Assert.False(await second.EvaluateAsync<bool>("el => el.open"));
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task NativeStateFollowsAcceptedAndRejectedChangesAndHostRenders(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "disclosure");
        await CheckBindingAsync(sample.Page);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task AuthoredNestedDisclosureOnlyNotifiesItsOwnCaller(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "disclosure");
        await CheckNestedAsync(sample.Page);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task GroupReportsExactlyOneChangeForEachNativeMemberAndActionDoesNotToggle(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "disclosure");
        IPage page = sample.Page;
        ILocator first = page.Locator("#disclosure-general");
        ILocator second = page.Locator("#disclosure-access");
        ILocator group = page.Locator("#disclosure-group-model");
        await Expect(group).ToHaveTextAsync("General open (0) · Access closed (0)");

        await second.Locator("summary").PressAsync("Enter");
        await Expect(first).ToHaveJSPropertyAsync("open", false);
        await Expect(second).ToHaveJSPropertyAsync("open", true);
        await Expect(group).ToHaveTextAsync("General closed (1) · Access open (1)");

        await page.Locator("#disclosure-select-general").ClickAsync();
        await Expect(first).ToHaveJSPropertyAsync("open", true);
        await Expect(second).ToHaveJSPropertyAsync("open", false);
        await Expect(group).ToHaveTextAsync("General open (1) · Access closed (1)");

        await page.Locator("#disclosure-webhook-test").PressAsync("Space");
        await Expect(page.Locator("#disclosure-webhook-result")).ToHaveTextAsync("1 test run");
        await Expect(page.Locator("#disclosure-webhook")).ToHaveJSPropertyAsync("open", false);
        await Expect(page.Locator("#disclosure-webhook-test")).ToBeFocusedAsync();
        await Expect(group).ToHaveTextAsync("General open (1) · Access closed (1)");
    }

    [Fact(Explicit = true)]
    public async Task PublishedStandaloneRegistersTypedEvent()
    {
        string address = Environment.GetEnvironmentVariable("FLUENTCMS_PUBLISHED_URL")
            ?? throw new InvalidOperationException("Set FLUENTCMS_PUBLISHED_URL to the served standalone wwwroot.");
        await using GalleryPage sample = await gallery.OpenBlankAsync("");
        IPage page = sample.Page;
        await page.GotoAsync(address);
        await page.GetByRole(AriaRole.Navigation, new() { Name = "Pages" }).GetByRole(AriaRole.Link, new() { Name = "Disclosure" }).ClickAsync();
        await Expect(page.Locator("main")).ToHaveAttributeAsync("data-interactive", "true");
        await CheckNestedAsync(page);
        await CheckBindingAsync(page, initialHostRenders: 1);
    }

    private static async Task CheckNestedAsync(IPage page)
    {
        ILocator outer = page.Locator("#disclosure-bound");
        ILocator inner = outer.Locator(":scope > .fl-disclosure__content > #disclosure-nested");
        ILocator summary = inner.Locator(":scope > summary");
        ILocator outerModel = page.Locator("#disclosure-model");
        ILocator innerModel = page.Locator("#disclosure-nested-model");
        const string before = "Open · Changes: 0 · Host rerenders: 0";
        await Expect(outerModel).ToHaveTextAsync(before);
        await Expect(outer).ToHaveJSPropertyAsync("open", true);
        await Expect(innerModel).ToHaveTextAsync("Closed · Changes: 0");
        await Expect(inner).ToHaveJSPropertyAsync("open", false);

        await summary.PressAsync("Enter");
        await Expect(innerModel).ToHaveTextAsync("Open · Changes: 1");
        await Expect(inner).ToHaveJSPropertyAsync("open", true);
        await Expect(outerModel).ToHaveTextAsync(before);
        await Expect(outer).ToHaveJSPropertyAsync("open", true);

        await summary.PressAsync("Space");
        await Expect(innerModel).ToHaveTextAsync("Closed · Changes: 2");
        await Expect(inner).ToHaveJSPropertyAsync("open", false);
        await Expect(summary).ToBeFocusedAsync();

        await page.Locator("#disclosure-rerender").ClickAsync();
        await Expect(outerModel).ToHaveTextAsync("Open · Changes: 0 · Host rerenders: 1");
        await Expect(outer).ToHaveJSPropertyAsync("open", true);
        await Expect(innerModel).ToHaveTextAsync("Closed · Changes: 2");
    }

    private static async Task CheckBindingAsync(IPage page, int initialHostRenders = 0)
    {
        ILocator details = page.Locator("#disclosure-bound");
        ILocator summary = details.Locator(":scope > summary");
        ILocator model = page.Locator("#disclosure-model");
        await details.EvaluateAsync("el => { window.retainedDisclosure = el; }");
        await Expect(details).ToHaveJSPropertyAsync("open", true);
        await Expect(model).ToHaveTextAsync(Status("Open", 0, 0));

        await summary.PressAsync("Space");
        await Expect(details).ToHaveJSPropertyAsync("open", false);
        await Expect(model).ToHaveTextAsync(Status("Closed", 1, 0));
        await page.Locator("#disclosure-rerender").ClickAsync();
        await Expect(details).ToHaveJSPropertyAsync("open", false);
        await Expect(model).ToHaveTextAsync(Status("Closed", 1, 1));

        await summary.PressAsync("Enter");
        await Expect(model).ToHaveTextAsync(Status("Open", 2, 1));
        await Expect(details).ToHaveJSPropertyAsync("open", true);
        await page.Locator("#disclosure-set-closed").ClickAsync();
        await Expect(details).ToHaveJSPropertyAsync("open", false);
        await Expect(model).ToHaveTextAsync(Status("Closed", 2, 1));

        await page.Locator("#disclosure-reject").ClickAsync();
        await Expect(page.Locator("#disclosure-reject")).ToHaveTextAsync("Accept changes");
        await summary.PressAsync("Enter");
        await Expect(model).ToHaveTextAsync(Status("Closed", 3, 1));
        await Expect(details).ToHaveJSPropertyAsync("open", false);
        await page.Locator("#disclosure-set-open").ClickAsync();
        await Expect(details).ToHaveJSPropertyAsync("open", true);
        await Expect(model).ToHaveTextAsync(Status("Open", 3, 1));
        await summary.PressAsync("Space");
        await Expect(model).ToHaveTextAsync(Status("Open", 4, 1));
        await Expect(details).ToHaveJSPropertyAsync("open", true);
        await Expect(summary).ToBeFocusedAsync();

        await page.Locator("#disclosure-rerender").ClickAsync();
        await Expect(model).ToHaveTextAsync(Status("Open", 4, 2));
        Assert.True(await details.EvaluateAsync<bool>("el => el === window.retainedDisclosure"));

        string Status(string state, int changes, int rerenders) => $"{state} · Changes: {changes} · Host rerenders: {initialHostRenders + rerenders}";
    }
}
