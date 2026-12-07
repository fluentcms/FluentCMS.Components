using System.Text;
using System.Text.Json;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Forms;

// Files dropped or pasted on an element marked with data-fl-file-drop or data-fl-file-paste, outside the zone they go to
// (the "Files from outside the zone" section of the file drop zone page, decision record 0009).
// What is real and what is simulated: a drop through Chromium's protocol is a real drop of files from disk, and a paste
// with Control+V reads the real clipboard of the browser, written with the async clipboard. A drag or paste event that
// a test dispatches carries real File objects with real bytes, but its default action is not run: a test can show that
// the script refused or took the event, not what the browser would then have done. A hand that drags from the desktop,
// a paste from another program and a touch drag were not tried here.
public sealed class FileDropSurfaceTests(GalleryFixture gallery)
{
    private const string Path = "file-drop-zone";
    private const string Media = "#fdz-media";
    private const string Cover = "#fdz-cover";
    private const string Surface = "#fdz-media-surface";
    private static readonly byte[] Fixture = Encoding.UTF8.GetBytes("FluentCMS.Components upload fixture\n");

    private static async Task<IPage> ReadyAsync(GalleryPage sample, RenderMode mode)
    {
        await FormsPage.ScriptReadyAsync(sample.Page);
        await FormsPage.FocusSettledAsync(sample.Page, mode);
        await sample.Page.Locator(Surface).ScrollIntoViewIfNeededAsync();
        return sample.Page;
    }

    // The script gives files only to an active input that InputFile listens on, which it starts to do after the render
    // that drew the input. A second choice right after the first waits for that, as a person would without knowing it.
    private static async Task ListeningAsync(IPage page, string input) => await page.WaitForFunctionAsync(
        "id => { const input = document.getElementById(id); return !!input && !input.files.length && input._blazorInputFileNextFileId !== undefined; }",
        input[1..]);

    private static ILocator Zone(IPage page, string input) => page.Locator($".fl-file-drop-zone:has(> .fl-file-drop-zone__area > {input})");

    private static ILocator Names(ILocator zone) => zone.Locator(".fl-file-drop-zone__file > .fl-file-drop-zone__name");

    private static ILocator Row(ILocator zone, string name) =>
        zone.Locator(".fl-file-drop-zone__file").Filter(new() { Has = zone.Page.GetByText(name, new() { Exact = true }) });

    private static FilePayload File(string name, byte[] content, string type = "text/plain") => new() { Name = name, MimeType = type, Buffer = content };

    private static async Task<int> CountAsync(ILocator log, string text) =>
        (await log.InnerTextAsync()).Split("; ").Count(entry => entry == text);

    // Drag events, or a paste, as a browser raises them, on the element itself: real File objects, and no default action.
    // Returns whether the script took the event, which is what it marks by preventing the default.
    private static Task<bool> DispatchAsync(ILocator target, string kind, params (string Name, byte[] Content, string Type)[] files) =>
        target.EvaluateAsync<bool>("""
            (el, [kind, files]) => {
              const data = new DataTransfer();
              for (const [name, content, type] of files) data.items.add(new File([Uint8Array.from(atob(content), c => c.charCodeAt(0))], name, { type }));
              if (kind === 'paste') {
                const paste = new ClipboardEvent('paste', { clipboardData: data, bubbles: true, cancelable: true });
                // Firefox leaves out the clipboardData given to the constructor.
                if (paste.clipboardData !== data) Object.defineProperty(paste, 'clipboardData', { value: data });
                el.dispatchEvent(paste);
                return paste.defaultPrevented;
              }
              let taken = false;
              for (const type of ['dragenter', 'dragover', 'drop']) {
                const event = new DragEvent(type, { dataTransfer: data, bubbles: true, cancelable: true });
                el.dispatchEvent(event);
                taken ||= event.defaultPrevented;
              }
              return taken;
            }
            """, new object[] { kind, files.Select(file => new[] { file.Name, Convert.ToBase64String(file.Content), file.Type }).ToArray() });

