using Microsoft.Playwright;

namespace FluentCMS.Components.Browser.Forms;

internal static class TemporalDiagnostics
{
    internal static Task<string> FormStateAsync(IPage page) => page.EvaluateAsync<string>("""
        () => {
          const flags = ['badInput', 'customError', 'patternMismatch', 'rangeOverflow', 'rangeUnderflow', 'stepMismatch', 'tooLong', 'tooShort', 'typeMismatch', 'valueMissing'];
          const form = document.querySelector('form');
          return JSON.stringify({
            active: document.activeElement?.id,
            noValidate: form.noValidate,
            fields: [...form.querySelectorAll('input:not([type=hidden])')].map(el => ({
              id: el.id, name: el.name, type: el.type, value: el.value, defaultValue: el.defaultValue,
              min: el.min, max: el.max, step: el.step, required: el.required, readOnly: el.readOnly,
              willValidate: el.willValidate, valid: el.validity.valid, flags: flags.filter(flag => el.validity[flag]),
              validationMessage: el.validationMessage
            }))
          });
        }
        """);

    internal static async Task<string> RawClearingAsync(IBrowser browser)
    {
        await using IBrowserContext context = await browser.NewContextAsync(new() { JavaScriptEnabled = false, Locale = "fr-FR" });
        IPage page = await context.NewPageAsync();
        const string html = """
            <form>
              <label for="end">End date</label><input type="date" id="end" name="end" value="2026-12-05" min="2026-11-20" max="2026-12-31">
              <label for="quiet">Quiet time</label><input type="time" id="quiet" name="quiet" value="09:30:15" min="08:00" max="22:00" step="1">
              <button type="button" id="blur">Outside both fields</button>
            </form>
            """;
        await page.SetContentAsync(html);
        await page.Locator("#end").FillAsync("");
        await page.Locator("#quiet").FillAsync("");
        string filled = await FormStateAsync(page);
        await page.SetContentAsync(html);
        foreach (string id in new[] { "end", "quiet" })
        {
            await page.Locator($"label[for='{id}']").ClickAsync();
            if (await page.Locator($"#{id}").EvaluateAsync<bool>("el => el.type === 'text'"))
            {
                await page.Keyboard.PressAsync("Control+A");
                await page.Keyboard.PressAsync("Backspace");
            }
            else
            {
                for (int i = 0; i < 4; i++)
                {
                    await page.Keyboard.PressAsync("Backspace");
                    if (i < 3)
                    {
                        await page.Keyboard.PressAsync("ArrowRight");
                    }
                }
            }
            await page.Locator("#blur").FocusAsync();
        }
        return $"Raw native after Fill(\"\"): {filled}\nRaw native after label + keyboard: {await FormStateAsync(page)}";
    }

    internal static async Task<string> FocusStateAsync(IPage page, ILocator input)
    {
        ILocator wrapper = input.Locator("..");
        await wrapper.ScrollIntoViewIfNeededAsync();
        var box = await wrapper.BoundingBoxAsync() ?? throw new InvalidOperationException("No temporal focus wrapper.");
        byte[] png = await page.ScreenshotAsync(new()
        {
            Clip = new() { X = MathF.Floor(box.X) - 5, Y = MathF.Floor(box.Y + box.Height / 2) - 2, Width = 14, Height = 5 },
            Scale = ScreenshotScale.Css,
        });
        string pixels = await page.EvaluateAsync<string>("""
            async png => {
              const bytes = Uint8Array.from(atob(png), c => c.charCodeAt(0));
              const image = await createImageBitmap(new Blob([bytes], {type:'image/png'}));
              const canvas = document.createElement('canvas');
              canvas.width=14;
              canvas.height=5;
              const ctx=canvas.getContext('2d');
              ctx.drawImage(image,0,0);
              const data=ctx.getImageData(0,0,14,5).data;
              return Array.from({length:5}, (_,row) => Array.from({length:14}, (_,col) => {
                const start=(row*14+col)*4;
                return [...data.slice(start,start+4)].map(ch=>ch.toString(16).padStart(2,'0')).join('');
              }).join(' ')).join('\n');
            }
            """, Convert.ToBase64String(png));
        string state = await input.EvaluateAsync<string>("""
            el => {
              const describe = (element, pseudo) => {
                const c = getComputedStyle(element, pseudo);
                const {x,y,width,height} = element.getBoundingClientRect();
                return {x,y,width,height,outlineStyle:c.outlineStyle,outlineColor:c.outlineColor,outlineOffset:c.outlineOffset,
                  outlineWidth:c.outlineWidth,border:c.borderInlineStartColor,background:c.backgroundColor,padding:c.paddingInlineStart,
                  inlineSize:c.inlineSize,blockSize:c.blockSize,display:c.display};
              };
              const wrapper=el.parentElement;
              return JSON.stringify({active:document.activeElement?.id,type:el.type,focus:el.matches(':focus'),visible:el.matches(':focus-visible'),
                within:wrapper.matches(':focus-within'),pixelRatio:devicePixelRatio,
                wrapper:describe(wrapper),input:describe(el),indicator:describe(el,'::-webkit-calendar-picker-indicator')});
            }
            """);
        return $"{state}\nARIA: {await input.AriaSnapshotAsync()}\nPixels x=-5..+8, y=-2..+2: \n{pixels}";
    }
}
