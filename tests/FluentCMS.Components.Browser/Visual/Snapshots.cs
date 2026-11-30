using System.Text.Json;
using FluentCMS.Components.Browser.Harness;

namespace FluentCMS.Components.Browser.Visual;

// The captures of one test row, each held against its committed baseline. A row checks every capture
// before it fails, so one run shows all that changed. Every capture is written under actual/, in the
// layout of the baselines folder, so that folder can replace the baselines once a person has looked at
// the difference; a capture that differs also leaves its expected, actual and diff image under failed/,
// and is written under changed/, which holds only the captures that a person has to accept or refuse.
internal sealed class Snapshots(GalleryFixture gallery, Snapshots.Folders? folders = null) : IAsyncDisposable
{
    // Where the baselines are, where the captures go, and whether a capture becomes the baseline. The
    // folders of the run, unless a test of this class itself gives its own.
    public sealed record Folders(string Baselines, string Output, bool Updates);

    private static readonly Lazy<bool> Cleaned = new(Clean);

    private readonly Folders _folders = folders ?? new Folders(VisualRun.Baselines, VisualRun.Output, VisualRun.Updates);
    private readonly bool _ofRun = folders is null;
    private readonly List<string> _failures = [];
    private GalleryPage? _bench;

    public static string ActualFolder => Path.Combine(VisualRun.Output, "actual");

    public static string FailedFolder => Path.Combine(VisualRun.Output, "failed");

    public static string ChangedFolder => Path.Combine(VisualRun.Output, "changed");

    // Empties what an earlier run left, once, before the first file of this run is written.
    public static void StartRun() => _ = Cleaned.Value;

    // The name is the path of the baseline under the baselines folder, with no extension.
    public async Task CheckAsync(string name, byte[] actual)
    {
        if (_ofRun)
        {
            StartRun();
        }

        string actualFolder = Path.Combine(_folders.Output, "actual"), failedFolder = Path.Combine(_folders.Output, "failed");
        string changed = FileOf(Path.Combine(_folders.Output, "changed"), name);
        string baseline = FileOf(_folders.Baselines, name);
        if (_folders.Updates)
        {
            Comparison alone = await CompareAsync(null, actual);
            if (alone.Uniform)
            {
                _failures.Add($"{name}: the capture is one flat colour, so it shows nothing.");
                return;
            }

            Write(baseline, actual);
            return;
        }

        Write(FileOf(actualFolder, name), actual);
        if (!File.Exists(baseline))
        {
            Comparison alone = await CompareAsync(null, actual);
            if (alone.Uniform)
            {
                _failures.Add($"{name}: no baseline, and the capture is one flat colour, so it shows nothing.");
                return;
            }

            Write(changed, actual);
            _failures.Add($"{name}: no baseline. The capture is {changed}.");
            return;
        }

        byte[] expected = await File.ReadAllBytesAsync(baseline);
        if (expected.AsSpan().SequenceEqual(actual))
        {
            return;
        }

        Comparison result = await CompareAsync(expected, actual);
        if (result.Different <= VisualRun.AllowedPixels && result.Far == 0 && result.Width == result.ExpectedWidth && result.Height == result.ExpectedHeight)
        {
            return;
        }

        Write(changed, actual);
        string failed = FileOf(failedFolder, name)[..^".png".Length];
        Write(failed + ".expected.png", expected);
        Write(failed + ".actual.png", actual);
        Write(failed + ".diff.png", Convert.FromBase64String(result.Diff!));
        string size = result.Width == result.ExpectedWidth && result.Height == result.ExpectedHeight
            ? $"{result.Width} by {result.Height}"
            : $"{result.Width} by {result.Height}, where the baseline is {result.ExpectedWidth} by {result.ExpectedHeight}";
        _failures.Add($"{name}: {result.Different} pixels differ, the furthest by {result.Largest} of 255, in {size}. See {failed}.diff.png");
    }

    public void Fail(string message) => _failures.Add(message);

    public void AssertAll()
    {
        if (_failures.Count > 0)
        {
            Assert.Fail(string.Join(Environment.NewLine,
                [$"{_failures.Count} of the captures do not match (docs/guides/visual-baselines.md says how to look at them and how to accept them):", .. _failures]));
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_bench is not null)
        {
            await _bench.DisposeAsync();
        }
    }

