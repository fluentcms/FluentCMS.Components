using System.Text.Json;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;

namespace FluentCMS.Components.Browser.Visual;

// Opens a route for a capture and proves it is that route, in the appearance asked for and at rest,
// before anything is compared: a baseline of a page that is wrong, half drawn or still moving would
// bless the fault.
internal static class VisualPage
{
    // Animations are taken to their end and the caret is hidden, so a capture does not depend on when it was taken.
    public static LocatorScreenshotOptions OfElement => new()
    {
        Animations = ScreenshotAnimations.Disabled, Caret = ScreenshotCaret.Hide, Scale = ScreenshotScale.Css,
    };

    public static PageScreenshotOptions OfWindow => new()
    {
        Animations = ScreenshotAnimations.Disabled, Caret = ScreenshotCaret.Hide, Scale = ScreenshotScale.Css,
    };

    public static string Name(VisualRoute route, string capture, RenderMode mode, Appearance appearance) =>
        $"{route.Folder}/{capture}.{mode.Segment()}.{appearance.Name}";

    public static async Task<GalleryPage> OpenAsync(GalleryFixture gallery, VisualRoute route, RenderMode mode, Appearance appearance)
    {
        GalleryPage sample = await gallery.OpenAsync(mode, route.Path, appearance.Options);
        try
        {
            if (appearance.ForcedColors)
            {
                await sample.Page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });
            }

            await AssertIsAsync(sample.Page, route, appearance);

            // Where the page is interactive the router gives focus to the heading once the page has started.
            // A capture is taken with focus nowhere, so it waits for that focus and then takes it away.
            if (mode.IsInteractive())
            {
                await sample.Page.WaitForFunctionAsync("() => document.activeElement?.matches('h1')");
            }

