using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Foundations;

// The standalone page pattern: a page with no shell, one centred column with the brand above the content.
public sealed class StandalonePatternTests(GalleryFixture gallery)
{
    private const string Form = "standalone";
    private const string Message = "standalone/message";

    // The column, the card and the brand, in CSS pixels, with the window and the inline padding of the page.
    private sealed record Layout(float Left, float Top, float Right, float Bottom, float CardWidth, float Rem, float Window, float WindowHeight, float Padding);

    private static async Task<Layout> MeasureAsync(IPage page)
    {
        float[] v = await page.EvaluateAsync<float[]>("""
            () => {
              const main = document.querySelector('main.fl-standalone');
              const brand = main.querySelector('.fl-standalone__brand').getBoundingClientRect();
              const card = main.querySelector('.fl-card').getBoundingClientRect();
              const style = getComputedStyle(main);
              const root = document.documentElement;
              return [Math.min(brand.left, card.left), brand.top, Math.max(brand.right, card.right), card.bottom, card.width,
                parseFloat(getComputedStyle(root).fontSize), root.clientWidth, root.clientHeight,
                parseFloat(style.paddingInlineStart) + parseFloat(style.paddingInlineEnd)];
            }
            """);
        return new Layout(v[0], v[1], v[2], v[3], v[4], v[5], v[6], v[7], v[8]);
    }

    private static void AssertCentred(Layout layout, string what)
    {
        float inline = (layout.Left + layout.Right) / 2 - layout.Window / 2;
        float block = (layout.Top + layout.Bottom) / 2 - layout.WindowHeight / 2;
        Assert.True(Math.Abs(inline) <= 1 && Math.Abs(block) <= 1,
            $"{what}: the column is {inline} px from the centre across and {block} px down ({layout}).");
    }

    // Rows stretched over the window would also put the column in the middle, so the brand and the card must keep
    // the height of their content: each is measured, then measured again at the start of its row.
    private static async Task AssertRowsKeepTheirContentAsync(IPage page, string what)
    {
        float[] v = await page.EvaluateAsync<float[]>("""
            () => {
              const main = document.querySelector('main.fl-standalone');
              const parts = [main.querySelector('.fl-standalone__brand'), main.querySelector('.fl-card')];
              const heights = parts.map(part => part.getBoundingClientRect().height);
              parts.forEach(part => part.style.alignSelf = 'start');
              const natural = parts.map(part => part.getBoundingClientRect().height);
              parts.forEach(part => part.style.alignSelf = '');
              return [heights[0], natural[0], heights[1], natural[1], parseFloat(getComputedStyle(parts[0]).minBlockSize)];
            }
            """);
        Assert.True(v[0] <= v[4] + 4 && Math.Abs(v[0] - v[1]) <= 0.5,
            $"{what}: the brand is {v[0]} px high, {v[1]} px at the start of its row, and a target is {v[4]} px.");
        Assert.True(Math.Abs(v[2] - v[3]) <= 0.5, $"{what}: the card is {v[2]} px high and its content {v[3]} px.");
    }

    // The published site answers an address that is no file with index.html (gallery/wrangler.jsonc), so a nested page opens
    // by its own address, and its relative links still start from the base.
    [Fact(Explicit = true)]
    public async Task PublishedStandaloneOpensANestedPageByItsAddress()
    {
        string address = Environment.GetEnvironmentVariable("FLUENTCMS_PUBLISHED_URL")
            ?? throw new InvalidOperationException("Set FLUENTCMS_PUBLISHED_URL to the served standalone wwwroot.");
        await using GalleryPage sample = await gallery.OpenBlankAsync("");
        IPage page = sample.Page;
        var site = new Uri(address);
        Assert.True((await page.GotoAsync(new Uri(site, Message).AbsoluteUri))?.Ok);
        await Expect(page.Locator("#standalone")).ToHaveAttributeAsync("data-interactive", "true");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Your session has ended");

        await page.Locator("#standalone-back").ClickAsync();
        await Expect(page).ToHaveURLAsync(new Uri(site, "patterns#standalone").AbsoluteUri);
        await Expect(page.Locator("main h1")).ToHaveTextAsync("CSS patterns");
    }

