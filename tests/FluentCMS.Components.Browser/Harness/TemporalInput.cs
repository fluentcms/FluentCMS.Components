using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Harness;

internal static class TemporalInput
{
    internal static async Task ClearOptionalAsync(IPage page, string id)
    {
        ILocator input = page.Locator($"#{id}");
        await page.Locator($"label[for='{id}']").ClickAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(input).ToBeFocusedAsync();
        if (await input.EvaluateAsync<bool>("el => el.type === 'text'"))
        {
            await page.Keyboard.PressAsync("ControlOrMeta+A");
            await page.Keyboard.PressAsync("Backspace");
        }
        else
        {
            // A partial date or time may look empty through .value. Clear every visible segment.
            for (int i = 0; i < 4; i++)
            {
                await page.Keyboard.PressAsync("Backspace");
                if (i < 3)
                {
                    await page.Keyboard.PressAsync("ArrowRight");
                }
            }
        }
        for (int i = 0; i < 8 && await input.EvaluateAsync<bool>("el => el === document.activeElement"); i++)
        {
            await page.Keyboard.PressAsync("Tab");
        }
        await Expect(input).Not.ToBeFocusedAsync();
        await Expect(input).ToHaveValueAsync("");
        Assert.True(await input.EvaluateAsync<bool>("el => el.validity.valid"), $"{id} must be empty and valid before native submit.");
    }
}