    // A real drop of files from disk at the middle of the element, through Chromium's protocol.
    private static async Task RealDropAsync(ILocator target, params string[] paths)
    {
        Assert.SkipUnless(RunSettings.Browser == "chromium", "Only Chromium's protocol can perform a drop of files from disk.");
        await target.ScrollIntoViewIfNeededAsync();
        LocatorBoundingBoxResult box = (await target.BoundingBoxAsync())!;
        ICDPSession session = await target.Page.Context.NewCDPSessionAsync(target.Page);
        Dictionary<string, object> Drag(string type) => new()
        {
            ["type"] = type,
            ["x"] = box.X + (box.Width / 2),
            ["y"] = box.Y + (box.Height / 2),
            ["data"] = new Dictionary<string, object> { ["items"] = Array.Empty<object>(), ["files"] = paths, ["dragOperationsMask"] = 1 },
        };
        await session.SendAsync("Input.dispatchDragEvent", Drag("dragEnter"));
        await session.SendAsync("Input.dispatchDragEvent", Drag("dragOver"));
        await session.SendAsync("Input.dispatchDragEvent", Drag("drop"));
        await session.DetachAsync();
    }

    private sealed class DiskFiles : IDisposable
    {
        private readonly string _folder = Directory.CreateTempSubdirectory("fl-surface-").FullName;

        public string Write(string name, byte[] content)
        {
            string path = System.IO.Path.Combine(_folder, name);
            System.IO.File.WriteAllBytes(path, content);
            return path;
        }

        public void Dispose() => Directory.Delete(_folder, recursive: true);
    }

