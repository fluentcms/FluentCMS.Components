using System.Threading.Channels;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Layout;

public sealed class DisclosureRoundTripTests(GalleryFixture gallery)
{
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task ScriptlessSsrUsesTheFinalOpenValueAfterAnAsyncHostRender(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/disclosure-quiescence");
        Assert.True((await page.GotoAsync(address.AbsoluteUri))?.Ok);
        await Expect(page.Locator("main")).ToHaveAttributeAsync("data-interactive", "false");
        ILocator details = page.Locator("#disclosure-quiescence");
        Assert.True(await details.EvaluateAsync<bool>("el => el.open"));
        await Expect(details.GetByText("The project access settings are ready.")).ToBeVisibleAsync();
    }

    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task EarlierAcknowledgementsCannotUndoLaterNativeToggles(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenBlankAsync("");
        IPage page = sample.Page;
        var batches = Channel.CreateUnbounded<(IWebSocketRoute Browser, byte[] Bytes)>();
        bool hold = false;
        await page.RouteWebSocketAsync("**/_blazor?*", browser =>
        {
            IWebSocketRoute server = browser.ConnectToServer();
            server.OnMessage(frame =>
            {
                if (frame.Binary is { } bytes)
                {
                    // Forward the handshake and other traffic normally. Hold only Server's DOM edits.
                    if (Volatile.Read(ref hold) && bytes.AsSpan().IndexOf("JS.RenderBatch"u8) >= 0)
                    {
                        batches.Writer.TryWrite((browser, bytes));
                    }
                    else
                    {
                        browser.Send(bytes);
                    }
                }
                else if (frame.Text is { } text)
                {
                    browser.Send(text);
                }
            });
        });

        Uri address = new(gallery.BaseAddress, $"{mode.Segment()}/disclosure");
        Assert.True((await page.GotoAsync(address.AbsoluteUri))?.Ok);
        await Expect(page.Locator("main")).ToHaveAttributeAsync("data-interactive", "true", new() { Timeout = 30_000 });
        ILocator details = page.Locator("#disclosure-bound");
        ILocator summary = details.Locator(":scope > summary");
        ILocator model = page.Locator("#disclosure-model");
        await Expect(details).ToHaveJSPropertyAsync("open", true);
        await Expect(model).ToHaveTextAsync("Open · Changes: 0 · Host rerenders: 0");
        await RecordTogglesAsync(details);

        Volatile.Write(ref hold, true);
        await summary.PressAsync("Space");
        await ExpectTogglesAsync(page, [false]);
        var first = await TakeBatchAsync();
        await summary.PressAsync("Space");
        await ExpectTogglesAsync(page, [false, true]);
        var second = await TakeBatchAsync();

        first.Browser.Send(first.Bytes);
        await Expect(model).ToHaveTextAsync("Closed · Changes: 1 · Host rerenders: 0");
        Assert.True(await details.EvaluateAsync<bool>("el => el.open"), "The close acknowledgement overwrote a newer native open.");

        await summary.PressAsync("Space");
        await ExpectTogglesAsync(page, [false, true, false]);
        var third = await TakeBatchAsync();

        second.Browser.Send(second.Bytes);
        await Expect(model).ToHaveTextAsync("Open · Changes: 2 · Host rerenders: 0");
        Assert.False(await details.EvaluateAsync<bool>("el => el.open"), "The open acknowledgement overwrote a newer native close.");

        Volatile.Write(ref hold, false);
        third.Browser.Send(third.Bytes);
        await Expect(model).ToHaveTextAsync("Closed · Changes: 3 · Host rerenders: 0");
        await Expect(details).ToHaveJSPropertyAsync("open", false);
        await ExpectTogglesAsync(page, [false, true, false]);

        Task<(IWebSocketRoute Browser, byte[] Bytes)> TakeBatchAsync() => batches.Reader
            .ReadAsync(TestContext.Current.CancellationToken).AsTask().WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }

    private static async Task ExpectTogglesAsync(IPage page, bool[] expected)
    {
        await page.WaitForFunctionAsync("count => window.disclosureToggles.length >= count", expected.Length, new() { Timeout = 5000 });
        Assert.Equal(expected, await page.EvaluateAsync<bool[]>("window.disclosureToggles"));
    }