            await sample.Page.EvaluateAsync("() => document.activeElement?.blur()");
            return sample;
        }
        catch
        {
            await sample.DisposeAsync();
            throw;
        }
    }

    // The fixture has already checked the response, the render mode, the colour scheme and the direction.
    private static async Task AssertIsAsync(IPage page, VisualRoute route, Appearance appearance)
    {
        await AssertStyledAsync(page);
        string json = await page.EvaluateAsync<string>("""
            async () => {
              await document.fonts.ready;
              await Promise.all([...document.images].map(image => image.complete || new Promise(done => { image.onload = image.onerror = done; })));
              const root = document.documentElement;
              return JSON.stringify({
                heading: document.querySelector('main h1')?.textContent.trim() ?? null,
                theme: root.getAttribute('data-fl-theme'),
                density: root.getAttribute('data-fl-density'),
                direction: root.getAttribute('dir'),
                forced: matchMedia('(forced-colors: active)').matches,
                reduced: matchMedia('(prefers-reduced-motion: reduce)').matches,
                width: innerWidth,
                ratio: devicePixelRatio,
              });
            }
            """);
        JsonElement seen = JsonDocument.Parse(json).RootElement;
        var expected = new Dictionary<string, object?>
        {
            ["heading"] = route.Heading,
            ["theme"] = appearance.Theme,
            ["density"] = appearance.Density,
            ["direction"] = appearance.Direction,
            ["forced"] = appearance.ForcedColors,
            ["reduced"] = true,
            ["width"] = appearance.Width,
            ["ratio"] = 1,
        };
        List<string> wrong = [];
        foreach ((string key, object? value) in expected)
        {
            string actual = seen.GetProperty(key).ToString();
            string wanted = value is bool flag ? (flag ? "True" : "False") : $"{value}";
            if (actual != wanted)
            {
                wrong.Add($"{key} is '{actual}', expected '{wanted}'");
            }
        }

        Assert.True(wrong.Count == 0, $"{page.Url} is not the page to capture: {string.Join("; ", wrong)}.");
    }

    // A page that lost a stylesheet on the way still has its heading and its attributes, and would be
    // captured bare. The browser gives a link whose file did not come a sheet with no rules, or with
    // rules that may not be read. Those of a sheet from another origin may never be read, so only the
    // sheets of the page's own origin are judged; the gallery has no other.
    public static async Task AssertStyledAsync(IPage page)
    {
        string[] lost = await page.EvaluateAsync<string[]>("""
            () => [...document.querySelectorAll('link[rel~="stylesheet"]')]
              .filter(link => !URL.canParse(link.href) || new URL(link.href).origin === location.origin)
              .filter(link => { try { return link.sheet.cssRules.length === 0; } catch { return true; } })
              .map(link => link.href || link.outerHTML)
            """);
        Assert.True(lost.Length == 0, $"{page.Url} is not the page to capture: {string.Join(", ", lost)} did not load.");
    }

    // Makes the window as tall as the page, or as the main region of a shell, so that nothing scrolls:
    // a capture then never has the sticky header of the gallery over it, and a region that scrolls shows whole.
    public static async Task FitHeightAsync(IPage page, int width)
    {
        for (int pass = 0; pass < 3; pass++)
        {
            int[] sizes = await page.EvaluateAsync<int[]>("""
                () => {
                  const main = document.querySelector('.fl-app-shell__main');
                  return [innerHeight, document.documentElement.scrollHeight - innerHeight + (main ? main.scrollHeight - main.clientHeight : 0)];
                }
                """);
            if (sizes[1] <= 0)
            {
                return;
            }

            await page.SetViewportSizeAsync(width, sizes[0] + sizes[1]);
        }
    }

    // Puts the corner of an element on a whole pixel, by moving the main region by the fraction that is
    // left. Text above a demo wraps by fractions of a pixel, and the browser draws an edge that starts at
    // a fraction differently, so without this a capture would change with every line added above it.
    public static async Task SnapAsync(ILocator element)
    {
        bool snapped = await element.EvaluateAsync<bool>("""
            element => {
              const main = document.querySelector('main');
              const fraction = value => value - Math.floor(value);
              for (let pass = 0; pass < 2; pass++) {
                const box = element.getBoundingClientRect();
                if (fraction(box.left) === 0 && fraction(box.top) === 0) return true;
                const style = getComputedStyle(main);
                if (style.position === 'static') main.style.position = 'relative';
                main.style.left = `${(parseFloat(style.left) || 0) - fraction(box.left)}px`;
                main.style.top = `${(parseFloat(style.top) || 0) - fraction(box.top)}px`;
              }
              const box = element.getBoundingClientRect();
              return fraction(box.left) === 0 && fraction(box.top) === 0;
            }
            """);
        Assert.True(snapped, $"{element} could not be put on a whole pixel.");
    }

    // Has an element drawn again, by itself and for where it is now, after SnapAsync has moved it. The
    // browser draws the page in tiles and draws a curve that a tile cuts a little differently, so an icon
    // would change with the whole pixels above its demo: in a layer of its own the tiles start at the
    // element. And a sticky box, which is a layer already, is not drawn again when it moves by a
    // fraction, so it would stay as it was drawn where the page first put it: the boxes of the element
    // are made anew.
    public static Task RedrawAloneAsync(ILocator element) => element.EvaluateAsync("""
        element => {
          element.style.willChange = 'opacity';
          const display = element.style.display;
          element.style.display = 'none';
          element.getBoundingClientRect();
          element.style.display = display;
        }
        """);

    // Waits until two captures of the window in a row are the same.
    public static async Task SettleAsync(IPage page)
    {
        byte[] last = await page.ScreenshotAsync(OfWindow);
        for (int attempt = 0; attempt < 20; attempt++)
        {
            await page.WaitForTimeoutAsync(100);
            byte[] next = await page.ScreenshotAsync(OfWindow);
            if (next.AsSpan().SequenceEqual(last))
            {
                return;
            }

            last = next;
        }

        Assert.Fail($"{page.Url} was still changing after two seconds, so a capture of it would not repeat.");
    }
}