    private static string FileOf(string root, string name) => Path.Combine(root, name.Replace('/', Path.DirectorySeparatorChar) + ".png");

    private static void Write(string path, byte[] png)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, png);
    }

    // Only the folders this class writes, so that an output folder of the caller's keeps what else it holds.
    private static bool Clean()
    {
        foreach (string folder in new[] { ActualFolder, FailedFolder, ChangedFolder })
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }

        return true;
    }

    private sealed record Comparison(bool Uniform, int Width, int Height, int ExpectedWidth, int ExpectedHeight, int Different, int Far, int Largest, string? Diff);

    // The browser decodes both images, so the test project needs no image library. A blank page does it,
    // away from the page under test. Without a baseline it only says whether the capture shows anything.
    private async Task<Comparison> CompareAsync(byte[]? expected, byte[] actual)
    {
        _bench ??= await gallery.OpenBlankAsync("<!doctype html><title>Comparison</title>");
        string json = await _bench.Page.EvaluateAsync<string>(Script, new object?[]
        {
            expected is null ? null : Convert.ToBase64String(expected), Convert.ToBase64String(actual), VisualRun.ChannelTolerance, VisualRun.AllowedDistance,
        });
        return JsonSerializer.Deserialize<Comparison>(json, JsonSerializerOptions.Web)!;
    }

    private const string Script = """
        async ([expectedPng, actualPng, tolerance, distance]) => {
          const load = async png => {
            const bytes = Uint8Array.from(atob(png), c => c.charCodeAt(0));
            const image = await createImageBitmap(new Blob([bytes], { type: 'image/png' }), { colorSpaceConversion: 'none', premultiplyAlpha: 'none' });
            const context = Object.assign(document.createElement('canvas'), { width: image.width, height: image.height }).getContext('2d', { willReadFrequently: true });
            context.drawImage(image, 0, 0);
            return context.getImageData(0, 0, image.width, image.height);
          };
          const actual = await load(actualPng);
          const a = actual.data;
          let uniform = true;
          for (let i = 4; uniform && i < a.length; i += 4) {
            uniform = a[i] === a[0] && a[i + 1] === a[1] && a[i + 2] === a[2];
          }
          if (!expectedPng) {
            return JSON.stringify({ uniform, width: actual.width, height: actual.height });
          }

          const expected = await load(expectedPng);
          const e = expected.data;
          const width = Math.max(actual.width, expected.width), height = Math.max(actual.height, expected.height);
          const canvas = Object.assign(document.createElement('canvas'), { width, height });
          const context = canvas.getContext('2d');
          const diff = context.createImageData(width, height);
          const d = diff.data;
          let different = 0, far = 0, largest = 0;
          for (let y = 0; y < height; y++) {
            for (let x = 0; x < width; x++) {
              const o = (y * width + x) * 4;
              const inActual = x < actual.width && y < actual.height, inExpected = x < expected.width && y < expected.height;
              const i = (y * actual.width + x) * 4, j = (y * expected.width + x) * 4;
              // A pixel that only one of the two images has differs by all there is.
              const delta = inActual && inExpected ? Math.max(Math.abs(a[i] - e[j]), Math.abs(a[i + 1] - e[j + 1]), Math.abs(a[i + 2] - e[j + 2])) : 255;
              largest = Math.max(largest, delta);
              if (delta > distance) far++;
              if (delta > tolerance) {
                // Red where the pixel changed, magenta where one image has no pixel.
                different++;
                d[o] = 224; d[o + 1] = 0; d[o + 2] = inActual && inExpected ? 0 : 224;
              } else {
                // What did not change, faded, so that the change can be placed.
                const grey = 255 - (255 - (a[i] * 0.299 + a[i + 1] * 0.587 + a[i + 2] * 0.114)) * 0.3;
                d[o] = d[o + 1] = d[o + 2] = grey;
              }
              d[o + 3] = 255;
            }
          }
          context.putImageData(diff, 0, 0);
          return JSON.stringify({
            uniform, width: actual.width, height: actual.height, expectedWidth: expected.width, expectedHeight: expected.height,
            different, far, largest, diff: canvas.toDataURL('image/png').split(',')[1],
          });
        }
        """;
}
