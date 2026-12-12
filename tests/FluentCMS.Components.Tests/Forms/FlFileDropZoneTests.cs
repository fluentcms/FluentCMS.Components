using System.Linq.Expressions;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;

namespace FluentCMS.Components.Tests.Forms;

public sealed class FlFileDropZoneTests : IDisposable
{
    private readonly BunitContext _context = new();
    private readonly Upload _model = new();
    private readonly List<string> _heard = [];

    public FlFileDropZoneTests() => _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));

    [Fact]
    public void RendersTheAreaAroundALabelledNativeFileInput()
    {
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Attachments").Add(f => f.Help, "Up to five files.")
            .AddChildContent<FlFileDropZone>(c => Zone(c).Add(z => z.Multiple, true).Add(z => z.Accept, ".png,.pdf").Add(z => z.Help, "PNG or PDF, up to 10 MB each")
                .AddUnmatched("id", "files").AddUnmatched("class", "host-zone").AddUnmatched("data-host", "kept")));

        IElement zone = cut.Find("div.fl-file-drop-zone");
        Assert.Equal("fl-file-drop-zone host-zone", zone.ClassName);
        IElement input = Assert.Single(cut.FindAll("div.fl-file-drop-zone > div.fl-file-drop-zone__area > input"));
        Assert.Equal("file", input.GetAttribute("type"));
        Assert.Equal("fl-file-drop-zone__input", input.ClassName);
        Assert.Equal("files", input.Id);
        Assert.Equal("_model.Files", input.GetAttribute("name"));
        Assert.True(input.HasAttribute("multiple"));
        Assert.Equal(".png,.pdf", input.GetAttribute("accept"));
        Assert.Equal("kept", input.GetAttribute("data-host"));
        Assert.Equal("files__help files__hint", input.GetAttribute("aria-describedby"));
        Assert.False(input.HasAttribute("disabled"));
        Assert.False(input.HasAttribute("required"));
        Assert.False(input.HasAttribute("aria-invalid"));
        Assert.Equal("files", cut.Find("label.fl-field__label").GetAttribute("for"));

        Assert.Equal(["Drop files here, or browse", "Drop the files to add them"], cut.FindAll(".fl-file-drop-zone__area > p.fl-file-drop-zone__title").Select(title => title.TextContent));
        Assert.Equal("browse", cut.Find(".fl-file-drop-zone__title > span.fl-file-drop-zone__browse").TextContent);
        Assert.Equal("fl-file-drop-zone__title fl-file-drop-zone__title--over", cut.FindAll(".fl-file-drop-zone__title")[1].ClassName);
        Assert.Equal(2, cut.FindAll(".fl-file-drop-zone__area > svg.fl-icon.fl-icon--l.fl-file-drop-zone__icon[aria-hidden=true]").Count);
        Assert.Single(cut.FindAll("svg.fl-file-drop-zone__icon--over"));
        Assert.Equal("PNG or PDF, up to 10 MB each", cut.Find("p.fl-file-drop-zone__hint#files__hint").TextContent);

        IElement list = cut.Find("div.fl-file-drop-zone > ul.fl-file-drop-zone__list");
        Assert.Equal("Files", list.GetAttribute("aria-label"));
        Assert.Equal("polite", list.GetAttribute("aria-live"));
        Assert.Empty(list.Children);
        FieldAssert.Wired(cut.Find(".fl-field"));
    }

    [Fact]
    public void OneFileHasItsOwnWordsAndNoMultiple()
    {
        var cut = _context.Render<FlFileDropZone>(p => Zone(p).AddUnmatched("aria-label", "Logo").AddUnmatched("name", "logo"));

        IElement input = cut.Find("input[type=file]");
        Assert.False(input.HasAttribute("multiple"));
        Assert.False(input.HasAttribute("accept"));
        Assert.Equal("logo", input.GetAttribute("name"));
        Assert.Equal("Logo", input.GetAttribute("aria-label"));
        Assert.False(input.HasAttribute("aria-describedby"));
        Assert.Equal(["Drop a file here, or browse", "Drop the file to add it"], cut.FindAll("p.fl-file-drop-zone__title").Select(title => title.TextContent));
        Assert.Empty(cut.FindAll(".fl-file-drop-zone__hint"));
    }

    [Fact]
    public void ATitleOfTheHostReplacesTheWordsAtRest()
    {
        var cut = _context.Render<FlFileDropZone>(p => Zone(p).Add(z => z.Title, "Add the signed contract").AddUnmatched("aria-label", "Contract"));

        Assert.Equal("Add the signed contract", cut.FindAll("p.fl-file-drop-zone__title")[0].TextContent);
        Assert.Empty(cut.FindAll(".fl-file-drop-zone__browse"));
    }

    [Fact]
    public void WithoutAnInteractiveModeItIsThePlainInputThatPostsWithItsForm()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Static", false));
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Attachments").Add(f => f.Required, true)
            .AddChildContent<FlFileDropZone>(c => Zone(c).Add(z => z.Multiple, true).Add(z => z.Accept, "image/*").Add(z => z.Help, "Images only")
                .AddUnmatched("id", "files").AddUnmatched("NAME", "attachments")));

        IElement input = Assert.Single(cut.FindAll("div.fl-file-drop-zone > input.fl-file-drop-zone__input[type=file]"));
        Assert.Equal("files", input.Id);
        Assert.Equal("attachments", input.GetAttribute("name"));
        Assert.True(input.HasAttribute("multiple"));
        Assert.True(input.HasAttribute("required"));
        Assert.Equal("image/*", input.GetAttribute("accept"));
        Assert.Equal("files__hint", input.GetAttribute("aria-describedby"));
        Assert.Equal("Images only", cut.Find("div.fl-file-drop-zone > p.fl-file-drop-zone__hint#files__hint").TextContent);
        Assert.Empty(cut.FindAll(".fl-file-drop-zone__area, .fl-file-drop-zone__list, .fl-file-drop-zone__title, button"));
        Assert.Empty(cut.FindComponents<InputFile>());
        FieldAssert.Wired(cut.Find(".fl-field"));
    }

    [Fact]
    public void WithoutAnInteractiveModeTheFilesOfTheHostAreListedWithoutActions()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Static", false));
        _model.Files = [new("a", "report.pdf", 2048) { Status = FlFileStatus.Done }, new("b", "photo.png", 10) { Status = FlFileStatus.Failed, Error = "Not a PDF." }];
        var cut = _context.Render<FlFileDropZone>(p => Zone(p).Add(z => z.Multiple, true).Add(z => z.OnRetry, _ => { }).AddUnmatched("aria-label", "Files"));

        IElement list = cut.Find("ul.fl-file-drop-zone__list");
        Assert.False(list.HasAttribute("aria-live"));
        Assert.Equal(["report.pdf", "photo.png"], cut.FindAll(".fl-file-drop-zone__name").Select(name => name.TextContent));
        Assert.Equal("Not a PDF.", cut.Find(".fl-file-drop-zone__error").TextContent);
        Assert.Empty(cut.FindAll("button, .fl-file-drop-zone__actions"));
    }

    [Fact]
    public void ChoosingFilesAddsThemToTheBoundValueAndHandsThemToTheHost()
    {
        var cut = _context.Render<FlFileDropZone>(p => Heard(Zone(p)).Add(z => z.Multiple, true).AddUnmatched("id", "files"));

        Choose(cut, File("notes.txt", 26), File("plan.pdf", 3 * 1048576 / 2, "application/pdf"));

        Assert.Equal(["notes.txt", "plan.pdf"], _model.Files.Select(file => file.Name));
        Assert.All(_model.Files, file => Assert.Equal(FlFileStatus.Added, file.Status));
        Assert.All(_model.Files, file => Assert.NotNull(file.BrowserFile));
        Assert.Equal(["text/plain", "application/pdf"], _model.Files.Select(file => file.ContentType));
        Assert.Equal(26, _model.Files[0].Size);
        Assert.Equal(2, _model.Files.Select(file => file.Id).Distinct().Count());
        Assert.Equal(["added notes.txt, plan.pdf"], _heard);

        Assert.Equal(["notes.txt", "plan.pdf"], cut.FindAll("li.fl-file-drop-zone__file > .fl-file-drop-zone__name").Select(name => name.TextContent));
        Assert.Equal(["1 KB", "1.5 MB"], cut.FindAll("li > span.fl-file-drop-zone__meta").Select(meta => meta.TextContent));
        Assert.Equal(["Remove notes.txt", "Remove plan.pdf"], cut.FindAll("li button").Select(button => button.GetAttribute("aria-label")));
        Assert.All(cut.FindAll("li button"), button => Assert.Equal("button", button.GetAttribute("type")));

        // A later choice is added after the files held.
        Choose(cut, File("more.txt", 1));
        Assert.Equal(["notes.txt", "plan.pdf", "more.txt"], _model.Files.Select(file => file.Name));
        Assert.Equal(["added notes.txt, plan.pdf", "added more.txt"], _heard);
    }

    [Fact]
    public void EachChoiceRetiresItsInputAndKeepsItWhileTheZoneHoldsOneOfItsFiles()
    {
        var cut = _context.Render<FlFileDropZone>(p => Zone(p).Add(z => z.Multiple, true).AddUnmatched("id", "files").AddUnmatched("name", "attachments"));
        InputFile first = cut.FindComponent<InputFile>().Instance;
        IReadOnlyList<FlFile> before = _model.Files;

        Choose(cut, File("a.txt", 1), File("b.txt", 1));
        // A host that stores the new list late renders once more with the old one. The choice is not forgotten for that.
        cut.Render(p => p.Add(z => z.Value, before));
        Assert.Equal(2, cut.FindAll("input[type=file]").Count);
        cut.Render(p => p.Add(z => z.Value, _model.Files));

        IReadOnlyList<IElement> inputs = cut.FindAll(".fl-file-drop-zone__area > input[type=file]");
        Assert.Equal(2, inputs.Count);
        // The retired input keeps its files for the host to read, and is no control of the form any more.
        Assert.True(inputs[0].HasAttribute("hidden"));
        Assert.True(inputs[0].HasAttribute("disabled"));
        Assert.False(inputs[0].HasAttribute("id"));
        Assert.False(inputs[0].HasAttribute("name"));
        Assert.False(inputs[0].HasAttribute("class"));
        Assert.Equal("files", inputs[1].Id);
        Assert.Equal("attachments", inputs[1].GetAttribute("name"));
        Assert.False(inputs[1].HasAttribute("hidden"));
        Assert.Same(first, cut.FindComponents<InputFile>()[0].Instance);

        cut.Find("button[aria-label='Remove a.txt']").Click();
        cut.Render(p => p.Add(z => z.Value, _model.Files));
        Assert.Equal(2, cut.FindAll("input[type=file]").Count);
        cut.Find("button[aria-label='Remove b.txt']").Click();
        cut.Render(p => p.Add(z => z.Value, _model.Files));
        Assert.Equal("files", Assert.Single(cut.FindAll("input[type=file]")).Id);
        Assert.NotSame(first, cut.FindComponent<InputFile>().Instance);
    }

    [Fact]
    public async Task AHostThatStoresTheListAfterAnAwaitKeepsTheInputOfTheChoice()
    {
        var stored = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cut = _context.Render<Host>(p => p.Add(h => h.Answer, async (held, proposed) =>
        {
            await stored.Task;
            return proposed;
        }));

        Task choice = Pick(cut, new Picked("late.txt", 1));
        // The host rendered with its old list while it waits: the choice is not decided by that.
        Assert.Equal(2, cut.FindAll("input[type=file]").Count);

        await cut.InvokeAsync(stored.SetResult);
        await choice;
        Assert.Equal(["late.txt"], cut.Instance.Files.Select(file => file.Name));
        Assert.Equal(2, cut.FindAll("input[type=file]").Count);
    }

    // A choice whose files the host does not hold once it has answered leaves at once: a host that refuses it, filters out
    // its refused files or stores the files as data of its own will never hold them, so their input would stay for good.
    [Theory]
    [InlineData("refuse")]
    [InlineData("refuse later")]
    [InlineData("filter")]
    [InlineData("store")]
    public async Task AChoiceTheHostDoesNotHoldLeavesNoInputBehind(string answer)
    {
        var cut = _context.Render<Host>(p => p.Add(h => h.Answer, async (held, proposed) => answer switch
        {
            "refuse" => held,
            "refuse later" => await Task.Run(() => held),
            "filter" => [.. proposed.Where(file => file.Status != FlFileStatus.Rejected)],
            _ => [.. proposed.Select(file => file.BrowserFile is null ? file : new FlFile(file.Id, file.Name, file.Size) { Status = FlFileStatus.Done })],
        }));

        foreach (string name in new[] { "a.txt", "b.txt", "c.txt" })
        {
            // Larger than MaxSize, for a host that filters out what the zone refused.
            await Pick(cut, new Picked(name, answer == "filter" ? 11 : 1));
            Assert.Single(cut.FindAll("input[type=file]"));
        }
        Assert.Equal(answer == "store" ? ["a.txt", "b.txt", "c.txt"] : [], cut.Instance.Files.Select(file => file.Name));
        Assert.Equal(answer == "store" ? 3 : 0, cut.FindAll("li.fl-file-drop-zone__file").Count);
    }

    [Fact]
    public async Task AFilteredChoiceKeepsItsInputWhileTheHostHoldsOneOfItsFiles()
    {
        var cut = _context.Render<Host>(p => p.Add(h => h.Answer, (held, proposed) =>
            Task.FromResult<IReadOnlyList<FlFile>>([.. proposed.Where(file => file.Status != FlFileStatus.Rejected)])));

        await Pick(cut, new Picked("kept.txt", 1), new Picked("large.txt", 11));
        Assert.Equal(["kept.txt"], cut.Instance.Files.Select(file => file.Name));
        Assert.Equal(2, cut.FindAll("input[type=file]").Count);
    }

    // A change that the server hears after it retired the input belongs to that input, which holds its files.
    [Fact]
    public async Task AChoiceOfARetiredInputIsKeptWithThatInput()
    {
        var cut = _context.Render<Host>(p => p.Add(h => h.Answer, (held, proposed) => Task.FromResult(proposed)));
        IRenderedComponent<InputFile> first = cut.FindComponent<InputFile>();
        await Pick(cut, new Picked("a.txt", 1));
        InputFile current = cut.FindComponents<InputFile>()[^1].Instance;

        await cut.InvokeAsync(() => first.Instance.OnChange.InvokeAsync(new InputFileChangeEventArgs([new Picked("b.txt", 1)])));
        Assert.Equal(["a.txt", "b.txt"], cut.Instance.Files.Select(file => file.Name));
        Assert.Equal([first.Instance, current], cut.FindComponents<InputFile>().Select(input => input.Instance));

        cut.Find("button[aria-label='Remove a.txt']").Click();
        Assert.Equal([first.Instance, current], cut.FindComponents<InputFile>().Select(input => input.Instance));
        cut.Find("button[aria-label='Remove b.txt']").Click();
        Assert.Same(current, cut.FindComponent<InputFile>().Instance);
    }

    // The area and the trigger are one element, so a change of ChildContent keeps the inputs that hold the files.
    [Fact]
    public async Task AChangeOfChildContentKeepsTheInputsOfTheFilesHeld()
    {
        var cut = _context.Render<Host>(p => p.Add(h => h.Answer, (held, proposed) => Task.FromResult(proposed)));
        await Pick(cut, new Picked("a.txt", 1));
        await Pick(cut, new Picked("b.txt", 1));
        IReadOnlyList<InputFile> inputs = [.. cut.FindComponents<InputFile>().Select(input => input.Instance)];
        Assert.Equal(3, inputs.Count);

        await cut.InvokeAsync(cut.Instance.ToggleTrigger);
        Assert.Equal(inputs, cut.FindComponents<InputFile>().Select(input => input.Instance));
        Assert.Equal(3, cut.FindAll("div.fl-file-drop-zone__trigger > input[type=file]").Count);
        Assert.Empty(cut.FindAll(".fl-file-drop-zone__area"));

        await cut.InvokeAsync(cut.Instance.ToggleTrigger);
        Assert.Equal(inputs, cut.FindComponents<InputFile>().Select(input => input.Instance));
        Assert.Equal(3, cut.FindAll("div.fl-file-drop-zone__area > input[type=file]").Count);
        Assert.Equal(["a.txt", "b.txt"], cut.Instance.Files.Select(file => file.BrowserFile!.Name));
    }

    // An element marked with data-fl-file-drop or data-fl-file-paste names the zone by this id, and the script gives the
    // files to the element that has it. So after any number of choices one input has it, and that input takes files.
    [Fact]
    public void AfterEveryChoiceOnlyTheActiveInputCarriesTheIdThatASurfaceNames()
    {
        var cut = _context.Render<FlFileDropZone>(p => Zone(p).Add(z => z.Multiple, true).AddUnmatched("id", "media"));

        foreach (string name in new[] { "a.txt", "b.txt", "c.png" })
        {
            Choose(cut, File(name, 1));
            cut.Render(p => p.Add(z => z.Value, _model.Files));

            IReadOnlyList<IElement> inputs = cut.FindAll("input[type=file]");
            IElement named = Assert.Single(cut.FindAll("#media"));
            Assert.Same(inputs[^1], named);
            Assert.False(named.HasAttribute("disabled") || named.HasAttribute("hidden"));
            Assert.All(inputs.SkipLast(1), retired => Assert.True(retired.HasAttribute("disabled") && retired.HasAttribute("hidden")));
        }
        Assert.Equal(4, cut.FindAll("input[type=file]").Count);
    }

    [Fact]
    public void AFileThatIsTooLargeOfAnotherTypeOrOneTooManyIsListedAsRefusedAndNotHandedOver()
    {
        var cut = _context.Render<FlFileDropZone>(p => Heard(Zone(p)).Add(z => z.Multiple, true).Add(z => z.Accept, ".txt, image/*,application/pdf")
            .Add(z => z.MaxSize, 2048).Add(z => z.MaxFiles, 3).AddUnmatched("aria-label", "Files"));

        Choose(cut, File("ok.TXT", 2048), File("large.txt", 2049), File("run.exe", 10, "application/octet-stream"), File("photo.png", 5, "image/png"),
            File("doc.bin", 5, "application/pdf"), File("fourth.txt", 1));

        Assert.Equal(
            [FlFileStatus.Added, FlFileStatus.Rejected, FlFileStatus.Rejected, FlFileStatus.Added, FlFileStatus.Added, FlFileStatus.Rejected],
            _model.Files.Select(file => file.Status));
        Assert.Equal(["Larger than 2 KB.", "This type of file is not accepted.", "Too many: the limit is 3."], cut.FindAll("p.fl-file-drop-zone__error").Select(error => error.TextContent));
        Assert.Equal(["added ok.TXT, photo.png, doc.bin"], _heard);
        Assert.Equal(3, cut.FindAll("li.fl-file-drop-zone__file--failed").Count);
        // A refused file can only be taken out of the list, and the host hears nothing of it.
        Assert.Equal(["Remove large.txt"], cut.FindAll("li.fl-file-drop-zone__file--failed")[0].QuerySelectorAll("button").Select(button => button.GetAttribute("aria-label")));
        cut.Find("button[aria-label='Remove large.txt']").Click();
        Assert.Equal(5, _model.Files.Count);
        Assert.Single(_heard);

        // Refused files do not count: with one of the three removed there is room for one more, and no further.
        cut.Find("button[aria-label='Remove ok.TXT']").Click();
        Choose(cut, File("fifth.txt", 1), File("sixth.txt", 1));
        Assert.Equal([FlFileStatus.Added, FlFileStatus.Rejected], _model.Files.TakeLast(2).Select(file => file.Status));
    }

    [Fact]
    public void AChoiceFarBeyondMaxBatchMakesBoundedRowsAndCountsTheRest()
    {
        int proposals = 0;
        var cut = _context.Render<FlFileDropZone>(p => Heard(p).Add(z => z.Value, _model.Files).Add(z => z.ValueExpression, () => _model.Files)
            .Add(z => z.ValueChanged, files => { proposals++; _model.Files = files; }).Add(z => z.Multiple, true).Add(z => z.MaxFiles, 3).AddUnmatched("aria-label", "Files"));
        Assert.Empty(cut.FindAll(".fl-file-drop-zone__more"));

        Choose(cut, [.. Enumerable.Range(1, 230).Select(index => File($"photo-{index}.txt", 1))]);

        Assert.Equal(100, _model.Files.Count);
        Assert.Equal(100, cut.FindAll("li.fl-file-drop-zone__file").Count);
        Assert.Equal(["photo-1.txt", "photo-100.txt"], new[] { _model.Files[0].Name, _model.Files[^1].Name });
        Assert.Equal(97, _model.Files.Count(file => file.Status == FlFileStatus.Rejected));
        Assert.Equal(1, proposals);
        Assert.Equal(["added photo-1.txt, photo-2.txt, photo-3.txt"], _heard);
        IElement more = cut.Find("div.fl-file-drop-zone > p.fl-file-drop-zone__more");
        Assert.Equal("status", more.GetAttribute("role"));
        Assert.Equal("130 more files were not added.", more.TextContent);
        Assert.Single(cut.FindAll("p.fl-file-drop-zone__more + ul.fl-file-drop-zone__list"));
    }

    [Fact]
    public void MaxBatchCountsOneChoiceAndNotTheFilesTheZoneHolds()
    {
        var cut = _context.Render<FlFileDropZone>(p => Heard(Zone(p)).Add(z => z.Multiple, true).Add(z => z.MaxBatch, 2).Add(z => z.Accept, ".txt")
            .AddUnmatched("aria-label", "Files"));

        Choose(cut, File("a.txt", 1), File("b.exe", 1), File("c.txt", 1));
        Assert.Equal(["a.txt Added", "b.exe Rejected"], _model.Files.Select(file => $"{file.Name} {file.Status}"));
        Assert.Equal("1 more file was not added.", cut.Find("p.fl-file-drop-zone__more").TextContent);

        // The next choice has its own count, and the files held stay.
        Choose(cut, File("d.txt", 1), File("e.txt", 1));
        Assert.Equal(["a.txt", "b.exe", "d.txt", "e.txt"], _model.Files.Select(file => file.Name));
        Assert.Empty(cut.FindAll("p.fl-file-drop-zone__more"));
        Assert.Equal(["added a.txt", "added d.txt, e.txt"], _heard);

        // With a trigger the count is drawn by the zone, as the host's list cannot.
        cut.Render(p => p.Add(z => z.ChildContent, (RenderFragment)(trigger => trigger.AddMarkupContent(0, "<button type=\"button\">Upload</button>"))));
        Choose(cut, File("f.txt", 1), File("g.txt", 1), File("h.txt", 1), File("i.txt", 1));
        Assert.Equal("2 more files were not added.", cut.Find("div.fl-file-drop-zone > p.fl-file-drop-zone__more").TextContent);
        Assert.Equal(6, _model.Files.Count);
    }

    [Fact]
    public void OneFileHasNoCountOfTheFilesADropBringsBeyondIt()
    {
        var cut = _context.Render<FlFileDropZone>(p => Zone(p).AddUnmatched("aria-label", "Logo"));

        Choose(cut, File("first.png", 1, "image/png"), File("second.png", 1, "image/png"));

        Assert.Equal("first.png", Assert.Single(_model.Files).Name);
        Assert.Empty(cut.FindAll("p.fl-file-drop-zone__more"));
    }

    [Fact]
    public void OneFileIsReplacedByANewChoiceAndKeptWhenTheNewOneIsRefused()
    {
        var cut = _context.Render<FlFileDropZone>(p => Heard(Zone(p)).Add(z => z.MaxSize, 100).AddUnmatched("aria-label", "Logo"));

        Choose(cut, File("first.png", 10, "image/png"));
        Choose(cut, File("second.png", 20, "image/png"));
        Assert.Equal("second.png", Assert.Single(_model.Files).Name);
        Assert.Equal(["added first.png", "removed first.png", "added second.png"], _heard);

        Choose(cut, File("huge.png", 101, "image/png"));
        Assert.Equal(["second.png Added", "huge.png Rejected"], _model.Files.Select(file => $"{file.Name} {file.Status}"));
        Choose(cut, File("vast.png", 102, "image/png"));
        Assert.Equal(["second.png Added", "vast.png Rejected"], _model.Files.Select(file => $"{file.Name} {file.Status}"));
        Assert.Equal(3, _heard.Count);

        // A drop can bring several files to an input that takes one: the first is taken.
        Choose(cut, File("third.png", 1, "image/png"), File("fourth.png", 1, "image/png"));
        Assert.Equal("third.png", Assert.Single(_model.Files).Name);
    }

    [Fact]
    public void EachStatusHasItsRowItsMarkAndItsActions()
    {
        _model.Files =
        [
            new("w", "waiting.txt", 100),
            new("s", "sending.pdf", 5000) { Status = FlFileStatus.Sending, Progress = 0.64 },
            new("u", "unknown.pdf", 3 * 1048576) { Status = FlFileStatus.Sending },
            new("d", "done.pdf", 188416) { Status = FlFileStatus.Done },
            new("f", "failed.png", 10) { Status = FlFileStatus.Failed, Error = "The connection was lost." },
            new("n", "silent.png", 10) { Status = FlFileStatus.Failed },
            new("r", "refused.zip", 10) { Status = FlFileStatus.Rejected, Error = "Larger than 10 MB." },
        ];
        var cut = _context.Render<FlFileDropZone>(p => Heard(Zone(p)).Add(z => z.Multiple, true).AddUnmatched("aria-label", "Files"));

        IReadOnlyList<IElement> rows = cut.FindAll("ul.fl-file-drop-zone__list > li");
        Assert.Equal(
            ["fl-file-drop-zone__file", "fl-file-drop-zone__file", "fl-file-drop-zone__file", "fl-file-drop-zone__file fl-file-drop-zone__file--done",
                "fl-file-drop-zone__file fl-file-drop-zone__file--failed", "fl-file-drop-zone__file fl-file-drop-zone__file--failed", "fl-file-drop-zone__file fl-file-drop-zone__file--failed"],
            rows.Select(row => row.ClassName));
        Assert.Equal([null, "true", "true", null, null, null, null], rows.Select(row => row.GetAttribute("aria-busy")));
        Assert.All(rows, row => Assert.Equal("true", row.QuerySelector(":scope > svg.fl-file-drop-zone__status")!.GetAttribute("aria-hidden")));

        Assert.Equal("1 KB", rows[0].QuerySelector(".fl-file-drop-zone__meta")!.TextContent);
        IElement bar = rows[1].QuerySelector(".fl-file-drop-zone__meta > progress.fl-progress.fl-file-drop-zone__progress")!;
        Assert.Equal("Sending sending.pdf", bar.GetAttribute("aria-label"));
        Assert.Equal("0.64", bar.GetAttribute("value"));
        Assert.Equal("1", bar.GetAttribute("max"));
        IElement figure = rows[1].QuerySelector(".fl-file-drop-zone__meta > span")!;
        // The figure follows the UI culture, as the one of FlProgress does.
        Assert.Equal(0.64.ToString("P0", System.Globalization.CultureInfo.GetCultureInfo(System.Globalization.CultureInfo.CurrentUICulture.Name)), figure.TextContent);
        Assert.Equal("true", figure.GetAttribute("aria-hidden"));
        // Without a Progress the bar has no value, and the size stands where the figure would.
        IElement running = rows[2].QuerySelector("progress")!;
        Assert.False(running.HasAttribute("value"));
        Assert.Equal("Sending unknown.pdf", running.GetAttribute("aria-label"));
        Assert.Equal("3 MB", rows[2].QuerySelector(".fl-file-drop-zone__meta > span")!.TextContent);
        Assert.False(rows[2].QuerySelector(".fl-file-drop-zone__meta > span")!.HasAttribute("aria-hidden"));
        Assert.Equal("184 KB · Sent", rows[3].QuerySelector(".fl-file-drop-zone__meta")!.TextContent);
        Assert.Equal("The connection was lost.", rows[4].QuerySelector("p.fl-file-drop-zone__error")!.TextContent);
        Assert.Equal("Could not be sent.", rows[5].QuerySelector("p.fl-file-drop-zone__error")!.TextContent);
        Assert.Equal("Larger than 10 MB.", rows[6].QuerySelector("p.fl-file-drop-zone__error")!.TextContent);

        string[][] actions = [.. rows.Select(row => row.QuerySelectorAll(".fl-file-drop-zone__actions > button.fl-button--subtle.fl-button--s.fl-button--icon")
            .Select(button => button.GetAttribute("aria-label")!).ToArray())];
        Assert.Equal(["Remove waiting.txt"], actions[0]);
        Assert.Equal(["Cancel sending.pdf"], actions[1]);
        Assert.Equal(["Remove done.pdf"], actions[3]);
        Assert.Equal(["Try failed.png again", "Remove failed.png"], actions[4]);
        Assert.Equal(["Remove refused.zip"], actions[6]);
    }

    [Fact]
    public void RemoveCancelAndRetryAreTheHostsToAnswer()
    {
        _model.Files =
        [
            new("s", "sending.pdf", 5000) { Status = FlFileStatus.Sending, Progress = 2 },
            new("f", "failed.png", 10) { Status = FlFileStatus.Failed },
            new("d", "done.pdf", 10) { Status = FlFileStatus.Done },
        ];
        var cut = _context.Render<FlFileDropZone>(p => Heard(Zone(p)).Add(z => z.Multiple, true).AddUnmatched("aria-label", "Files"));
        // A progress past the end is drawn as the end, and never throws.
        Assert.Equal("1", cut.Find("progress").GetAttribute("value"));

        cut.Find("button[aria-label='Try failed.png again']").Click();
        Assert.Equal(["retry failed.png"], _heard);
        Assert.Equal(3, _model.Files.Count);

        cut.Find("button[aria-label='Cancel sending.pdf']").Click();
        Assert.Equal(["retry failed.png", "removed sending.pdf"], _heard);
        Assert.Equal(["failed.png", "done.pdf"], _model.Files.Select(file => file.Name));
        Assert.Equal(["failed.png", "done.pdf"], cut.FindAll(".fl-file-drop-zone__name").Select(name => name.TextContent));

        cut.Find("button[aria-label='Remove done.pdf']").Click();
        Assert.Equal("failed.png", Assert.Single(_model.Files).Name);
        Assert.Equal("removed done.pdf", _heard[^1]);
    }

    [Fact]
    public void AFailedFileHasNoRetryWithoutAHostThatAnswersIt()
    {
        _model.Files = [new("f", "failed.png", 10) { Status = FlFileStatus.Failed }];
        var cut = _context.Render<FlFileDropZone>(p => Zone(p).AddUnmatched("aria-label", "Files"));

        Assert.Equal(["Remove failed.png"], cut.FindAll("li button").Select(button => button.GetAttribute("aria-label")));
    }

    [Fact]
    public void DisabledTurnsOffTheInputAndTheActionsAndTakesNoFile()
    {
        _model.Files = [new("f", "failed.png", 10) { Status = FlFileStatus.Failed }];
        var cut = _context.Render<FlFileDropZone>(p => Heard(Zone(p)).Add(z => z.Disabled, true).AddUnmatched("aria-label", "Files"));

        Assert.True(cut.Find("input[type=file]").HasAttribute("disabled"));
        Assert.All(cut.FindAll("li button"), button => Assert.True(button.HasAttribute("disabled")));
        InputFile input = cut.FindComponent<InputFile>().Instance;
        Choose(cut, File("late.txt", 1));
        Assert.Equal("failed.png", Assert.Single(_model.Files).Name);
        Assert.Empty(_heard);
        // The input took the files before the zone was disabled in the page, so it gives way all the same.
        Assert.NotSame(input, cut.FindComponent<InputFile>().Instance);
    }

    [Fact]
    public void ARequiredZoneAsksTheBrowserForAFileOnlyWhileItHoldsNone()
    {
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Contract").Add(f => f.Required, true).Add(f => f.Error, "Add the signed contract.")
            .AddChildContent<FlFileDropZone>(c => Zone(c).Add(z => z.MaxSize, 10).Add(z => z.Help, "One PDF").AddUnmatched("id", "contract")));

        IElement input = cut.Find("input#contract");
        Assert.True(input.HasAttribute("required"));
        Assert.Equal("true", input.GetAttribute("aria-invalid"));
        Assert.Equal("contract__error contract__hint", input.GetAttribute("aria-describedby"));
        Assert.Equal("Add the signed contract.", cut.Find("#contract__error").TextContent);

        // A refused file is not a file held: the next input is still required.
        ChooseIn(cut, File("large.pdf", 11));
        Assert.True(cut.Find("input#contract").HasAttribute("required"));
        ChooseIn(cut, File("signed.pdf", 5));
        Assert.False(cut.Find("input#contract").HasAttribute("required"));
        FieldAssert.Wired(cut.Find(".fl-field"));
    }

    [Fact]
    public void TheEditContextMarksTheInputAndHearsEachChange()
    {
        var editContext = new EditContext(_model);
        var messages = new ValidationMessageStore(editContext);
        var changed = new List<string>();
        editContext.OnFieldChanged += (_, args) => changed.Add(args.FieldIdentifier.FieldName);
        var cut = _context.Render<EditForm>(p => p.Add(f => f.EditContext, editContext)
            .Add(f => f.ChildContent, (RenderFragment<EditContext>)(_ => builder =>
            {
                builder.OpenComponent<FlField>(0);
                builder.AddAttribute(1, nameof(FlField.Label), "Attachments");
                builder.AddAttribute(2, nameof(FlField.ChildContent), (RenderFragment)(field =>
                {
                    field.OpenComponent<FlFileDropZone>(0);
                    field.AddAttribute(1, nameof(FlFileDropZone.Value), _model.Files);
                    field.AddAttribute(2, nameof(FlFileDropZone.ValueChanged), EventCallback.Factory.Create<IReadOnlyList<FlFile>>(this, files => _model.Files = files));
                    field.AddAttribute(3, nameof(FlFileDropZone.ValueExpression), (System.Linq.Expressions.Expression<Func<IReadOnlyList<FlFile>>>)(() => _model.Files));
                    field.CloseComponent();
                }));
                builder.CloseComponent();
            })));

        IElement input = cut.Find("input[type=file]");
        Assert.Equal("_model.Files", input.GetAttribute("name"));
        Assert.False(input.HasAttribute("aria-invalid"));

        cut.FindComponent<InputFile>().UploadFiles(File("a.txt", 1));
        Assert.Equal(["Files"], changed);

        messages.Add(editContext.Field(nameof(Upload.Files)), "Add at least two files.");
        cut.InvokeAsync(editContext.NotifyValidationStateChanged);
        input = cut.Find("input.fl-file-drop-zone__input");
        Assert.Equal("true", input.GetAttribute("aria-invalid"));
        Assert.Equal("Add at least two files.", cut.Find($"#{input.Id}__error").TextContent);
        Assert.Contains($"{input.Id}__error", input.GetAttribute("aria-describedby"), StringComparison.Ordinal);
    }

    [Fact]
    public void AHostAttributeCannotUndoWhatTheZoneOwns()
    {
        var cut = _context.Render<FlFileDropZone>(p => Zone(p).AddUnmatched("TYPE", "text").AddUnmatched("hidden", true).AddUnmatched("OnChange", "alert(1)")
            .AddUnmatched("aria-label", "Contract"));

        IElement input = cut.Find("input");
        Assert.Equal("file", input.GetAttribute("type"));
        Assert.False(input.HasAttribute("hidden"));
        Assert.False(input.HasAttribute("onchange"));
    }

    [Theory]
    [InlineData("Déposez un fichier {{ici}}, ou {0}", "Déposez un fichier {ici}, ou parcourez", true)]
    [InlineData("Déposez un fichier ici", "Déposez un fichier ici", false)]
    public void TheTitleIsFormattedAsEveryOtherText(string template, string title, bool placed)
    {
        using var context = new BunitContext();
        context.Services.AddSingleton<IFlTextProvider>(new DropText(template));
        context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        var cut = context.Render<FlFileDropZone>(p => Zone(p).AddUnmatched("aria-label", "Fichier"));

        Assert.Equal(title, cut.FindAll("p.fl-file-drop-zone__title")[0].TextContent);
        Assert.Equal(placed, cut.FindAll(".fl-file-drop-zone__browse").Count == 1);
    }

    [Fact]
    public void TextsComeFromTheProvider()
    {
        using var context = new BunitContext();
        context.Services.AddSingleton<IFlTextProvider>(new French());
        context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        _model.Files =
        [
            new("s", "plan.pdf", 2048) { Status = FlFileStatus.Sending },
            new("d", "fait.pdf", 2048) { Status = FlFileStatus.Done },
            new("f", "photo.png", 10) { Status = FlFileStatus.Failed },
        ];
        var cut = context.Render<FlFileDropZone>(p => Heard(Zone(p)).Add(z => z.Multiple, true).Add(z => z.MaxSize, 1024).AddUnmatched("aria-label", "Fichiers"));

        Assert.Equal("Déposez des fichiers ici, ou parcourez", cut.FindAll("p.fl-file-drop-zone__title")[0].TextContent);
        Assert.Equal("parcourez", cut.Find(".fl-file-drop-zone__browse").TextContent);
        Assert.Equal("Fichiers", cut.Find("ul").GetAttribute("aria-label"));
        Assert.Equal("Envoi de plan.pdf", cut.Find("progress").GetAttribute("aria-label"));
        Assert.Equal("2 Ko · Envoyé", cut.FindAll("li")[1].QuerySelector(".fl-file-drop-zone__meta")!.TextContent);
        Assert.Equal(["Annuler plan.pdf", "Supprimer fait.pdf", "Réessayer photo.png", "Supprimer photo.png"], cut.FindAll("li button").Select(button => button.GetAttribute("aria-label")));
        Choose(cut, File("gros.txt", 1025));
        Assert.Equal("Plus de 1 Ko.", cut.FindAll("p.fl-file-drop-zone__error")[^1].TextContent);
    }

    [Fact]
    public void RejectsContradictoryParametersAndFilesThatShareAnId()
    {
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlFileDropZone>(p => Zone(p).Add(z => z.MaxFiles, 2)));
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlFileDropZone>(p => Zone(p).Add(z => z.Multiple, true).Add(z => z.MaxFiles, 0)));
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlFileDropZone>(p => Zone(p).Add(z => z.MaxSize, 0)));
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlFileDropZone>(p => Zone(p).Add(z => z.Multiple, true).Add(z => z.MaxBatch, 0)));
        _model.Files = [new("same", "a.txt", 1), new("same", "b.txt", 1)];
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlFileDropZone>(p => Zone(p).Add(z => z.Multiple, true)));
        Assert.Throws<ArgumentException>(() => new FlFile(" ", "a.txt", 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new FlFile("a", "a.txt", -1));
    }

    [Fact]
    public void ATriggerTakesThePlaceOfTheAreaAndTheList()
    {
        var cut = _context.Render<FlFileDropZone>(p => Heard(Zone(p)).Add(z => z.Multiple, true).Add(z => z.Help, "Up to 1 MB")
            .AddChildContent("<button type=\"button\" id=\"upload\">Upload</button>").AddUnmatched("id", "media").AddUnmatched("class", "host-zone"));

        Assert.Equal("fl-file-drop-zone host-zone", cut.Find("div.fl-file-drop-zone").ClassName);
        Assert.Empty(cut.FindAll(".fl-file-drop-zone__area, .fl-file-drop-zone__list, .fl-file-drop-zone__area--page"));
        Assert.Single(cut.FindAll("div.fl-file-drop-zone > div.fl-file-drop-zone__trigger > button#upload"));
        IElement input = Assert.Single(cut.FindAll("div.fl-file-drop-zone__trigger > input.fl-file-drop-zone__input[type=file]"));
        Assert.Equal("media", input.Id);
        Assert.True(input.HasAttribute("multiple"));
        Assert.Equal("-1", input.GetAttribute("tabindex"));
        Assert.Equal("true", input.GetAttribute("aria-hidden"));
        Assert.Equal("media__hint", input.GetAttribute("aria-describedby"));
        Assert.Equal("Up to 1 MB", cut.Find("div.fl-file-drop-zone > p.fl-file-drop-zone__hint#media__hint").TextContent);

        Choose(cut, File("notes.txt", 26));
        Assert.Equal(["notes.txt"], _model.Files.Select(file => file.Name));
        Assert.Equal(["added notes.txt"], _heard);
        Assert.Empty(cut.FindAll(".fl-file-drop-zone__list"));
        // The choice retired its input, and a new one takes the place in the trigger.
        Assert.Equal(2, cut.FindAll("div.fl-file-drop-zone__trigger > input[type=file]").Count);
    }

    [Fact]
    public void AreaOnDragDrawsTheAreaForFilesHeldOverThePage()
    {
        var cut = _context.Render<FlFileDropZone>(p => Zone(p).Add(z => z.AreaOnDrag, true).AddChildContent("<button type=\"button\">Upload</button>").AddUnmatched("aria-label", "Media"));

        IElement overlay = cut.Find("div.fl-file-drop-zone > div.fl-file-drop-zone__area--page");
        Assert.Equal("true", overlay.GetAttribute("aria-hidden"));
        Assert.Single(overlay.QuerySelectorAll("svg.fl-file-drop-zone__icon"));
        Assert.Equal("Drop the file to add it", overlay.QuerySelector("p.fl-file-drop-zone__title")!.TextContent);
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlFileDropZone>(q => Zone(q).Add(z => z.AreaOnDrag, true)));
    }

    [Fact]
    public void WithoutAnInteractiveModeAZoneWithATriggerIsThePlainInput()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Static", false));
        _model.Files = [new("a", "report.pdf", 2048) { Status = FlFileStatus.Done }];
        var cut = _context.Render<FlFileDropZone>(p => Zone(p).Add(z => z.AreaOnDrag, true).AddChildContent("<button type=\"button\">Upload</button>")
            .AddUnmatched("id", "media").AddUnmatched("name", "media"));

        IElement input = Assert.Single(cut.FindAll("div.fl-file-drop-zone > input.fl-file-drop-zone__input[type=file]"));
        Assert.Equal("media", input.GetAttribute("name"));
        Assert.False(input.HasAttribute("tabindex"));
        Assert.False(input.HasAttribute("aria-hidden"));
        Assert.Empty(cut.FindAll("button, .fl-file-drop-zone__trigger, .fl-file-drop-zone__area--page, .fl-file-drop-zone__list"));
    }

    [Fact]
    public void AListOfItsOwnShowsTheFilesAndTakesOutTheOneRemoved()
    {
        IReadOnlyList<FlFile> files =
        [
            new("s", "sending.pdf", 5000) { Status = FlFileStatus.Sending },
            new("f", "failed.png", 10) { Status = FlFileStatus.Failed, Error = "Lost." },
            new("r", "refused.zip", 10) { Status = FlFileStatus.Rejected, Error = "Too large." },
        ];
        var cut = _context.Render<FlFileList>(p => p.Add(l => l.Files, files).Add(l => l.FilesChanged, changed => files = changed)
            .Add(l => l.OnRetry, file => _heard.Add($"retry {file.Name}")).Add(l => l.OnRemove, file => _heard.Add($"removed {file.Name}"))
            .AddUnmatched("id", "library").AddUnmatched("class", "host-list"));

        IElement list = cut.Find("ul#library");
        Assert.Equal("fl-file-drop-zone__list host-list", list.ClassName);
        Assert.Equal("Files", list.GetAttribute("aria-label"));
        Assert.Equal("polite", list.GetAttribute("aria-live"));
        Assert.Equal("true", cut.Find("li.fl-file-drop-zone__file").GetAttribute("aria-busy"));
        Assert.Equal("Sending sending.pdf", cut.Find("progress").GetAttribute("aria-label"));
        Assert.Equal(["Lost.", "Too large."], cut.FindAll(".fl-file-drop-zone__error").Select(error => error.TextContent));

        cut.Find("button[aria-label='Try failed.png again']").Click();
        cut.Find("button[aria-label='Cancel sending.pdf']").Click();
        cut.Find("button[aria-label='Remove refused.zip']").Click();
        Assert.Equal(["failed.png"], files.Select(file => file.Name));
        Assert.Equal(["failed.png"], cut.FindAll(".fl-file-drop-zone__name").Select(name => name.TextContent));
        // A refused file was never handed over, so it leaves without a word to the host.
        Assert.Equal(["retry failed.png", "removed sending.pdf"], _heard);
    }

    [Fact]
    public void AListOfItsOwnTakesANameAndIsOffWhenDisabled()
    {
        IReadOnlyList<FlFile> files = [new("f", "failed.png", 10) { Status = FlFileStatus.Failed }];
        var cut = _context.Render<FlFileList>(p => p.Add(l => l.Files, files).Add(l => l.Disabled, true).AddUnmatched("aria-label", "Media"));

        Assert.Equal("Media", cut.Find("ul").GetAttribute("aria-label"));
        Assert.All(cut.FindAll("button"), button => Assert.True(button.HasAttribute("disabled")));
        Assert.Equal(["Remove failed.png"], cut.FindAll("button").Select(button => button.GetAttribute("aria-label")));

        _context.Renderer.SetRendererInfo(new RendererInfo("Static", false));
        Assert.Empty(_context.Render<FlFileList>().Markup.Trim());
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlFileList>(p => p.Add(l => l.Files, [new("a", "a.txt", 1), new("a", "b.txt", 1)])));
    }

    public void Dispose() => _context.Dispose();

    private static InputFileContent File(string name, int size, string contentType = "text/plain") =>
        InputFileContent.CreateFromBinary(new byte[size], name, contentType: contentType);

    private static void Choose(IRenderedComponent<FlFileDropZone> cut, params InputFileContent[] files) =>
        cut.FindComponents<InputFile>()[^1].UploadFiles(files);

    private static void ChooseIn(IRenderedComponent<FlField> cut, params InputFileContent[] files) =>
        cut.FindComponents<InputFile>()[^1].UploadFiles(files);

    // The choice as the browser makes it, without waiting for the host to answer it.
    private static Task Pick(IRenderedComponent<Host> cut, params IBrowserFile[] files) =>
        cut.InvokeAsync(() => cut.FindComponents<InputFile>()[^1].Instance.OnChange.InvokeAsync(new InputFileChangeEventArgs(files)));

    private ComponentParameterCollectionBuilder<FlFileDropZone> Zone(ComponentParameterCollectionBuilder<FlFileDropZone> parameters) =>
        parameters.Add(z => z.Value, _model.Files).Add(z => z.ValueExpression, () => _model.Files).Add(z => z.ValueChanged, files => _model.Files = files);

    private ComponentParameterCollectionBuilder<FlFileDropZone> Heard(ComponentParameterCollectionBuilder<FlFileDropZone> parameters) =>
        parameters.Add(z => z.OnFilesAdded, added => _heard.Add($"added {string.Join(", ", added.Select(file => file.Name))}"))
            .Add(z => z.OnRetry, file => _heard.Add($"retry {file.Name}"))
            .Add(z => z.OnRemove, file => _heard.Add($"removed {file.Name}"));

    // A host that is a component, so it renders after each answer as a page does. Its answer to the list the zone proposes
    // is the list it stores, when it is ready.
    private sealed class Host : ComponentBase
    {
        [Parameter] public Func<IReadOnlyList<FlFile>, IReadOnlyList<FlFile>, Task<IReadOnlyList<FlFile>>> Answer { get; set; } = default!;
        private bool _trigger;

        public IReadOnlyList<FlFile> Files { get; private set; } = [];

        public void ToggleTrigger()
        {
            _trigger = !_trigger;
            StateHasChanged();
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<FlFileDropZone>(0);
            builder.AddComponentParameter(1, nameof(FlFileDropZone.Value), Files);
            builder.AddComponentParameter(2, nameof(FlFileDropZone.ValueChanged),
                EventCallback.Factory.Create<IReadOnlyList<FlFile>>(this, async proposed => Files = await Answer(Files, proposed)));
            builder.AddComponentParameter(3, nameof(FlFileDropZone.ValueExpression), (Expression<Func<IReadOnlyList<FlFile>>>)(() => Files));
            builder.AddComponentParameter(4, nameof(FlFileDropZone.Multiple), true);
            builder.AddComponentParameter(5, nameof(FlFileDropZone.MaxSize), 10L);
            builder.AddComponentParameter(6, "aria-label", "Files");
            builder.AddComponentParameter(7, nameof(FlFileDropZone.ChildContent),
                _trigger ? (RenderFragment)(trigger => trigger.AddMarkupContent(0, "<button type=\"button\">Upload</button>")) : null);
            builder.CloseComponent();
        }
    }

    private sealed class Picked(string name, long size) : IBrowserFile
    {
        public string Name => name;
        public DateTimeOffset LastModified => default;
        public long Size => size;
        public string ContentType => "text/plain";

        public Stream OpenReadStream(long maxAllowedSize = 512000, CancellationToken cancellationToken = default) => new MemoryStream(new byte[size]);
    }

    private sealed class Upload
    {
        public IReadOnlyList<FlFile> Files { get; set; } = [];
    }

    private sealed class French : IFlTextProvider
    {
        public string? GetText(FlText text) => text switch
        {
            FlText.FileDrop => "Déposez des fichiers ici, ou {0}",
            FlText.FileBrowse => "parcourez",
            FlText.FileList => "Fichiers",
            FlText.FileSending => "Envoi de {0}",
            FlText.FileSent => "{0} · Envoyé",
            FlText.FileCancel => "Annuler {0}",
            FlText.FileRetry => "Réessayer {0}",
            FlText.Remove => "Supprimer {0}",
            FlText.FileSizeKilobytes => "{0:N0} Ko",
            FlText.FileTooLarge => "Plus de {0}.",
            _ => null,
        };
    }

    private sealed class DropText(string template) : IFlTextProvider
    {
        public string? GetText(FlText text) => text switch
        {
            FlText.FileDropOne => template,
            FlText.FileBrowse => "parcourez",
            _ => null,
        };
    }
}