    [Theory]
    [ModeData(Pages = [Form, Message])]
    public async Task TheColumnIsCentredInTheWindowAtItsMeasure(RenderMode mode, string path)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, path);
        IPage page = sample.Page;

        Layout layout = await MeasureAsync(page);
        AssertCentred(layout, path);
        await AssertRowsKeepTheirContentAsync(page, path);
        Assert.Equal(30 * layout.Rem, layout.CardWidth, 0.5f);

        await page.Locator("main.fl-standalone").EvaluateAsync("main => main.classList.add('fl-standalone--wide')");
        layout = await MeasureAsync(page);
        AssertCentred(layout, $"{path}, wide");
        await AssertRowsKeepTheirContentAsync(page, $"{path}, wide");
        Assert.Equal(40 * layout.Rem, layout.CardWidth, 0.5f);
    }

    [Theory]
    [ModeData(Pages = [Form, Message])]
    public async Task ALongWordDoesNotScrollThePageSideways(RenderMode mode, string path)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, path, new() { Width = 320, Height = 640 });
        IPage page = sample.Page;
        await page.Locator(".fl-card__body").EvaluateAsync("""
            body => {
              const text = document.createElement('p');
              text.id = 'standalone-long-word';
              text.textContent = 'https://identity.example.com/connect/authorize/callback?client_id=fluentcms-admin&state=a7f3c9e1b5d2f8a4c6e0b3d7f1a9c5e2';
              body.append(text);
            }
            """);
        Assert.True(await page.Locator("#standalone-long-word").EvaluateAsync<bool>("el => el.textContent.length >= 120 && !el.textContent.includes(' ')"));

        await Wcag.AssertNoHorizontalScrollAsync(page);
        // A flush card clips what overflows it, so the word must also break inside its own box rather than be cut off.
        Assert.True(await page.Locator("#standalone-long-word").EvaluateAsync<bool>("el => el.scrollWidth <= el.clientWidth"),
            $"{path}: the long word does not break inside its paragraph.");
    }

    [Theory]
    [ModeData(Pages = [Form, Message])]
    public async Task At320TheCardTakesTheWidthLessThePaddingAndTheTargetsKeepTheirSize(RenderMode mode, string path)
    {
        foreach (string density in new[] { "comfortable", "compact" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, path, new() { Density = density, Width = 320, Height = 640 });
            IPage page = sample.Page;

            await Wcag.AssertNoHorizontalScrollAsync(page);
            Layout layout = await MeasureAsync(page);
            Assert.Equal(320, layout.Window);
            Assert.True(layout.Padding > 0, $"{density}: the page has no inline padding.");
            Assert.Equal(layout.Window - layout.Padding, layout.CardWidth, 0.5f);
            await Wcag.AssertTargetSizesAsync(page);
        }
    }

    [Theory]
    [ModeData(Pages = [Form, Message])]
    public async Task InALowWindowThePageScrollsFromItsTop(RenderMode mode, string path)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, path, new() { Width = 320, Height = 300 });
        IPage page = sample.Page;

        Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollHeight > innerHeight"), $"{path} does not scroll at 320 by 300.");
        await page.EvaluateAsync("() => scrollTo(0, 0)");
        Assert.True(await InViewAsync(page.Locator(".fl-standalone__brand")), "At the top of the scroll the brand is not fully in view.");

        await page.EvaluateAsync("() => scrollTo(0, document.documentElement.scrollHeight)");
        Assert.True(await InViewAsync(page.Locator("#standalone-back")), "At the end of the scroll the last control is not fully in view.");
    }

    private static Task<bool> InViewAsync(ILocator element) => element.EvaluateAsync<bool>("""
        el => { const r = el.getBoundingClientRect(); return r.top >= 0 && r.left >= 0 && r.bottom <= innerHeight && r.right <= innerWidth; }
        """);

    [Theory]
    [ModeData(Pages = [Form, Message])]
    public async Task DarkCompactAndRightToLeftKeepTheColumnCentredAndTheLogoAtTheStart(RenderMode mode, string path)
    {
        foreach (string direction in new[] { "ltr", "rtl" })
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, path, new() { Theme = "dark", Density = "compact", Direction = direction });
            IPage page = sample.Page;

            AssertCentred(await MeasureAsync(page), $"{path}, {direction}");
            float[] edges = await page.Locator(".fl-standalone__brand").EvaluateAsync<float[]>("""
                brand => {
                  const logo = brand.querySelector('.fl-icon').getBoundingClientRect(), name = brand.querySelector('span').getBoundingClientRect();
                  return [logo.left, logo.right, name.left, name.right];
                }
                """);
            Assert.True(direction == "ltr" ? edges[1] <= edges[2] : edges[0] >= edges[3],
                $"{direction}: the logo spans {edges[0]} to {edges[1]} and the name {edges[2]} to {edges[3]}.");
        }
    }

    [Theory]
    [ModeData(Pages = [Form, Message])]
    public async Task ThePageHasOneHeadingAndPassesAxe(RenderMode mode, string path)
    {
        await Accessibility.AssertNoViolationsAsync(gallery, mode, path);

        await using GalleryPage sample = await gallery.OpenAsync(mode, path);
        IPage page = sample.Page;
        await Expect(page.Locator("h1")).ToHaveCountAsync(1);
        await Expect(page.Locator("main.fl-standalone h1")).ToHaveCountAsync(1);
        await Expect(page.Locator("main")).ToHaveCountAsync(1);

        await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });
        Assert.True(await page.EvaluateAsync<bool>("matchMedia('(forced-colors: active)').matches"));
        await Accessibility.AssertNoViolationsAsync(page);
    }

    [Theory]
    [ModeData]
    public async Task TheTitleOfTheMessageTakesFocusFromAScriptAndIsNoTabStop(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Message);
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator title = page.Locator("h1");

        await Expect(title).ToHaveTextAsync("Your session has ended");
        await Expect(title).ToHaveAttributeAsync("tabindex", "-1");
        await title.EvaluateAsync("h1 => h1.focus()");
        await keys.AssertFocusAsync("h1");

        await keys.TabAsync();
        await keys.AssertFocusAsync("#standalone-sign-in");
        await keys.ShiftTabAsync();
        await keys.AssertFocusAsync("#standalone-brand");
    }

    [Theory]
    [ModeData]
    public async Task TheFormComesBackAndSendsNothingThatIsTyped(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Form, new() { Direction = "rtl" });
        IPage page = sample.Page;

        await page.Locator("#standalone-email").FillAsync("ada@example.com");
        await page.Locator("#standalone-password").FillAsync("a secret of twelve");
        Task<IRequest> submission = page.WaitForRequestAsync(request => request.IsNavigationRequest && request.Url.Contains("/standalone?", StringComparison.Ordinal));
        await page.Locator("#standalone-submit").ClickAsync();
        string sent = (await submission).Url;
        Assert.EndsWith($"/{mode.Segment()}/standalone?dir=rtl", sent, StringComparison.Ordinal);

        await GalleryFixture.WaitUntilReadyAsync(page, mode);
        await Expect(page.Locator("#standalone-email")).ToHaveValueAsync("");
        await Expect(page.Locator("#standalone-password")).ToHaveValueAsync("");
        await Expect(page.Locator("html")).ToHaveAttributeAsync("dir", "rtl");
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task TheFormWorksWithoutJavaScript(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await context.NewPageAsync();
        var address = new Uri(gallery.BaseAddress, $"{mode.Segment()}/{Form}?theme=dark");
        Assert.True((await page.GotoAsync(address.AbsoluteUri))?.Ok);

        await page.GetByLabel("Email").FillAsync("ada@example.com");
        await page.GetByLabel("Password", new() { Exact = true }).FillAsync("a secret of twelve");
        Task<IRequest> submission = page.WaitForRequestAsync(request => request.IsNavigationRequest && request.Url.Contains("/standalone?", StringComparison.Ordinal));
        await page.GetByRole(AriaRole.Button, new() { Name = "Sign in" }).ClickAsync();
        Assert.EndsWith($"/{mode.Segment()}/standalone?theme=dark", (await submission).Url, StringComparison.Ordinal);
        await Expect(page.Locator("h1")).ToHaveTextAsync("Sign in");

        await page.GetByRole(AriaRole.Link, new() { Name = "Back to the gallery" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Uri(gallery.BaseAddress, $"{mode.Segment()}/patterns?theme=dark#standalone").AbsoluteUri);
    }
}
