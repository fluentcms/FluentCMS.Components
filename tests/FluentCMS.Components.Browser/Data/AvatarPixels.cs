using System.Text.Json;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;

namespace FluentCMS.Components.Browser.Data;

// Compares the screenshot of an avatar that carries a photo with the same avatar when its photo element is removed, so
// that what the photo paints can be told from what the initials paint. It judges legibility, not identical pixels.
internal static class AvatarPixels
{
    internal sealed record Result(double InitialsKept, int InitialsPixels, double Changed, int[] TopCenter);

    internal static async Task<Result> CompareAsync(IPage page, byte[] withPhoto, byte[] initialsOnly)
    {
        string json = await page.EvaluateAsync<string>("""
            async ([a, b]) => {
              const load = async png => {
                const image = await createImageBitmap(await (await fetch('data:image/png;base64,' + png)).blob());
                const canvas = Object.assign(document.createElement('canvas'), {width: image.width, height: image.height});
                const context = canvas.getContext('2d');
                context.drawImage(image, 0, 0);
                return [context.getImageData(0, 0, image.width, image.height), image.width];
              };
              const [[photo, width], [plain]] = [await load(a), await load(b)];
              const distance = (x, y, i) => Math.abs(x[i] - y[i]) + Math.abs(x[i + 1] - y[i + 1]) + Math.abs(x[i + 2] - y[i + 2]);
              // The fill of the avatar, read just inside its top edge, where the initials are not.
              const top = ((3 * width) + (width >> 1)) * 4;
              const fill = [plain.data[top], plain.data[top + 1], plain.data[top + 2]];
              let initials = 0, kept = 0, changed = 0;
              for (let i = 0; i < plain.data.length; i += 4) {
                const isInitial = Math.abs(plain.data[i] - fill[0]) + Math.abs(plain.data[i + 1] - fill[1]) + Math.abs(plain.data[i + 2] - fill[2]) > 120;
                if (isInitial) { initials++; if (distance(photo.data, plain.data, i) <= 60) kept++; }
                if (distance(photo.data, plain.data, i) > 60) changed++;
              }
              const edge = ((2 * width) + (width >> 1)) * 4;
              return JSON.stringify({ kept: initials ? kept / initials : 1, initials, changed: changed / (plain.data.length / 4), top: [photo.data[edge], photo.data[edge + 1], photo.data[edge + 2]] });
            }
            """, new[] { Convert.ToBase64String(withPhoto), Convert.ToBase64String(initialsOnly) });
        JsonElement result = JsonDocument.Parse(json).RootElement;
        return new Result(
            result.GetProperty("kept").GetDouble(),
            result.GetProperty("initials").GetInt32(),
            result.GetProperty("changed").GetDouble(),
            [.. result.GetProperty("top").EnumerateArray().Select(value => value.GetInt32())]);
    }

    // With FLUENTCMS_EVIDENCE set, the pixels that were compared are kept for a person to look at. The name carries the
    // engine and the render mode, so that a run never overwrites another.
    internal static void Keep(IPage page, string name, RenderMode mode, string what, byte[] png)
    {
        if (Environment.GetEnvironmentVariable("FLUENTCMS_EVIDENCE") is not { Length: > 0 } folder)
        {
            return;
        }

        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, $"{name}-{Engine(page)}-{mode.Segment()}-{what}.png"), png);
    }

    internal static void Note(IPage page, string name, RenderMode mode, string line)
    {
        if (Environment.GetEnvironmentVariable("FLUENTCMS_EVIDENCE") is not { Length: > 0 } folder)
        {
            return;
        }

        Directory.CreateDirectory(folder);
        File.AppendAllText(Path.Combine(folder, $"{name}-{Engine(page)}-{mode.Segment()}.txt"), line + Environment.NewLine);
    }

    internal static string Engine(IPage page) => page.Context.Browser?.BrowserType.Name ?? "unknown";
}
