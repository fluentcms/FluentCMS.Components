using System.Text;
using System.Threading.Channels;
using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Forms;

// How long a retired input stays: for as long as the host holds a file it brought, whatever the host answers, and
// across a change of the trigger. The page is a host that answers a choice the way the pressed button says.
public sealed class FileDropZoneLifetimeTests(GalleryFixture gallery)
{
    private const string Path = "file-drop-zone-lifetimes";
    private const string Input = "#fdzl-files";

    private static readonly byte[] Fixture = Encoding.UTF8.GetBytes("FluentCMS.Components upload fixture\n");

    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task AChoiceTheHostDoesNotHoldLeavesNoInputBehindAndALateAnswerKeepsIt(RenderMode mode)
    {
        await using GalleryPage sample = await OpenAsync(mode);
        IPage page = sample.Page;
        ILocator inputs = page.Locator(".fl-file-drop-zone input[type=file]");
        ILocator answers = page.Locator("#fdzl-answers");
        int answered = 0;

        foreach ((string answer, int size) in new[] { ("refuse", 1), ("refuse", 1), ("filter", 200), ("filter", 200), ("store", 1), ("store", 1) })
        {
            await page.Locator($"#fdzl-{answer}").ClickAsync();
            await page.Locator(Input).SetInputFilesAsync([File($"{answer}-{answered}.txt", new byte[size])]);
            await Expect(answers).ToHaveTextAsync($"{++answered}");
            await Expect(inputs).ToHaveCountAsync(1);
        }
        await Expect(page.Locator("#fdzl-value")).ToHaveTextAsync("store-4.txt Done, store-5.txt Done");

        // A host that stores the list after an await renders with its old list meanwhile, and the choice waits for it.
        await page.Locator("#fdzl-late").ClickAsync();
        await page.Locator(Input).SetInputFilesAsync([File("late.txt", Fixture)]);
        await Expect(inputs).ToHaveCountAsync(2);
        await page.Locator("#fdzl-release").ClickAsync();
        await Expect(answers).ToHaveTextAsync($"{++answered}");
        await Expect(page.Locator("#fdzl-value")).ToContainTextAsync("late.txt Added");
        await Expect(inputs).ToHaveCountAsync(2);
        await page.Locator("#fdzl-read").ClickAsync();
        await Expect(page.Locator("#fdzl-log")).ToHaveTextAsync($"read late.txt {Fixture.Length} bytes");
    }

    [Theory]
    [ModeData(RenderMode.Server, RenderMode.Wasm)]
    public async Task AFileHeldCanStillBeReadAfterTheTriggerComesAndGoes(RenderMode mode)
    {
        await using GalleryPage sample = await OpenAsync(mode);
        IPage page = sample.Page;
        ILocator log = page.Locator("#fdzl-log");

        await page.Locator(Input).SetInputFilesAsync([File("upload-fixture.txt", Fixture)]);
        await Expect(page.Locator("#fdzl-value")).ToHaveTextAsync("upload-fixture.txt Added");

        await page.Locator("#fdzl-toggle").ClickAsync();
        await Expect(page.Locator(".fl-file-drop-zone__trigger > #fdzl-browse")).ToBeVisibleAsync();
        await page.Locator("#fdzl-read").ClickAsync();
        await Expect(log).ToHaveTextAsync($"read upload-fixture.txt {Fixture.Length} bytes");

        await page.Locator(Input).SetInputFilesAsync([File("more.txt", "more"u8.ToArray())]);
        await Expect(page.Locator("#fdzl-value")).ToHaveTextAsync("upload-fixture.txt Added, more.txt Added");
        await page.Locator("#fdzl-toggle").ClickAsync();
        await Expect(page.Locator(".fl-file-drop-zone__area")).ToBeVisibleAsync();
        await page.Locator("#fdzl-read").ClickAsync();
        await Expect(log).ToHaveTextAsync($"read upload-fixture.txt {Fixture.Length} bytes; read more.txt 4 bytes");
    }

