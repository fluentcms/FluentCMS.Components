using System.Text;
using System.Threading.Channels;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Forms;

// The keyboard, the reading of a file and the focus after a removal run in both interactive modes, since each mode reads
// a file its own way. What is the same .NET code or the same script in both runs on the server alone.
public sealed class FileDropZoneTests(GalleryFixture gallery)
{
    private const string Path = "file-drop-zone";
    private const string Attachments = "#fdz-attachments";
    private const string Logo = "#fdz-logo";

    // The known file of these tests: its name and its length are what the upload check must answer with.
    private static readonly byte[] Fixture = Encoding.UTF8.GetBytes("FluentCMS.Components upload fixture\n");

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task TheKeyboardChoosesFilesAndTheHostReadsTheirBytes(RenderMode mode)
    {
        await using GalleryPage sample = await OpenAsync(mode);
        IPage page = sample.Page;
        var dialogs = new FileDialogs(page);
        KeyboardDriver keys = page.Keys();
        ILocator zone = Zone(page, Attachments);
        ILocator log = page.Locator("#fdz-log");
        await keys.StartAtTopAsync();
        await keys.TabToAsync(Attachments);
        await keys.AssertFocusNameAsync("Attachments");
        await Expect(page.Locator(Attachments)).ToHaveAccessibleDescriptionAsync("Up to three files. PNG, JPG, PDF or TXT, up to 1 MB each");
        await Expect(zone.GetByRole(AriaRole.List, new() { Name = "Files" })).ToHaveAttributeAsync("aria-live", "polite");

        IFileChooser chooser = await dialogs.OpenedByAsync(() => keys.PressAsync("Enter"));
        Assert.True(chooser.IsMultiple);
        await chooser.SetFilesAsync([File("upload-fixture.txt", Fixture), File("plan.pdf", new byte[70000], "application/pdf")]);

        await Expect(Names(zone)).ToHaveTextAsync(["upload-fixture.txt", "plan.pdf"]);
        // What .NET read from the browser, byte for byte, and what it bound.
        await Expect(log).ToContainTextAsync($"read upload-fixture.txt {Fixture.Length} bytes");
        await Expect(log).ToContainTextAsync("read plan.pdf 70000 bytes");
        await Expect(log).ToContainTextAsync("added upload-fixture.txt, plan.pdf");
        await Expect(page.Locator("#fdz-attachments-value")).ToHaveTextAsync("upload-fixture.txt Done, plan.pdf Done");
        await Expect(zone.Locator(".fl-file-drop-zone__file--done > .fl-file-drop-zone__meta")).ToHaveTextAsync(["1 KB · Sent", "69 KB · Sent"]);
        // The input that took the files gave way to a new one, and focus is on that one.
        await keys.AssertFocusAsync(Attachments);
        await keys.AssertFocusNameAsync("Attachments");

        // Space opens the dialog as Enter does, and a later choice joins the files held.
        chooser = await dialogs.OpenedByAsync(() => keys.PressAsync("Space"));
        await chooser.SetFilesAsync([File("more.txt", "more"u8.ToArray())]);
        await Expect(Names(zone)).ToHaveTextAsync(["upload-fixture.txt", "plan.pdf", "more.txt"]);
        await Expect(log).ToContainTextAsync("read more.txt 4 bytes");
        await keys.AssertFocusAsync(Attachments);
        await FieldIdentity.AssertAsync(page);
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task TheButtonOfTheHostOpensTheDialogAndAListOfItsOwnShowsTheFiles(RenderMode mode)
    {
        await using GalleryPage sample = await OpenAsync(mode);
        IPage page = sample.Page;
        await FormsPage.ScriptReadyAsync(page);
        var dialogs = new FileDialogs(page);
        KeyboardDriver keys = page.Keys();
        ILocator list = page.Locator("#fdz-library-list");
        ILocator names = list.Locator(".fl-file-drop-zone__file > .fl-file-drop-zone__name");
        await Expect(page.Locator("#fdz-library-files")).ToHaveAttributeAsync("tabindex", "-1");

        // The input of the zone is out of the tab order: Tab reaches the button of the host, and Enter opens the dialog.
        await page.Locator("#fdz-overlay-toggle").FocusAsync();
        await keys.TabAsync();
        await keys.AssertFocusAsync("#fdz-library-browse");
        await keys.AssertFocusNameAsync("Upload");
        IFileChooser chooser = await dialogs.OpenedByAsync(() => keys.PressAsync("Enter"));
        Assert.True(chooser.IsMultiple);
        await chooser.SetFilesAsync([File("upload-fixture.txt", Fixture), File("fail-b.txt", Fixture)]);

        await Expect(names).ToHaveTextAsync(["upload-fixture.txt", "fail-b.txt"]);
        await Expect(page.Locator("#fdz-library-value")).ToHaveTextAsync("upload-fixture.txt Done, fail-b.txt Failed");
        await Expect(page.Locator("#fdz-log")).ToContainTextAsync($"read upload-fixture.txt {Fixture.Length} bytes");
        await Expect(list).ToHaveAttributeAsync("aria-live", "polite");
        await keys.AssertFocusAsync("#fdz-library-browse");

        // Try again and Remove in the list; with no file after the removed one, focus goes to the last file.
        await list.GetByRole(AriaRole.Button, new() { Name = "Try fail-b.txt again" }).ClickAsync();
        await Expect(page.Locator("#fdz-library-value")).ToHaveTextAsync("upload-fixture.txt Done, fail-b.txt Done");
        await list.GetByRole(AriaRole.Button, new() { Name = "Remove fail-b.txt" }).FocusAsync();
        await keys.PressAsync("Enter");
        await Expect(names).ToHaveTextAsync(["upload-fixture.txt"]);
        await Expect(page.Locator("#fdz-log")).ToContainTextAsync("removed fail-b.txt");
        await keys.AssertFocusNameAsync("Remove upload-fixture.txt");

        // A second press opens the dialog again, and the choice joins the files held.
        await page.Locator("#fdz-library-browse").FocusAsync();
        chooser = await dialogs.OpenedByAsync(() => keys.PressAsync("Space"));
        await chooser.SetFilesAsync([File("more.txt", "more"u8.ToArray())]);
        await Expect(names).ToHaveTextAsync(["upload-fixture.txt", "more.txt"]);
    }

    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task AFileThatIsTooLargeOfAnotherTypeOrOneTooManyIsRefusedAndNeverReachesTheHost(RenderMode mode)
    {
        await using GalleryPage sample = await OpenAsync(mode);
        IPage page = sample.Page;
        ILocator zone = Zone(page, Attachments);

        await page.Locator(Attachments).SetInputFilesAsync(
        [
            File("large.pdf", new byte[1048577], "application/pdf"), File("tool.exe", [1, 2, 3], "application/octet-stream"),
            File("one.txt", [1]), File("two.txt", [1, 2]), File("three.txt", [1, 2, 3]), File("four.txt", [1, 2, 3, 4]),
        ]);

        await Expect(Names(zone)).ToHaveTextAsync(["large.pdf", "tool.exe", "one.txt", "two.txt", "three.txt", "four.txt"]);
        await Expect(zone.Locator(".fl-file-drop-zone__file--failed > .fl-file-drop-zone__error"))
            .ToHaveTextAsync(["Larger than 1 MB.", "This type of file is not accepted.", "Too many: the limit is 3."]);
        await Expect(page.Locator("#fdz-attachments-value"))
            .ToHaveTextAsync("large.pdf Rejected, tool.exe Rejected, one.txt Done, two.txt Done, three.txt Done, four.txt Rejected");
        ILocator log = page.Locator("#fdz-log");
        await Expect(log).ToContainTextAsync("added one.txt, two.txt, three.txt");
        await Expect(log).ToContainTextAsync("read three.txt 3 bytes");
        await Expect(log).Not.ToContainTextAsync("large.pdf");
        await Expect(log).Not.ToContainTextAsync("four.txt");

        // A refused file has one action, and taking it out tells the host nothing.
        ILocator refused = Row(zone, "tool.exe");
        await Expect(refused.GetByRole(AriaRole.Button)).ToHaveCountAsync(1);
        await refused.GetByRole(AriaRole.Button, new() { Name = "Remove tool.exe" }).ClickAsync();
        await Expect(Names(zone)).ToHaveTextAsync(["large.pdf", "one.txt", "two.txt", "three.txt", "four.txt"]);
        await Expect(log).Not.ToContainTextAsync("removed");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task CancelRetryAndRemoveWorkFromTheKeyboardAndFocusStaysInTheZone(RenderMode mode)
    {
        await using GalleryPage sample = await OpenAsync(mode);
        IPage page = sample.Page;
        KeyboardDriver keys = page.Keys();
        ILocator zone = Zone(page, Attachments);
        ILocator log = page.Locator("#fdz-log");
        ILocator value = page.Locator("#fdz-attachments-value");

        await page.Locator(Attachments).SetInputFilesAsync([File("hold-a.txt", new byte[2048]), File("fail-b.txt", Fixture), File("c.txt", [1])]);
        await Expect(value).ToHaveTextAsync("hold-a.txt Sending, fail-b.txt Failed, c.txt Done");

        // A file on its way: a busy row, and a progress bar that is named after the file and says how far it is.
        ILocator held = Row(zone, "hold-a.txt");
        await Expect(held).ToHaveAttributeAsync("aria-busy", "true");
        ILocator bar = held.GetByRole(AriaRole.Progressbar, new() { Name = "Sending hold-a.txt" });
        await Expect(bar).ToHaveJSPropertyAsync("position", 0.4);
        await Expect(bar).ToHaveAttributeAsync("max", "1");
        await Expect(held.Locator(".fl-file-drop-zone__meta > span")).ToHaveTextAsync("40%");
        await Expect(Row(zone, "fail-b.txt").Locator(".fl-file-drop-zone__error")).ToHaveTextAsync("The server did not answer. Try again.");
        await Expect(Row(zone, "c.txt")).Not.ToHaveAttributeAsync("aria-busy", "true");

        // Cancel takes the file out. Focus goes to the file that is now in its place.
        await page.Locator(Attachments).FocusAsync();
        await keys.TabAsync();
        await keys.AssertFocusNameAsync("Cancel hold-a.txt");
        await keys.PressAsync("Enter");
        await Expect(Names(zone)).ToHaveTextAsync(["fail-b.txt", "c.txt"]);
        await Expect(log).ToContainTextAsync("removed hold-a.txt");
        await Expect(log).Not.ToContainTextAsync("read hold-a.txt");
        await keys.AssertFocusNameAsync("Try fail-b.txt again");

        // Try again hands the file to the host once more, and the host reads it from the browser a second time.
        await keys.PressAsync("Space");
        await Expect(log).ToContainTextAsync($"read fail-b.txt {Fixture.Length} bytes");
        await Expect(value).ToHaveTextAsync("fail-b.txt Done, c.txt Done");
        // The button that was pressed is gone with the failure; focus is on the action that is left in the row.
        await keys.AssertFocusNameAsync("Remove fail-b.txt");

        await keys.TabAsync();
        await keys.AssertFocusNameAsync("Remove c.txt");
        await keys.PressAsync("Enter");
        await Expect(Names(zone)).ToHaveTextAsync(["fail-b.txt"]);
        // No file follows the last one, so focus goes back to the input.
        await keys.AssertFocusAsync(Attachments);
        await keys.TabAsync();
        await keys.AssertFocusNameAsync("Remove fail-b.txt");
        await keys.PressAsync("Enter");
        await Expect(zone.Locator(".fl-file-drop-zone__file")).ToHaveCountAsync(0);
        await Expect(value).ToHaveTextAsync("(none)");
        await keys.AssertFocusAsync(Attachments);
        await Expect(log).ToContainTextAsync("removed fail-b.txt");
        // With no file left, no retired input is left either.
        await Expect(zone.Locator("input[type=file]")).ToHaveCountAsync(1);
    }

    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task AFileOfAnEarlierChoiceCanStillBeReadAfterALaterChoiceAndAHeldOneCanBeReleased(RenderMode mode)
    {
        await using GalleryPage sample = await OpenAsync(mode);
        IPage page = sample.Page;
        ILocator zone = Zone(page, Attachments);
        ILocator log = page.Locator("#fdz-log");

        await page.Locator(Attachments).SetInputFilesAsync([File("fail-first.txt", Fixture)]);
        await Expect(Row(zone, "fail-first.txt")).ToContainClassAsync("fl-file-drop-zone__file--failed");
        await page.Locator(Attachments).SetInputFilesAsync([File("hold-second.txt", new byte[10])]);
        await Expect(Row(zone, "hold-second.txt")).ToHaveAttributeAsync("aria-busy", "true");
        // Each choice left its input in the page, unseen and outside the tab order, for the host to read from.
        await Expect(zone.Locator("input[type=file]")).ToHaveCountAsync(3);
        await Expect(zone.Locator("input[type=file]:not([hidden])")).ToHaveCountAsync(1);
        await Expect(zone.Locator("input[type=file][hidden]:disabled")).ToHaveCountAsync(2);

        await zone.GetByRole(AriaRole.Button, new() { Name = "Try fail-first.txt again" }).ClickAsync();
        await Expect(log).ToContainTextAsync($"read fail-first.txt {Fixture.Length} bytes");
        await Expect(Row(zone, "fail-first.txt")).ToContainClassAsync("fl-file-drop-zone__file--done");

        await page.Locator("#fdz-release").ClickAsync();
        await Expect(page.Locator("#fdz-attachments-value")).ToHaveTextAsync("fail-first.txt Done, hold-second.txt Done");
        await Expect(Row(zone, "hold-second.txt")).Not.ToHaveAttributeAsync("aria-busy", "true");
        await Expect(zone.GetByRole(AriaRole.Progressbar)).ToHaveCountAsync(0);
    }

    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task OneFileIsReplacedByANewChoiceAndWaitsForTheHost(RenderMode mode)
    {
        await using GalleryPage sample = await OpenAsync(mode);
        IPage page = sample.Page;
        ILocator zone = Zone(page, Logo);
        ILocator value = page.Locator("#fdz-logo-value");
        await Expect(page.Locator(Logo)).Not.ToHaveAttributeAsync("multiple", "");

        await page.Locator(Logo).SetInputFilesAsync([File("logo.png", [1, 2, 3], "image/png")]);
        await Expect(value).ToHaveTextAsync("logo.png Added");
        await Expect(Row(zone, "logo.png").Locator(".fl-file-drop-zone__meta")).ToHaveTextAsync("1 KB");
        await page.Locator(Logo).SetInputFilesAsync([File("mark.svg", [1, 2], "image/svg+xml")]);
        await Expect(value).ToHaveTextAsync("mark.svg Added");
        await page.Locator(Logo).SetInputFilesAsync([File("notes.txt", [1])]);
        await Expect(value).ToHaveTextAsync("mark.svg Added, notes.txt Rejected");
        await Expect(zone.Locator(".fl-file-drop-zone__error")).ToHaveTextAsync("This type of file is not accepted.");
    }

    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task FilesHeldOverTheAreaChangeItsLookAndADropHandsThemOver(RenderMode mode)
    {
        await using GalleryPage sample = await OpenAsync(mode);
        IPage page = sample.Page;
        ILocator zone = Zone(page, Attachments);
        ILocator area = zone.Locator("> .fl-file-drop-zone__area");
        ILocator input = page.Locator(Attachments);
        ILocator rest = area.Locator(".fl-file-drop-zone__title:not(.fl-file-drop-zone__title--over)");
        ILocator over = area.Locator(".fl-file-drop-zone__title--over");
        await Expect(rest).ToBeVisibleAsync();
        await Expect(over).ToBeHiddenAsync();

        // Drag events as a browser raises them for files from the desktop: a DataTransfer that holds a real file.
        await using IJSHandle files = await page.EvaluateHandleAsync("""
            text => {
              const data = new DataTransfer();
              data.items.add(new File([text], 'dropped.txt', { type: 'text/plain' }));
              return data;
            }
            """, Encoding.UTF8.GetString(Fixture));
        await using IJSHandle words = await page.EvaluateHandleAsync("() => { const data = new DataTransfer(); data.setData('text/plain', 'words'); return data; }");

        // Text that is dragged over the area is not a file, and the area stays as it is.
        await input.DispatchEventAsync("dragenter", new { dataTransfer = words });
        await Expect(area).Not.ToHaveAttributeAsync("data-fl-dragover", "");

        await input.DispatchEventAsync("dragenter", new { dataTransfer = files });
        await input.DispatchEventAsync("dragover", new { dataTransfer = files });
        await Expect(area).ToHaveAttributeAsync("data-fl-dragover", "");
        await Expect(over).ToBeVisibleAsync();
        await Expect(over).ToHaveTextAsync("Drop the files to add them");
        await Expect(rest).ToBeHiddenAsync();
        Assert.Equal("solid", await area.EvaluateAsync<string>("el => getComputedStyle(el).borderTopStyle"));

        // Leaving for a part of the area is not leaving; leaving the area is.
        await input.DispatchEventAsync("dragleave", new { dataTransfer = files, relatedTarget = await area.ElementHandleAsync() });
        await Expect(area).ToHaveAttributeAsync("data-fl-dragover", "");
        await input.DispatchEventAsync("dragleave", new { dataTransfer = files });
        await Expect(area).Not.ToHaveAttributeAsync("data-fl-dragover", "");
        await Expect(rest).ToBeVisibleAsync();

        // The drop: the browser gives the files to the input under the pointer and raises change, and the look goes.
        // A script cannot make a browser do that part, so the same files are given to the input here.
        await input.DispatchEventAsync("dragover", new { dataTransfer = files });
        await Expect(area).ToHaveAttributeAsync("data-fl-dragover", "");
        await input.DispatchEventAsync("drop", new { dataTransfer = files });
        await Expect(area).Not.ToHaveAttributeAsync("data-fl-dragover", "");
        await input.EvaluateAsync("(el, data) => { el.files = data.files; el.dispatchEvent(new Event('change', { bubbles: true })); }", files);
        await Expect(Names(zone)).ToHaveTextAsync(["dropped.txt"]);
        await Expect(page.Locator("#fdz-log")).ToContainTextAsync($"read dropped.txt {Fixture.Length} bytes");

        // A disabled zone takes no file, so it does not say that it would.
        ILocator disabled = page.Locator("#fdz-state-disabled");
        await disabled.DispatchEventAsync("dragover", new { dataTransfer = files });
        await Expect(Zone(page, "#fdz-state-disabled").Locator("> .fl-file-drop-zone__area")).Not.ToHaveAttributeAsync("data-fl-dragover", "");
    }

    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task ARealDropOfAFileFromDiskReachesTheHost(RenderMode mode)
    {
        Assert.SkipUnless(RunSettings.Browser == "chromium", "Only Chromium's protocol can perform a drop of files from disk.");
        string folder = Directory.CreateTempSubdirectory("fl-drop-").FullName;
        try
        {
            string file = System.IO.Path.Combine(folder, "from-disk.txt");
            await System.IO.File.WriteAllBytesAsync(file, Fixture, TestContext.Current.CancellationToken);
            await using GalleryPage sample = await OpenAsync(mode);
            IPage page = sample.Page;
            ILocator zone = Zone(page, Attachments);
            ILocator area = zone.Locator("> .fl-file-drop-zone__area");
            await area.ScrollIntoViewIfNeededAsync();
            LocatorBoundingBoxResult box = (await area.BoundingBoxAsync())!;
            ICDPSession session = await page.Context.NewCDPSessionAsync(page);
            Dictionary<string, object> Drag(string type) => new()
            {
                ["type"] = type,
                ["x"] = box.X + (box.Width / 2),
                ["y"] = box.Y + (box.Height / 2),
                ["data"] = new Dictionary<string, object> { ["items"] = Array.Empty<object>(), ["files"] = new[] { file }, ["dragOperationsMask"] = 1 },
            };

            await session.SendAsync("Input.dispatchDragEvent", Drag("dragEnter"));
            await session.SendAsync("Input.dispatchDragEvent", Drag("dragOver"));
            await Expect(area).ToHaveAttributeAsync("data-fl-dragover", "");
            await session.SendAsync("Input.dispatchDragEvent", Drag("drop"));

            await Expect(area).Not.ToHaveAttributeAsync("data-fl-dragover", "");
            await Expect(Names(zone)).ToHaveTextAsync(["from-disk.txt"]);
            await Expect(page.Locator("#fdz-log")).ToContainTextAsync($"read from-disk.txt {Fixture.Length} bytes");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task WithoutJavaScriptTheFormPostsTheChosenFilesAsMultipartData(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await OpenStaticAsync(context, mode);
        var dialogs = new FileDialogs(page);
        KeyboardDriver keys = page.Keys();
        ILocator input = page.Locator("#fdz-form-files");

        // The plain control: one file input with the attributes of the zone, and no area, list or button beside it.
        await Expect(page.Locator("main .fl-file-drop-zone__area, main .fl-file-drop-zone__title")).ToHaveCountAsync(0);
        await Expect(page.Locator(".fl-file-drop-zone:has(> #fdz-form-files) > *")).ToHaveCountAsync(2);
        await Expect(input).ToHaveAttributeAsync("type", "file");
        await Expect(input).ToHaveAttributeAsync("name", "documents");
        await Expect(input).ToHaveAttributeAsync("accept", ".txt,.pdf");
        await Expect(input).ToHaveAttributeAsync("multiple", "");
        await Expect(input).ToHaveAccessibleNameAsync("Documents");
        await Expect(input).ToHaveAccessibleDescriptionAsync("Up to 48 KB in all. Nothing is stored. TXT or PDF");
        await Expect(page.Locator("#fdz-form-cover")).ToBeDisabledAsync();
        await Expect(page.Locator("#fdz-form")).ToHaveAttributeAsync("enctype", "multipart/form-data");
        await FieldIdentity.AssertAsync(page);

        // Reached with Tab from the control before it, as a keyboard user reaches it.
        await page.Locator("#fdz-statuses").FocusAsync();
        await keys.TabToAsync("#fdz-form-files", 5);
        await keys.AssertFocusNameAsync("Documents");
        IFileChooser chooser = await dialogs.OpenedByAsync(() => keys.PressAsync("Enter"));
        Assert.True(chooser.IsMultiple);
        await chooser.SetFilesAsync([File("upload-fixture.txt", Fixture), File("second.pdf", new byte[1500], "application/pdf")]);
        await keys.TabToAsync("#fdz-upload");

        IResponse response = await page.RunAndWaitForResponseAsync(() => keys.PressAsync("Enter"), IsUploadCheck);
        Assert.True(response.Ok);
        Assert.Equal("POST", response.Request.Method);
        Assert.StartsWith("multipart/form-data; boundary=", await response.Request.HeaderValueAsync("content-type"), StringComparison.Ordinal);
        Assert.EndsWith($"/{mode.Segment()}/upload-check", new Uri(response.Url).AbsolutePath, StringComparison.Ordinal);

        // The endpoint answers with what it was sent: the field, the name and the length of each file.
        await Expect(page.Locator("#upload-count")).ToHaveTextAsync("Files received: 2. Nothing was stored.");
        ILocator received = page.Locator("#upload-files > li");
        await Expect(received).ToHaveTextAsync([$"documents: upload-fixture.txt, {Fixture.Length} bytes", "documents: second.pdf, 1500 bytes"]);
        await Expect(received.First).ToHaveAttributeAsync("data-field", "documents");
        await Expect(received.First).ToHaveAttributeAsync("data-name", "upload-fixture.txt");
        await Expect(received.First).ToHaveAttributeAsync("data-length", Fixture.Length.ToString(System.Globalization.CultureInfo.InvariantCulture));

        await page.GetByRole(AriaRole.Link, new() { Name = "Back to the file drop zone" }).ClickAsync();
        await Expect(page.Locator("main h1")).ToHaveTextAsync("File drop zone");
    }

    [Theory]
    [ModeData(RenderMode.Static)]
    public async Task TheUploadCheckRefusesABodyOverItsLimitAndAPostWithoutAToken(RenderMode mode)
    {
        await using IBrowserContext context = await gallery.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        IPage page = await OpenStaticAsync(context, mode);
        // A body under the limit is the control: it is answered.
        await page.Locator("#fdz-form-files").SetInputFilesAsync([File("fits.txt", new byte[40 * 1024])]);
        IResponse response = await page.RunAndWaitForResponseAsync(() => page.Locator("#fdz-upload").ClickAsync(), IsUploadCheck);
        Assert.True(response.Ok);
        await Expect(page.Locator("#upload-files > li")).ToHaveTextAsync(["documents: fits.txt, 40960 bytes"]);

        // The limit stops the read of a larger body. The token check was the reader, so it answers that the request is bad.
        await page.GoBackAsync();
        await page.Locator("#fdz-form-files").SetInputFilesAsync([File("large.txt", new byte[64 * 1024])]);
        response = await page.RunAndWaitForResponseAsync(() => page.Locator("#fdz-upload").ClickAsync(), IsUploadCheck);
        Assert.Equal(400, response.Status);
        await Expect(page.Locator("#upload-files")).ToHaveCountAsync(0);

        // It was the size and not the token: the same page posts a body that fits once more, and is answered.
        await page.GoBackAsync();
        await page.Locator("#fdz-form-files").SetInputFilesAsync([File("fits-again.txt", new byte[1024])]);
        response = await page.RunAndWaitForResponseAsync(() => page.Locator("#fdz-upload").ClickAsync(), IsUploadCheck);
        Assert.True(response.Ok);
        await Expect(page.Locator("#upload-files > li")).ToHaveTextAsync(["documents: fits-again.txt, 1024 bytes"]);

        var address = new Uri(gallery.BaseAddress, $"{mode.Segment()}/upload-check");
        IAPIResponse bare = await context.APIRequest.PostAsync(address.AbsoluteUri, new()
        {
            Multipart = context.APIRequest.CreateFormData().Append("documents", File("upload-fixture.txt", Fixture)),
        });
        Assert.Equal(400, bare.Status);
    }

    [Theory]
    [ModeData]
    public async Task WorksOnAPageReachedByNavigation(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenAsync(mode, "select");
        IPage page = sample.Page;
        await FormsPage.FocusSettledAsync(page, mode);
        if (!mode.IsInteractive())
        {
            await FormsPage.ScriptReadyAsync(page);
        }
        await page.GetByRole(AriaRole.Navigation, new() { Name = "Pages" }).GetByRole(AriaRole.Link, new() { Name = "File drop zone" }).ClickAsync();
        await Expect(page.Locator("main h1")).ToHaveTextAsync("File drop zone");
        await FormsPage.FocusSettledAsync(page, mode);

        ILocator input = page.Locator(Attachments);
        if (mode.IsInteractive())
        {
            await input.SetInputFilesAsync([File("hold-nav.txt", Fixture)]);
            ILocator zone = Zone(page, Attachments);
            await Expect(zone.GetByRole(AriaRole.Progressbar, new() { Name = "Sending hold-nav.txt" })).ToBeVisibleAsync();
            await page.Locator(Attachments).FocusAsync();
            await page.Keys().TabAsync();
            await page.Keys().PressAsync("Enter");
            await Expect(zone.Locator(".fl-file-drop-zone__file")).ToHaveCountAsync(0);
            await page.Keys().AssertFocusAsync(Attachments);
            return;
        }

        // In static rendering the zone is the plain input, and the script leaves it to the browser.
        await Expect(page.Locator(".fl-file-drop-zone:has(> #fdz-attachments) > *")).ToHaveCountAsync(2);
        await Expect(page.Locator("main .fl-file-drop-zone__area")).ToHaveCountAsync(0);
        await Expect(input).ToHaveAttributeAsync("name", "attachments");
        await Expect(input).ToHaveAttributeAsync("accept", ".png,.jpg,.jpeg,.pdf,.txt");
        await input.SetInputFilesAsync([File("upload-fixture.txt", Fixture)]);
        Assert.Equal($"upload-fixture.txt:{Fixture.Length}", await input.EvaluateAsync<string>("el => [...el.files].map(file => `${file.name}:${file.size}`).join()"));
        await Expect(page.Locator("#fdz-form-note")).ToHaveCountAsync(0);
    }

    [Theory]
    [ModeData(Page = Path, Check = PageCheck.Axe)]
    public Task GalleryPassesAxe(RenderMode mode) => Accessibility.AssertNoViolationsAsync(gallery, mode, Path);

    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task AZoneThatHoldsFilesInEveryStatusPassesAxe(RenderMode mode)
    {
        await using GalleryPage sample = await OpenAsync(mode, new() { Theme = "dark", Direction = "rtl" });
        IPage page = sample.Page;
        await page.Locator(Attachments).SetInputFilesAsync([File("hold-a.txt", [1]), File("fail-b.txt", [1]), File("c.txt", [1]), File("d.exe", [1])]);
        await Expect(page.Locator("#fdz-attachments-value")).ToHaveTextAsync("hold-a.txt Sending, fail-b.txt Failed, c.txt Done, d.exe Rejected");
        await Accessibility.AssertNoViolationsAsync(page);
    }

    [Theory]
    [ModeData(Page = Path, Check = PageCheck.Look)]
    public async Task BothDensitiesReflowAndKeepTargetsAtLeast24By24(RenderMode mode)
    {
        foreach (string density in new[] { "comfortable", "compact" })
        {
            await using GalleryPage sample = await OpenAsync(mode, new() { Density = density, Theme = "dark", Direction = "rtl", Width = 320 });
            IPage page = sample.Page;
            if (mode.IsInteractive())
            {
                // A long name is cut, and the actions of a row stay whole.
                await page.Locator(Attachments).SetInputFilesAsync(
                    [File("hold-a-file-with-a-name-that-is-far-too-long-for-a-narrow-page.txt", [1]), File("fail-b.txt", [1]), File("c.txt", [1])]);
                await Expect(page.Locator("#fdz-attachments-value")).ToContainTextAsync("fail-b.txt Failed, c.txt Done");
            }
            await Wcag.AssertTargetSizesAsync(page);
            await Wcag.AssertNoHorizontalScrollAsync(page);
            await FieldIdentity.AssertAsync(page);
        }
    }

    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task KeyboardFocusShowsInForcedColorsAndNothingMovesUnderReducedMotion(RenderMode mode)
    {
        await using GalleryPage sample = await OpenAsync(mode, new() { ReducedMotion = true });
        IPage page = sample.Page;
        await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active, ReducedMotion = ReducedMotion.Reduce });
        Assert.True(await page.EvaluateAsync<bool>("matchMedia('(forced-colors: active)').matches"));
        KeyboardDriver keys = page.Keys();
        ILocator zone = Zone(page, Attachments);
        await keys.StartAtTopAsync();
        // The ring is around the area, since the input that has focus lies over it unseen.
        await keys.TabToAndAssertPaintChangeAsync(Attachments, -3, zone.Locator("> .fl-file-drop-zone__area"));

        // A file on its way and one that is done; once they are listed, pointing at the zone and moving through it moves nothing.
        await page.Locator(Attachments).SetInputFilesAsync([File("hold-a.txt", new byte[2048]), File("c.txt", [1])]);
        await Expect(Row(zone, "hold-a.txt").GetByRole(AriaRole.Progressbar)).ToHaveJSPropertyAsync("position", 0.4);
        await Expect(page.Locator("#fdz-attachments-value")).ToHaveTextAsync("hold-a.txt Sending, c.txt Done");
        await Wcag.AssertNoMotionAsync(page, async () =>
        {
            await zone.Locator("> .fl-file-drop-zone__area").HoverAsync();
            await Row(zone, "hold-a.txt").GetByRole(AriaRole.Button).HoverAsync();
            await page.Locator(Attachments).FocusAsync();
            await keys.TabAsync();
            await keys.AssertFocusNameAsync("Cancel hold-a.txt");
            await keys.TabAsync();
            await keys.AssertFocusNameAsync("Remove c.txt");
        });

        // The bar of a file whose end is not known stands still, and the fill of the other one does not glide.
        ILocator bars = Zone(page, "#fdz-statuses").GetByRole(AriaRole.Progressbar);
        Assert.Equal("none", await bars.Nth(1).EvaluateAsync<string>("el => getComputedStyle(el).animationName"));
        Assert.Equal("0ms", await bars.First.EvaluateAsync<string>("el => getComputedStyle(el).getPropertyValue('--fl-duration-normal')"));
        // In forced colours the bar keeps a shape: one border in a colour of the system, and no outline beside it.
        string border = await bars.First.EvaluateAsync<string>(
            "el => getComputedStyle(el).borderTopStyle + ' ' + getComputedStyle(el).borderTopWidth + ' ' + getComputedStyle(el).outlineStyle");
        Assert.Equal("solid 1px none", border);
    }

    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task WithMotionAllowedTheBarOfAFileWhoseEndIsNotKnownTravels(RenderMode mode)
    {
        await using GalleryPage sample = await OpenAsync(mode);
        Assert.Equal("fl-progress-travel", await Zone(sample.Page, "#fdz-statuses").GetByRole(AriaRole.Progressbar).Nth(1)
            .EvaluateAsync<string>("el => getComputedStyle(el).animationName"));
    }

    private async Task<GalleryPage> OpenAsync(RenderMode mode, GalleryOptions? options = null)
    {
        GalleryPage sample = await gallery.OpenAsync(mode, Path, options);
        await FormsPage.FocusSettledAsync(sample.Page, mode);
        return sample;
    }

    private async Task<IPage> OpenStaticAsync(IBrowserContext context, RenderMode mode)
    {
        IPage page = await context.NewPageAsync();
        var address = new Uri(gallery.BaseAddress, $"{mode.Segment()}/{Path}");
        IResponse? response = await page.GotoAsync(address.AbsoluteUri);
        Assert.True(response?.Ok);
        Assert.True(await page.EvaluateAsync<bool>("matchMedia('(scripting: none)').matches"));
        return page;
    }

    // Playwright starts to intercept the dialog of the browser when a page gets its first listener, and does not wait for
    // the browser to say so. A listener that is added with the key press can lose that race on a slow machine, and the
    // dialog then opens unseen. So a test listens from the start, and the browser has long answered when the key is pressed.
    private sealed class FileDialogs
    {
        private readonly Channel<IFileChooser> _opened = Channel.CreateUnbounded<IFileChooser>();

        public FileDialogs(IPage page) => page.FileChooser += (_, chooser) => _opened.Writer.TryWrite(chooser);

        public async Task<IFileChooser> OpenedByAsync(Func<Task> open)
        {
            await open();
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            limit.CancelAfter(TimeSpan.FromSeconds(15));
            try
            {
                return await _opened.Reader.ReadAsync(limit.Token);
            }
            catch (OperationCanceledException)
            {
                throw new Xunit.Sdk.XunitException("The key did not open the file dialog of the browser.");
            }
        }
    }

    private static FilePayload File(string name, byte[] content, string type = "text/plain") => new() { Name = name, MimeType = type, Buffer = content };

    private static bool IsUploadCheck(IResponse response) => new Uri(response.Url).AbsolutePath.EndsWith("/upload-check", StringComparison.Ordinal);

    // The zone of the input with this id; the id moves to a new input after each choice, and the zone stays.
    private static ILocator Zone(IPage page, string input) => page.Locator($".fl-file-drop-zone:has(> .fl-file-drop-zone__area > {input})");

    private static ILocator Names(ILocator zone) => zone.Locator(".fl-file-drop-zone__file > .fl-file-drop-zone__name");

    private static ILocator Row(ILocator zone, string name) =>
        zone.Locator(".fl-file-drop-zone__file").Filter(new() { Has = zone.Page.GetByText(name, new() { Exact = true }) });
}
