using System.Net;
using System.Web;
using Microsoft.Playwright;

namespace FluentCMS.Components.Browser.Forms;

internal static class TemporalDiagnostics
{
    internal static Task<string> FormStateAsync(IPage page) => page.EvaluateAsync<string>("""
        () => {
          const flags = ['badInput', 'customError', 'patternMismatch', 'rangeOverflow', 'rangeUnderflow', 'stepMismatch', 'tooLong', 'tooShort', 'typeMismatch', 'valueMissing'];
          const form = document.querySelector('#temporal-form, #raw-temporal-form');
          if (!form) return 'No temporal form in the current document.';
          return JSON.stringify({
            active: document.activeElement?.id,
            noValidate: form.noValidate,
            fields: [...form.querySelectorAll('input:not([type=hidden])')].map(el => ({
              id: el.id, name: el.name, type: el.type, value: el.value, defaultValue: el.defaultValue,
              min: el.min, max: el.max, step: el.step, required: el.required, readOnly: el.readOnly,
              willValidate: el.willValidate, valid: el.validity.valid, invalidPseudo: el.matches(':invalid'),
              flags: flags.filter(flag => el.validity[flag]),
              validationMessage: el.validationMessage
            }))
          });
        }
        """);

    internal static async Task<string> RawClearingAsync(IBrowser browser, Uri address)
    {
        await using IBrowserContext context = await browser.NewContextAsync(new() { JavaScriptEnabled = false, Locale = "fr-FR" });
        IPage page = await context.NewPageAsync();
        async Task OpenRawAsync(bool empty = false)
        {
            if ((await page.GotoAsync(address.AbsoluteUri))?.Ok != true)
            {
                throw new InvalidOperationException("Raw native probe could not open the local gallery.");
            }
            // Use the fixture's legitimate handler and antiforgery values without logging them.
            string markers = await page.Locator("#temporal-form input[type=hidden]").EvaluateAllAsync<string>("""
                inputs => inputs.filter(el => el.name === '_handler' || el.name === '__RequestVerificationToken').map(el => el.outerHTML).join('')
                """);
            await page.SetContentAsync($"""
                <form id="raw-temporal-form" method="post" action="{WebUtility.HtmlEncode(address.AbsoluteUri)}">
                  {markers}
                  <input type="date" name="Settings.Start" value="2026-12-02" required>
                  <label for="end">End date</label><input type="date" id="end" name="Settings.End" value="{(empty ? "" : "2026-12-05")}" min="2026-11-20" max="2026-12-31">
                  <input type="datetime-local" name="Settings.Reminder" value="2026-12-02T18:35" required>
                  <label for="quiet">Quiet time</label><input type="time" id="quiet" name="Settings.QuietTime" value="{(empty ? "" : "09:30:15")}" min="08:00" max="22:00" step="1">
                  <button type="submit" id="raw-save">Save</button>
                </form>
                """);
        }

        async Task<string> PostRawAsync()
        {
            try
            {
                IResponse response = await page.RunAndWaitForResponseAsync(() => page.Locator("#raw-save").PressAsync("Enter"),
                    result => result.Request.Method == "POST" && result.Request.IsNavigationRequest && result.Url == address.AbsoluteUri, new() { Timeout = 5000 });
                var fields = HttpUtility.ParseQueryString(response.Request.PostData ?? "");
                string result = "(no saved result)";
                if (response.Ok)
                {
                    await response.FinishedAsync();
                    result = await page.Locator("#temporal-saved").TextContentAsync(new() { Timeout = 5000 }) ?? result;
                }
                return $"HTTP {response.Status}, end={(fields["Settings.End"] is { } end ? $"'{end}'" : "(omitted)")}, quiet={(fields["Settings.QuietTime"] is { } quiet ? $"'{quiet}'" : "(omitted)")}; {result}";
            }
            catch (TimeoutException)
            {
                return $"No native response; current fields: {await FormStateAsync(page)}";
            }
        }

        await OpenRawAsync();
        await page.Locator("#end").FillAsync("");
        await page.Locator("#quiet").FillAsync("");
        string filled = await FormStateAsync(page);
        string fillResult = await PostRawAsync();
        await OpenRawAsync();
        string keyboardResult;
        try
        {
            await TemporalTests.ClearOptionalTemporalAsync(page, "end");
            await TemporalTests.ClearOptionalTemporalAsync(page, "quiet");
            string keyboard = await FormStateAsync(page);
            keyboardResult = $"{keyboard}; POST: {await PostRawAsync()}";
        }
        catch (Exception error) when (error is Xunit.Sdk.XunitException or PlaywrightException)
        {
            keyboardResult = $"{error.Message}\n{await FormStateAsync(page)}";
        }
        await OpenRawAsync(empty: true);
        string empty = await FormStateAsync(page);
        return $"Raw native after Fill(\"\"): {filled}; POST: {fillResult}\nRaw native after label + keyboard: {keyboardResult}\nRaw native with always-empty defaults: {empty}; POST: {await PostRawAsync()}";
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