    // Writes the real clipboard of the browser: a PNG that a canvas made, and words when given.
    private static async Task WriteClipboardAsync(IPage page, string? words, bool image)
    {
        await page.Context.GrantPermissionsAsync(["clipboard-read", "clipboard-write"]);
        await page.EvaluateAsync("""
            async ([words, image]) => {
              const items = {};
              if (image) {
                const canvas = document.createElement('canvas');
                canvas.width = 4;
                canvas.height = 4;
                canvas.getContext('2d').fillRect(0, 0, 2, 2);
                items['image/png'] = await new Promise(done => canvas.toBlob(done, 'image/png'));
              }
              if (words) items['text/plain'] = new Blob([words], { type: 'text/plain' });
              await navigator.clipboard.write([new ClipboardItem(items)]);
            }
            """, new object?[] { words, image });
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task BrowseDropAndPasteEachAddOnceToTheActiveInputAndAnEarlierChoiceIsStillRead(RenderMode mode)
    {
        Assert.SkipUnless(RunSettings.Browser == "chromium", "The drop and the paste are real ones, which only Chromium's protocol and clipboard give here.");
        using var disk = new DiskFiles();
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = await ReadyAsync(sample, mode);
        ILocator zone = Zone(page, Media);
        ILocator log = page.Locator("#fdz-log");

        // A: browsed, and refused once by the stand-in host.
        await page.Locator(Media).SetInputFilesAsync([File("fail-a.txt", Fixture)]);
        await Expect(Row(zone, "fail-a.txt")).ToContainClassAsync("fl-file-drop-zone__file--failed");

        // B: dropped from disk on the surface, outside the zone, with the input of A retired by then.
        await ListeningAsync(page, Media);
        byte[] b = Encoding.UTF8.GetBytes("bytes of b\n");
        await RealDropAsync(page.Locator($"{Surface} > p"), disk.Write("b.txt", b));
        await Expect(log).ToContainTextAsync($"read b.txt {b.Length} bytes");

        // C: an image on the real clipboard, pasted with focus on the surface.
        await WriteClipboardAsync(page, words: null, image: true);
        await ListeningAsync(page, Media);
        await page.Locator(Surface).FocusAsync();
        await page.Keyboard.PressAsync("Control+V");
        await Expect(log).ToContainTextAsync("read image.png ");
        await Expect(Names(zone)).ToHaveTextAsync(["fail-a.txt", "b.txt", "image.png"]);
        Assert.Equal(Surface[1..], await page.EvaluateAsync<string>("() => document.activeElement.id"));

        // Each came once, through its own choice; A's input is kept for its retry, and reads A's bytes.
        Assert.Equal(1, await CountAsync(log, "added fail-a.txt"));
        Assert.Equal(1, await CountAsync(log, "added b.txt"));
        Assert.Equal(1, await CountAsync(log, "added image.png"));
        await Expect(zone.Locator("input[type=file]:not([hidden])")).ToHaveCountAsync(1);
        await Expect(zone.Locator("input[type=file][hidden]:disabled")).ToHaveCountAsync(3);
        await zone.GetByRole(AriaRole.Button, new() { Name = "Try fail-a.txt again" }).ClickAsync();
        await Expect(log).ToContainTextAsync($"read fail-a.txt {Fixture.Length} bytes");
        await Expect(page.Locator("#fdz-media-value")).ToHaveTextAsync("fail-a.txt Done, b.txt Done, image.png Done");

        // No other zone heard of any of it.
        await Expect(page.Locator("#fdz-cover-value")).ToHaveTextAsync("(none)");
        await Expect(page.Locator("#fdz-attachments-value")).ToHaveTextAsync("(none)");
    }

    // The same files through the dialog of one zone and through a drop and a paste on the surface of a zone with the
    // same settings: the same statuses and the same reasons.
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task TheLimitsOfTheZoneApplyAlikeToABrowseADropAndAPaste(RenderMode mode)
    {
        (string, byte[], string)[] files =
        [
            ("one.txt", Fixture, "text/plain"),
            ("tool.exe", [1, 2], "application/octet-stream"),
            ("big.txt", new byte[1048577], "text/plain"),
            ("two.png", [1], "image/png"),
            ("three.txt", [1], "text/plain"),
            ("four.txt", [1], "text/plain"),
        ];
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = await ReadyAsync(sample, mode);

        await page.Locator("#fdz-attachments").SetInputFilesAsync([.. files.Select(file => File(file.Item1, file.Item2, file.Item3))]);
        const string Statuses = "one.txt Done, tool.exe Rejected, big.txt Rejected, two.png Done, three.txt Done, four.txt Rejected";
        await Expect(page.Locator("#fdz-attachments-value")).ToHaveTextAsync(Statuses);
        string[] expected = [.. await Zone(page, "#fdz-attachments").Locator(".fl-file-drop-zone__file").AllInnerTextsAsync()];

        await ListeningAsync(page, Media);
        Assert.True(await DispatchAsync(page.Locator($"{Surface} > p"), "drop", files));
        await Expect(page.Locator("#fdz-media-value")).ToHaveTextAsync(Statuses);
        Assert.Equal(expected, await Zone(page, Media).Locator(".fl-file-drop-zone__file").AllInnerTextsAsync());

        // A paste on the surface, into the same zone emptied again, gives the same.
        foreach (ILocator remove in (await Zone(page, Media).GetByRole(AriaRole.Button, new() { Name = "Remove", Exact = false }).AllAsync()).Reverse())
        {
            await remove.ClickAsync();
        }
        await Expect(page.Locator("#fdz-media-value")).ToHaveTextAsync("(none)");
        await ListeningAsync(page, Media);
        await page.Locator(Surface).FocusAsync();
        Assert.True(await DispatchAsync(page.Locator(Surface), "paste", files));
        await Expect(page.Locator("#fdz-media-value")).ToHaveTextAsync(Statuses);
        Assert.Equal(expected, await Zone(page, Media).Locator(".fl-file-drop-zone__file").AllInnerTextsAsync());

        // One zone, one file: a drop of several gives the first, as the dialog of the browser would give one.
        await ListeningAsync(page, Cover);
        Assert.True(await DispatchAsync(page.Locator("#fdz-cover-surface"), "paste", ("cover.png", [1, 2, 3], "image/png"), ("other.png", [1], "image/png")));
        await Expect(page.Locator("#fdz-cover-value")).ToHaveTextAsync("cover.png Added");
        await ListeningAsync(page, Cover);
        Assert.True(await DispatchAsync(page.Locator("#fdz-cover-surface"), "paste", ("notes.txt", [1], "text/plain")));
        await Expect(page.Locator("#fdz-cover-value")).ToHaveTextAsync("cover.png Added, notes.txt Rejected");
        await ListeningAsync(page, Cover);
        Assert.True(await DispatchAsync(page.Locator("#fdz-cover-surface"), "drop", ("new.png", [1], "image/png")));
        await Expect(page.Locator("#fdz-cover-value")).ToHaveTextAsync("new.png Added");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task TextPastedIntoAFieldStaysTheFieldsAndAFileGoesFirstElsewhere(RenderMode mode)
    {
        Assert.SkipUnless(RunSettings.Browser == "chromium", "The paste reads the real clipboard, which only Chromium grants here.");
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = await ReadyAsync(sample, mode);
        ILocator caption = page.Locator("#fdz-caption");
        ILocator note = page.Locator("#fdz-note");
        ILocator value = page.Locator("#fdz-media-value");

        // Words alone, into the input and into the editable note: the browser's paste, and no file.
        await WriteClipboardAsync(page, "A caption", image: false);
        await caption.FocusAsync();
        await page.Keyboard.PressAsync("Control+V");
        await Expect(caption).ToHaveValueAsync("A caption");
        await note.FocusAsync();
        await page.Keyboard.PressAsync("Control+V");
        await Expect(note).ToHaveTextAsync("A caption");

        // Words and an image together: in a field the words win, and the image is not taken.
        await WriteClipboardAsync(page, " and more", image: true);
        await caption.FocusAsync();
        await page.Keyboard.PressAsync("End");
        await page.Keyboard.PressAsync("Control+V");
        await Expect(caption).ToHaveValueAsync("A caption and more");
        await note.FocusAsync();
        await page.Keyboard.PressAsync("Control+V");
        // An editable element pastes an image as a picture of its own, which is the browser's paste and no file.
        await Expect(note.Locator("img")).ToHaveCountAsync(1);
        await page.WaitForTimeoutAsync(300);
        await Expect(value).ToHaveTextAsync("(none)");

        // On the surface itself, which takes no text, the file goes first and the words go nowhere.
        await ListeningAsync(page, Media);
        await page.Locator(Surface).FocusAsync();
        await page.Keyboard.PressAsync("Control+V");
        await Expect(value).ToHaveTextAsync("image.png Done");
        await Expect(caption).ToHaveValueAsync("A caption and more");

        // A paste event that carries a file, dispatched on a field, is left to the field.
        Assert.False(await DispatchAsync(caption, "paste", ("field.png", [1], "image/png")));
        Assert.False(await DispatchAsync(note, "paste", ("note.png", [1], "image/png")));
        await page.WaitForTimeoutAsync(300);
        await Expect(value).ToHaveTextAsync("image.png Done");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task TwoZonesNeverShareADropAndADisabledOrOffSurfaceTakesNothing(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = await ReadyAsync(sample, mode);
        ILocator media = page.Locator("#fdz-media-value");
        ILocator cover = page.Locator("#fdz-cover-value");

        // The cover surface lies inside the media surface: the inner one takes the file, and only it.
        await ListeningAsync(page, Cover);
        Assert.True(await DispatchAsync(page.Locator("#fdz-cover-surface"), "drop", ("inner.png", [1], "image/png")));
        await Expect(cover).ToHaveTextAsync("inner.png Added");
        await Expect(media).ToHaveTextAsync("(none)");

        // A disabled zone takes nothing, and the surface around it does.
        await page.Locator("#fdz-cover-toggle").ClickAsync();
        await Expect(page.Locator(Cover)).ToBeDisabledAsync();
        await ListeningAsync(page, Media);
        Assert.True(await DispatchAsync(page.Locator("#fdz-cover-surface"), "drop", ("outer.png", [1], "image/png")));
        await Expect(media).ToContainTextAsync("outer.png");
        await Expect(cover).ToHaveTextAsync("inner.png Added");

        // A drop on the input of a zone is the browser's: the script does not take it a second time.
        Assert.False(await DispatchAsync(page.Locator(Media), "drop", ("native.png", [1], "image/png")));
        Assert.False(await DispatchAsync(Zone(page, Media).Locator("> .fl-file-drop-zone__area"), "drop", ("area.png", [1], "image/png")));

        // The surface off: a drop still does not open the file, but no zone takes it; a paste is left alone.
        await page.Locator("#fdz-outside-toggle").ClickAsync();
        await Expect(page.Locator($"{Surface}[data-fl-file-drop], {Surface}[data-fl-file-paste]")).ToHaveCountAsync(0);
        Assert.True(await DispatchAsync(page.Locator($"{Surface} > p"), "drop", ("off.png", [1], "image/png")));
        Assert.False(await DispatchAsync(page.Locator(Surface), "paste", ("off.png", [1], "image/png")));
        await page.WaitForTimeoutAsync(300);
        await Expect(media).Not.ToContainTextAsync("off.png");
        await Expect(media).Not.ToContainTextAsync("native.png");
        await Expect(media).Not.ToContainTextAsync("area.png");

        await page.Locator("#fdz-outside-toggle").ClickAsync();
        await Expect(page.Locator($"{Surface}[data-fl-file-paste]")).ToHaveCountAsync(1);
        await ListeningAsync(page, Media);
        Assert.True(await DispatchAsync(page.Locator(Surface), "paste", ("on.png", [1], "image/png")));
        await Expect(media).ToContainTextAsync("on.png");
    }

    // A file that came before the framework listened on the new input would be lost, and the input would then look taken
    // for good. The script leaves it, gives it to no zone around, and takes the next one.
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task AnInputTheFrameworkDoesNotListenOnYetTakesNothingAndIsNotBlocked(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = await ReadyAsync(sample, mode);
        ILocator cover = page.Locator("#fdz-cover-value");
        await ListeningAsync(page, Cover);
        const string Unheard = "id => { const input = document.getElementById(id); input.__mark = input._blazorInputFileNextFileId; delete input._blazorInputFileNextFileId; }";
        await page.EvaluateAsync(Unheard, Cover[1..]);

        Assert.False(await DispatchAsync(page.Locator("#fdz-cover-surface"), "paste", ("early.png", [1], "image/png")));
        Assert.True(await DispatchAsync(page.Locator("#fdz-cover-surface"), "drop", ("early.png", [1], "image/png")));
        await page.WaitForTimeoutAsync(300);
        await Expect(cover).ToHaveTextAsync("(none)");
        await Expect(page.Locator("#fdz-media-value")).ToHaveTextAsync("(none)");
        Assert.Equal(0, await page.Locator(Cover).EvaluateAsync<int>("input => input.files.length"));

        await page.EvaluateAsync("id => { const input = document.getElementById(id); input._blazorInputFileNextFileId = input.__mark; }", Cover[1..]);
        Assert.True(await DispatchAsync(page.Locator("#fdz-cover-surface"), "paste", ("late.png", [1], "image/png")));
        await Expect(cover).ToHaveTextAsync("late.png Added");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task ARealDropOnTheZoneIsTakenOnceAndOneOutsideTheSurfaceDoesNotOpenTheFile(RenderMode mode)
    {
        using var disk = new DiskFiles();
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = await ReadyAsync(sample, mode);
        ILocator log = page.Locator("#fdz-log");
        string address = page.Url;

        // On the area of the zone, inside the surface: the browser's drop, and the script stays out of it.
        await RealDropAsync(Zone(page, Media).Locator("> .fl-file-drop-zone__area"), disk.Write("area.txt", Fixture));
        await Expect(log).ToContainTextAsync($"read area.txt {Fixture.Length} bytes");
        Assert.Equal(1, await CountAsync(log, "added area.txt"));

        // While files are held over the surface it says so, and not after the drop.
        await RealDropAsync(page.Locator($"{Surface} > p"), disk.Write("surface.txt", Fixture));
        await Expect(log).ToContainTextAsync($"read surface.txt {Fixture.Length} bytes");
        // The States section has a specimen that forces the look, so only this frame is looked at.
        await Expect(page.Locator("#fdz-outside[data-fl-dragover], #fdz-outside [data-fl-dragover]")).ToHaveCountAsync(0);

        // Outside the surface, in the frame marked only to keep the page: nothing is added, and the page stays.
        await RealDropAsync(page.Locator("#fdz-outside > p"), disk.Write("stray.txt", Fixture));
        await page.WaitForTimeoutAsync(500);
        Assert.Equal(address, page.Url);
        await Expect(log).Not.ToContainTextAsync("stray.txt");
        await Expect(page.Locator("#fdz-media-value")).ToHaveTextAsync("area.txt Done, surface.txt Done");
    }

    // One listener on the document for each event, whatever the number of zones and surfaces, and none is left by a
    // page that is gone: a surface that names a zone that is no longer there takes nothing.
    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task NoZoneAddsAListenerAndNoneOutlivesThePage(RenderMode mode)
    {
        Assert.SkipUnless(RunSettings.Browser == "chromium", "The listeners are counted through Chromium's protocol.");
        await using GalleryPage sample = await gallery.OpenAsync(mode, "button");
        IPage page = sample.Page;
        await FormsPage.ScriptReadyAsync(page);
        ICDPSession session = await page.Context.NewCDPSessionAsync(page);
        async Task<Dictionary<string, int>> ListenersAsync()
        {
            JsonElement? document = await session.SendAsync("Runtime.evaluate", new() { ["expression"] = "document" });
            string id = document!.Value.GetProperty("result").GetProperty("objectId").GetString()!;
            JsonElement? listeners = await session.SendAsync("DOMDebugger.getEventListeners", new() { ["objectId"] = id });
            return listeners!.Value.GetProperty("listeners").EnumerateArray()
                .Select(listener => listener.GetProperty("type").GetString()!)
                .Where(type => type is "paste" or "drop" or "dragover")
                .GroupBy(type => type)
                .ToDictionary(group => group.Key, group => group.Count());
        }

        Dictionary<string, int> before = await ListenersAsync();
        Assert.Equal(1, before["paste"]);

        await page.GetByRole(AriaRole.Navigation, new() { Name = "Pages" }).GetByRole(AriaRole.Link, new() { Name = "File drop zone" }).ClickAsync();
        await Expect(page.Locator("main h1")).ToHaveTextAsync("File drop zone");
        await FormsPage.FocusSettledAsync(page, mode);
        await Expect(page.Locator(".fl-file-drop-zone")).Not.ToHaveCountAsync(0);
        Assert.Equal(before, await ListenersAsync());

        // A surface the host left behind, naming a zone of the page that is gone.
        await page.GetByRole(AriaRole.Navigation, new() { Name = "Pages" }).GetByRole(AriaRole.Link, new() { Name = "Button", Exact = true }).ClickAsync();
        await Expect(page.Locator("main h1")).ToHaveTextAsync("Button");
        Assert.Equal(before, await ListenersAsync());
        await page.EvaluateAsync("() => { const left = document.createElement('div'); left.id = 'left'; left.setAttribute('data-fl-file-paste', 'fdz-media'); left.tabIndex = -1; document.body.append(left); }");
        Assert.False(await DispatchAsync(page.Locator("#left"), "paste", ("late.png", [1], "image/png")));
        await page.EvaluateAsync("() => document.getElementById('left').remove()");
        await session.DetachAsync();
    }

    // A zone with a trigger and AreaOnDrag: the drag events are dispatched, with a real file, as above.
    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task TheAreaOfAZoneWithATriggerShowsWhileFilesAreHeldOverThePageAndTakesTheDrop(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = await ReadyAsync(sample, mode);
        ILocator overlay = page.Locator(".fl-file-drop-zone:has(#fdz-library-files) > .fl-file-drop-zone__area--page");
        ILocator root = page.Locator("html");
        await page.Locator("#fdz-overlay-toggle").ClickAsync();
        await Expect(page.Locator("#fdz-overlay-toggle")).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(overlay).ToBeHiddenAsync();
        await ListeningAsync(page, "#fdz-library-files");

        // Files held anywhere over the page mark its root, and the area shows over the page.
        await page.Locator("h1").EvaluateAsync("""
            el => {
              const data = new DataTransfer();
              data.items.add(new File(['x'], 'x.txt', { type: 'text/plain' }));
              el.dispatchEvent(new DragEvent('dragenter', { dataTransfer: data, bubbles: true, cancelable: true }));
            }
            """);
        await Expect(root).ToHaveAttributeAsync("data-fl-file-drag", "");
        await Expect(overlay).ToBeVisibleAsync();
        await Expect(overlay).ToHaveTextAsync("Drop the files to add them");

        Assert.True(await DispatchAsync(overlay, "drop", ("upload-fixture.txt", Fixture, "text/plain")));
        await Expect(root).Not.ToHaveAttributeAsync("data-fl-file-drag", "");
        await Expect(overlay).ToBeHiddenAsync();
        await Expect(page.Locator("#fdz-library-list .fl-file-drop-zone__name")).ToHaveTextAsync(["upload-fixture.txt"]);
        await Expect(page.Locator("#fdz-log")).ToContainTextAsync($"read upload-fixture.txt {Fixture.Length} bytes");

        // A drag that leaves the window takes the mark away.
        await page.EvaluateAsync("""
            () => {
              const data = new DataTransfer();
              data.items.add(new File(['x'], 'x.txt'));
              document.body.dispatchEvent(new DragEvent('dragenter', { dataTransfer: data, bubbles: true }));
              document.body.dispatchEvent(new DragEvent('dragleave', { dataTransfer: data, bubbles: true, relatedTarget: null }));
            }
            """);
        await Expect(root).Not.ToHaveAttributeAsync("data-fl-file-drag", "");
    }

    // In static rendering the zone is the plain input of a form. A drop on the form puts the files in that input, as a
    // choice does, and the form posts them; with no script the input alone takes files, as before.
    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task InStaticRenderingADropOnTheFormFillsItsInputAndThePostCarriesTheFile(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, Path);
        IPage page = sample.Page;
        await FormsPage.ScriptReadyAsync(page);

        Assert.True(await DispatchAsync(page.Locator("#fdz-form"), "drop", ("dropped.txt", Fixture, "text/plain")));
        Assert.Equal($"dropped.txt:{Fixture.Length}", await page.Locator("#fdz-form-files").EvaluateAsync<string>("el => [...el.files].map(file => `${file.name}:${file.size}`).join()"));
        // The disabled input of the form takes nothing.
        Assert.Equal(0, await page.Locator("#fdz-form-cover").EvaluateAsync<int>("el => el.files.length"));

        IResponse response = await page.RunAndWaitForResponseAsync(() => page.Locator("#fdz-upload").ClickAsync(),
            response => new Uri(response.Url).AbsolutePath.EndsWith("/upload-check", StringComparison.Ordinal));
        Assert.True(response.Ok);
        await Expect(page.Locator("#upload-files > li")).ToHaveTextAsync([$"documents: dropped.txt, {Fixture.Length} bytes"]);
    }
}
