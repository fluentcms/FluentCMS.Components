using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;

namespace FluentCMS.Components.Browser.Visual;

// Captures one route in one mode and appearance, in the framing the inventory gives it, and holds
// every capture against its baseline.
internal static class RouteCapture
{
    public static async Task AssertAsync(GalleryFixture gallery, string path, RenderMode mode, string look)
    {
        VisualRoute route = VisualInventory.Route(path);
        Appearance appearance = Appearance.Named(look);
        await using Snapshots snapshots = new(gallery);
        await using GalleryPage sample = await VisualPage.OpenAsync(gallery, route, mode, appearance);
        IPage page = sample.Page;

        if (route.Framing is Framing.Window or Framing.Screen)
        {
            // The window as a person meets it: the frame, and what of the page shows before any scrolling.
            await VisualPage.SettleAsync(page);
            await snapshots.CheckAsync(VisualPage.Name(route, "window", mode, appearance), await page.ScreenshotAsync(VisualPage.OfWindow));
        }

        if (route.Framing != Framing.Window)
        {
            await VisualPage.FitHeightAsync(page, appearance.Width);
            await VisualPage.SettleAsync(page);
        }

        switch (route.Framing)
        {
            case Framing.Demos:
                await DemosAsync(page, snapshots, demo => VisualPage.Name(route, demo, mode, appearance),
                    tablesOnly: appearance == Appearance.ForcedStates, wide: appearance.Width > Appearance.Forced320.Width);
                break;
            case Framing.Main:
                await VisualPage.SnapAsync(page.Locator("main"));
                await VisualPage.RedrawAloneAsync(page.Locator("main"));
                await snapshots.CheckAsync(VisualPage.Name(route, "main", mode, appearance), await page.Locator("main").ScreenshotAsync(VisualPage.OfElement));
                break;
            case Framing.Screen:
                await snapshots.CheckAsync(VisualPage.Name(route, "content", mode, appearance), await ContentAsync(page));
                break;
        }

        snapshots.AssertAll();
    }

    private static async Task DemosAsync(IPage page, Snapshots snapshots, Func<string, string> nameOf, bool tablesOnly, bool wide)
    {
        // A demo is named by its section and its place in it, so a new demo renames only those after it in that section.
        // A name that starts with "!" is a demo with nothing drawn in it.
        string?[] names = await page.EvaluateAsync<string?[]>("""
            tablesOnly => {
              const counts = new Map();
              return [...document.querySelectorAll('.gallery-demo')].map(demo => {
                if (demo.parentElement.closest('.gallery-demo')) return null;
                const section = (demo.closest('.gallery-section')?.id || 'page').replace(/[^a-z0-9-]/g, '-');
                counts.set(section, (counts.get(section) ?? 0) + 1);
                if (tablesOnly && !demo.querySelector('.gallery-matrix')) return null;
                const drawn = [...demo.querySelectorAll('*')].some(part => part.getClientRects().length > 0);
                return `${drawn ? '' : '!'}${section}-${counts.get(section)}`;
              });
            }
            """, tablesOnly);
        // A page without a state table has nothing for the second capture in forced colours.
        Assert.True(tablesOnly || names.Any(name => name is not null), $"{page.Url} has no demo to capture.");

        ILocator demos = page.Locator(".gallery-demo");
        for (int i = 0; i < names.Length; i++)
        {
            if (names[i] is not { } demo)
            {
                continue;
            }

            if (demo.StartsWith('!'))
            {
                snapshots.Fail($"{nameOf(demo[1..])}: nothing is drawn in the demo.");
                continue;
            }

            if (!await demos.Nth(i).IsVisibleAsync())
            {
                snapshots.Fail($"{nameOf(demo)}: the demo is not visible.");
                continue;
            }

            await VisualPage.SnapAsync(demos.Nth(i));
            await VisualPage.RedrawAloneAsync(demos.Nth(i));
            await snapshots.CheckAsync(nameOf(demo), await demos.Nth(i).ScreenshotAsync(VisualPage.OfElement));

            // A state table that is wider than its frame even in the wide window is captured a second time
            // from its other end, so that its last columns are in a baseline too.
            if (wide && await demos.Nth(i).EvaluateAsync<bool>("""
                demo => {
                  if (!demo.querySelector('.gallery-matrix') || demo.scrollWidth <= demo.clientWidth) return false;
                  demo.scrollLeft = (getComputedStyle(demo).direction === 'rtl' ? -1 : 1) * demo.scrollWidth;
                  return true;
                }
                """))
            {
                await snapshots.CheckAsync(nameOf(demo + "-end"), await demos.Nth(i).ScreenshotAsync(VisualPage.OfElement));
            }
        }
    }

    // The page of a screen in full and without the frame, so a change of the frame is not a change of
    // every screen. It ends where the notes of the gallery about the sample start.
    private static async Task<byte[]> ContentAsync(IPage page)
    {
        float[] box = await page.EvaluateAsync<float[]>("""
            () => {
              const main = document.querySelector('.fl-app-shell__main').getBoundingClientRect();
              const about = document.querySelector('.gallery-screen-about').getBoundingClientRect();
              return [main.x, main.y, main.width, about.top - main.y];
            }
            """);
        Assert.True(box[3] > 100, $"{page.Url}: the page of the screen is {box[3]} pixels high above its notes.");
        Assert.True(box[0] == MathF.Floor(box[0]) && box[1] == MathF.Floor(box[1]), $"{page.Url}: the main region starts at {box[0]}, {box[1]}, not on a whole pixel.");
        PageScreenshotOptions options = VisualPage.OfWindow;
        options.Clip = new Clip { X = box[0], Y = box[1], Width = box[2], Height = box[3] };
        return await page.ScreenshotAsync(options);
    }
}