    // On a slow circuit a person may choose again before .NET has rendered the input that takes the place of the one that
    // took a choice. That input opens no dialog and takes no more files, so the files of the first choice stay readable.
    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task ASecondChoiceBeforeTheNextRenderLeavesTheFirstReadable(RenderMode mode)
    {
        await using GalleryPage sample = await gallery.OpenBlankAsync("");
        IPage page = sample.Page;
        var gate = new object();
        var held = new List<(IWebSocketRoute Browser, byte[] Bytes)>();
        bool hold = false;
        await page.RouteWebSocketAsync("**/_blazor?*", browser =>
        {
            IWebSocketRoute server = browser.ConnectToServer();
            server.OnMessage(frame =>
            {
                if (frame.Binary is not { } bytes)
                {
                    browser.Send(frame.Text!);
                    return;
                }
                lock (gate)
                {
                    // Only the renders of .NET wait; the rest of the traffic flows.
                    if (hold && bytes.AsSpan().IndexOf("JS.RenderBatch"u8) >= 0)
                    {
                        held.Add((browser, bytes));
                    }
                    else
                    {
                        browser.Send(bytes);
                    }
                }
            });
        });
        var choosers = Channel.CreateUnbounded<IFileChooser>();
        page.FileChooser += (_, chooser) => choosers.Writer.TryWrite(chooser);

        Assert.True((await page.GotoAsync(new Uri(gallery.BaseAddress, $"{mode.Segment()}/{Path}").AbsoluteUri))?.Ok);
        await Expect(page.Locator("main")).ToHaveAttributeAsync("data-interactive", "true", new() { Timeout = 30_000 });
        await FormsPage.FocusSettledAsync(page, mode);
        ILocator input = page.Locator(Input);
        ILocator value = page.Locator("#fdzl-value");
        ILocator log = page.Locator("#fdzl-log");
        await InputReadyAsync();

        lock (gate)
        {
            hold = true;
        }
        await input.ClickAsync();
        await (await NextChooserAsync()).SetFilesAsync([File("first.txt", Fixture)]);
        await page.WaitForFunctionAsync("() => document.querySelector('.fl-file-drop-zone__area > input[type=file]').files.length === 1");

        // The input that took the choice is still the one in the page: a click opens nothing and a drop is refused.
        Assert.True(await input.EvaluateAsync<bool>("input => !input.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true }))"));
        await input.ClickAsync();
        Assert.True(await input.EvaluateAsync<bool>("""
            input => {
              const data = new DataTransfer();
              data.items.add(new File(['x'], 'dropped.txt', { type: 'text/plain' }));
              return ['dragover', 'drop'].every(type => !input.dispatchEvent(new DragEvent(type, { bubbles: true, cancelable: true, dataTransfer: data })));
            }
            """));
        // Files that still reach it, as a script gives them, do not take the place of the first choice.
        await input.SetInputFilesAsync([File("second.txt", "second"u8.ToArray())]);

        lock (gate)
        {
            hold = false;
            foreach ((IWebSocketRoute browser, byte[] bytes) in held)
            {
                browser.Send(bytes);
            }
            held.Clear();
        }
        await Expect(value).ToHaveTextAsync("first.txt Added");
        await page.Locator("#fdzl-read").ClickAsync();
        await Expect(log).ToHaveTextAsync($"read first.txt {Fixture.Length} bytes");
        Assert.False(choosers.Reader.TryRead(out _), "A click on the busy input opened the file dialog.");

        // The new input takes the second choice, and the input of the first is kept until its file is removed.
        await InputReadyAsync();
        await input.ClickAsync();
        await (await NextChooserAsync()).SetFilesAsync([File("second.txt", "second"u8.ToArray())]);
        await Expect(value).ToHaveTextAsync("first.txt Added, second.txt Added");
        await page.Locator("button[aria-label='Remove first.txt']").ClickAsync();
        await Expect(value).ToHaveTextAsync("second.txt Added");
        await page.Locator("#fdzl-read").ClickAsync();
        await Expect(log).ToHaveTextAsync("read second.txt 6 bytes");

        Task InputReadyAsync() => page.WaitForFunctionAsync($"() => document.querySelector('{Input}')?._blazorInputFileNextFileId !== undefined");

        Task<IFileChooser> NextChooserAsync() => choosers.Reader.ReadAsync(TestContext.Current.CancellationToken).AsTask()
            .WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
    }

    // A trigger whose input is busy, or not yet started by InputFile, opens nothing, and says nothing in the console.
    [Theory]
    [ModeData(RenderMode.Server)]
    public async Task AClickInATriggerWhoseInputIsNotReadyOpensNothingAndThrowsNothing(RenderMode mode)
    {
        await using GalleryPage sample = await OpenAsync(mode);
        IPage page = sample.Page;
        var errors = new List<string>();
        page.PageError += (_, message) => errors.Add(message);
        page.Console += (_, message) =>
        {
            if (message.Type == "error")
            {
                errors.Add(message.Text);
            }
        };
        int opened = 0;
        page.FileChooser += (_, _) => opened++;
        await FormsPage.ScriptReadyAsync(page);

        await page.EvaluateAsync("""
            () => {
              const zone = document.createElement('div');
              zone.className = 'fl-file-drop-zone';
              zone.innerHTML = '<div class="fl-file-drop-zone__trigger"><button type="button" id="fdzl-early">Early</button><input type="file" class="fl-file-drop-zone__input"></div>';
              document.body.append(zone);
            }
            """);
        await page.Locator("#fdzl-early").ClickAsync();

        await page.Locator("#fdzl-toggle").ClickAsync();
        ILocator browse = page.Locator("#fdzl-browse");
        await Expect(browse).ToBeVisibleAsync();
        await page.WaitForFunctionAsync($"() => document.querySelector('{Input}')._blazorInputFileNextFileId !== undefined");
        // Files in the active input that .NET has not answered yet: the input is busy.
        await page.Locator(Input).EvaluateAsync("input => { const data = new DataTransfer(); data.items.add(new File(['x'], 'busy.txt')); input.files = data.files; }");
        await browse.ClickAsync();

        await page.Locator(Input).EvaluateAsync("input => { input.value = ''; }");
        await page.RunAndWaitForFileChooserAsync(() => browse.ClickAsync());
        Assert.Equal(1, opened);
        Assert.Empty(errors);
    }

    private async Task<GalleryPage> OpenAsync(RenderMode mode)
    {
        GalleryPage sample = await gallery.OpenAsync(mode, Path);
        await FormsPage.FocusSettledAsync(sample.Page, mode);
        return sample;
    }

    private static FilePayload File(string name, byte[] content) => new() { Name = name, MimeType = "text/plain", Buffer = content };
}
