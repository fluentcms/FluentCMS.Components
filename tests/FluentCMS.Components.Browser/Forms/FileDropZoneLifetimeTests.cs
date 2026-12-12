using System.Text;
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