    private static async Task RecordTogglesAsync(ILocator details) => await details.EvaluateAsync("""
        details => {
          window.disclosureToggles = [];
          details.addEventListener('toggle', () => window.disclosureToggles.push(details.open));
        }
        """);

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task RebindingToTheHostReconcilesAChangeMadeWhileUncontrolled(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "disclosure");
        IPage page = sample.Page;
        ILocator details = page.Locator("#disclosure-bound");
        ILocator summary = details.Locator(":scope > summary");
        ILocator model = page.Locator("#disclosure-model");
        ILocator binding = page.Locator("#disclosure-binding");
        await details.EvaluateAsync("el => { window.retainedDisclosure = el; }");

        await summary.PressAsync("Space");
        await Expect(model).ToHaveTextAsync("Closed · Changes: 1 · Host rerenders: 0");
        await summary.PressAsync("Enter");
        await Expect(model).ToHaveTextAsync("Open · Changes: 2 · Host rerenders: 0");
        await binding.ClickAsync();
        await Expect(binding).ToHaveTextAsync("Bind to host");
        Assert.Null(await details.GetAttributeAsync("data-fl-disclosure-open"));

        await RecordTogglesAsync(details);
        await summary.PressAsync("Space");
        await ExpectTogglesAsync(page, [false]);
        await Expect(details).ToHaveJSPropertyAsync("open", false);
        await Expect(model).ToHaveTextAsync("Open · Changes: 2 · Host rerenders: 0");

        await binding.ClickAsync();
        await Expect(binding).ToHaveTextAsync("Release binding");
        await Expect(details).ToHaveJSPropertyAsync("open", true);
        await ExpectTogglesAsync(page, [false, true]);
        await Expect(model).ToHaveTextAsync("Open · Changes: 2 · Host rerenders: 0");
        Assert.True(await details.EvaluateAsync<bool>("el => el === window.retainedDisclosure"));

        await summary.PressAsync("Space");
        await Expect(model).ToHaveTextAsync("Closed · Changes: 3 · Host rerenders: 0");
        await Expect(details).ToHaveJSPropertyAsync("open", false);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task AsynchronousCallerDecidesInOrderAndCanRejectTheLatestRequest(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "disclosure");
        IPage page = sample.Page;
        ILocator details = page.Locator("#disclosure-bound");
        ILocator summary = details.Locator(":scope > summary");
        ILocator pending = page.Locator("#disclosure-pending");
        ILocator model = page.Locator("#disclosure-model");

        await page.Locator("#disclosure-pause").ClickAsync();
        await Expect(page.Locator("#disclosure-pause")).ToHaveAttributeAsync("aria-pressed", "true");
        await RecordTogglesAsync(details);
        await summary.PressAsync("Space");
        await Expect(pending).ToHaveTextAsync("Asked to close");
        await Expect(details).ToHaveJSPropertyAsync("open", false);

        await summary.PressAsync("Space");
        await Expect(details).ToHaveJSPropertyAsync("open", true);
        await ExpectTogglesAsync(page, [false, true]);
        await Expect(model).ToHaveTextAsync("Open · Changes: 1 · Host rerenders: 0");
        await page.Locator("#disclosure-resolve").ClickAsync();
        await Expect(pending).ToHaveTextAsync("Asked to open");
        await Expect(model).ToHaveTextAsync("Closed · Changes: 2 · Host rerenders: 0");
        Assert.True(await details.EvaluateAsync<bool>("el => el.open"), "Finishing the first request must not regress the native state.");

        await page.Locator("#disclosure-reject").ClickAsync();
        await Expect(page.Locator("#disclosure-reject")).ToHaveTextAsync("Accept changes");
        await page.Locator("#disclosure-resolve").ClickAsync();
        await Expect(pending).ToHaveTextAsync("No pending change");
        await Expect(details).ToHaveJSPropertyAsync("open", false);
        await Expect(model).ToHaveTextAsync("Closed · Changes: 2 · Host rerenders: 0");

        await page.Locator("#disclosure-set-open").ClickAsync();
        await Expect(details).ToHaveJSPropertyAsync("open", true);
        await page.Locator("#disclosure-rerender").ClickAsync();
        await Expect(model).ToHaveTextAsync("Open · Changes: 2 · Host rerenders: 1");
        await Expect(pending).ToHaveTextAsync("No pending change");
    }
}
