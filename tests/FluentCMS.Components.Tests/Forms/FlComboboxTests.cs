using System.Linq.Expressions;
using System.Threading.Channels;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace FluentCMS.Components.Tests.Forms;

public sealed class FlComboboxTests : IDisposable
{
    private static readonly FlComboboxOption[] Members =
    [
        new("ada", "Ada Lindqvist") { Note = "Owner" },
        new("jonas", "Jonas Weber"),
        new("tomas", "Tomas Berg") { Disabled = true },
        new("design", "Design") { Group = "Teams" },
        new("research", "Research") { Group = "Teams" },
    ];
    private static readonly string[] AllLabels = ["Ada Lindqvist", "Jonas Weber", "Tomas Berg", "Design", "Research"];

    private readonly BunitContext _context = new();
    private readonly Choice _model = new();

    public FlComboboxTests() => _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));

    [Fact]
    public void RendersTheComboboxContractWithStableIdsAndOneHiddenValue()
    {
        _model.One = "jonas";
        var cut = _context.Render<FlCombobox<string?>>(p => One(p).Add(c => c.Size, FlSize.Small).Add(c => c.Placeholder, "Choose a member")
            .AddUnmatched("id", "owner").AddUnmatched("class", "host-box").AddUnmatched("aria-label", "Owner"));

        Assert.Equal("fl-combobox fl-combobox--s host-box", cut.Find("div").ClassName);
        IElement input = cut.Find("input[role=combobox]");
        Assert.Equal("owner", input.Id);
        Assert.Equal("Jonas Weber", input.GetAttribute("value"));
        Assert.Equal("false", input.GetAttribute("aria-expanded"));
        Assert.Equal("owner__list", input.GetAttribute("aria-controls"));
        Assert.Equal("list", input.GetAttribute("aria-autocomplete"));
        Assert.Equal("off", input.GetAttribute("autocomplete"));
        Assert.Equal("Choose a member", input.GetAttribute("placeholder"));
        Assert.Equal("Owner", input.GetAttribute("aria-label"));
        Assert.False(input.HasAttribute("name"));
        Assert.False(input.HasAttribute("aria-activedescendant"));

        IElement list = cut.Find("div.fl-combobox__popover[popover=manual] > div[role=listbox]#owner__list");
        Assert.Equal("Options", list.GetAttribute("aria-label"));
        Assert.Equal("", list.GetAttribute("data-fl-query"));
        Assert.False(list.HasAttribute("aria-multiselectable"));
        Assert.Equal(AllLabels, Labels(cut));
        Assert.Equal(["owner__option-616461", "owner__option-6a6f6e6173", "owner__option-746f6d6173", "owner__option-64657369676e", "owner__option-7265736561726368"],
            cut.FindAll("[role=option]").Select(option => option.Id));
        Assert.Equal("jonas", OptionValue(Assert.Single(cut.FindAll("[role=option][aria-selected=true]"))));
        Assert.Equal("Tomas Berg", Assert.Single(cut.FindAll("[role=option][aria-disabled=true]")).QuerySelector(".fl-combobox__option-label")!.TextContent);
        Assert.Equal("Owner", Assert.Single(cut.FindAll(".fl-combobox__option-note")).TextContent);
        IElement group = Assert.Single(cut.FindAll("[role=listbox] > [role=group]"));
        Assert.Equal("Teams", cut.Find($"#{group.GetAttribute("aria-labelledby")}").TextContent);
        Assert.Equal(2, group.QuerySelectorAll("[role=option]").Length);
        Assert.True(cut.Find("p.fl-combobox__status[role=status]").HasAttribute("hidden"));

        IElement hidden = Assert.Single(cut.FindAll("input[type=hidden]"));
        Assert.Equal("_model.One", hidden.GetAttribute("name"));
        Assert.Equal("jonas", hidden.GetAttribute("value"));
        IElement chevron = Assert.Single(cut.FindAll("button.fl-combobox__action"));
        Assert.Equal("Show options", chevron.GetAttribute("aria-label"));
        Assert.Equal("-1", chevron.GetAttribute("tabindex"));
        Assert.Empty(cut.FindAll("select, input[type=checkbox], .fl-combobox__tag"));
    }

    [Fact]
    public async Task TypingFiltersInDotNetAnswersTheTextAndKeepsEveryId()
    {
        var cut = _context.Render<FlCombobox<string?>>(p => One(p).AddUnmatched("id", "owner"));
        string[] before = [.. cut.FindAll("[id]").Select(element => element.Id!)];

        await cut.Find("input[role=combobox]").InputAsync("RE");
        Assert.Equal(["Research"], Labels(cut));
        Assert.Equal("RE", cut.Find("[role=listbox]").GetAttribute("data-fl-query"));
        Assert.Equal("owner__option-7265736561726368", cut.Find("[role=option]").Id);
        Assert.Equal("Teams", cut.Find("[role=group] > .fl-combobox__group-label").TextContent);

        await cut.Find("input[role=combobox]").InputAsync("zz");
        Assert.Empty(cut.FindAll("[role=option]"));
        IElement status = cut.Find(".fl-combobox__status");
        Assert.False(status.HasAttribute("hidden"));
        Assert.Equal("No option matches.", status.TextContent.Trim());

        cut.Render(p => p.Add(c => c.EmptyText, "No member matches."));
        Assert.Equal("No member matches.", cut.Find(".fl-combobox__status").TextContent.Trim());

        await cut.Find("input[role=combobox]").InputAsync("");
        Assert.Equal(before, cut.FindAll("[id]").Select(element => element.Id!));
    }

    [Fact]
    public async Task ChoosingSetsTheValueShowsItsLabelAndLeavesAnOptionThatIsOffAlone()
    {
        var cut = _context.Render<FlCombobox<string?>>(p => One(p).AddUnmatched("aria-label", "Owner"));
        await cut.Find("input[role=combobox]").InputAsync("a");

        await Option(cut, "Ada Lindqvist").ClickAsync(new MouseEventArgs());
        Assert.Equal("ada", _model.One);
        cut.Render(p => One(p));
        Assert.Equal("Ada Lindqvist", cut.Find("input[role=combobox]").GetAttribute("value"));
        Assert.Equal("", cut.Find("[role=listbox]").GetAttribute("data-fl-query"));
        Assert.Equal(AllLabels, Labels(cut));
        Assert.Equal("ada", cut.Find("input[type=hidden]").GetAttribute("value"));

        Assert.Throws<MissingEventHandlerException>(() => Option(cut, "Tomas Berg").Click());
        Assert.Equal("ada", _model.One);
    }

    [Fact]
    public async Task LeavingTheInputPutsBackTheChosenLabelAndTheWholeList()
    {
        _model.One = "jonas";
        var cut = _context.Render<FlCombobox<string?>>(p => One(p).AddUnmatched("aria-label", "Owner"));

        await cut.Find("input[role=combobox]").InputAsync("ad");
        Assert.Equal(["Ada Lindqvist"], Labels(cut));
        await cut.Find("input[role=combobox]").BlurAsync(new FocusEventArgs());

        Assert.Equal("Jonas Weber", cut.Find("input[role=combobox]").GetAttribute("value"));
        Assert.Equal(AllLabels, Labels(cut));
        Assert.Equal("jonas", _model.One);
    }

    [Fact]
    public async Task ClearEmptiesOneChoiceAndIsNotOfferedForSeveral()
    {
        _model.One = "jonas";
        var cut = _context.Render<FlCombobox<string?>>(p => One(p).Add(c => c.Clearable, true).AddUnmatched("aria-label", "Owner"));

        IElement clear = cut.Find("button.fl-combobox__action[data-fl-clear]");
        Assert.Equal("Clear", clear.GetAttribute("aria-label"));
        Assert.False(clear.HasAttribute("tabindex"));
        await clear.ClickAsync(new MouseEventArgs());
        Assert.Null(_model.One);
        cut.Render(p => One(p));
        Assert.Equal("", cut.Find("input[role=combobox]").GetAttribute("value"));
        Assert.Equal("", cut.Find("input[type=hidden]").GetAttribute("value"));
        Assert.Empty(cut.FindAll("[data-fl-clear]"));

        var error = Assert.Throws<InvalidOperationException>(() =>
            _context.Render<FlCombobox<string[]>>(p => Many(p).Add(c => c.Clearable, true).AddUnmatched("aria-label", "Teams")));
        Assert.Contains("Clearable", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SeveralChoicesAreTagsWithNamedButtonsAndOneHiddenValueEach()
    {
        _model.Many = ["design", "ada"];
        var cut = _context.Render<FlCombobox<string[]>>(p => Many(p).AddUnmatched("id", "teams").AddUnmatched("name", "team_ids"));

        Assert.Equal("true", cut.Find("[role=listbox]").GetAttribute("aria-multiselectable"));
        Assert.Equal(["Design", "Ada Lindqvist"], cut.FindAll(".fl-combobox__tag > .fl-combobox__tag-label").Select(label => label.TextContent));
        Assert.All(cut.FindAll(".fl-combobox__tag-label"), label => Assert.Equal("auto", label.GetAttribute("dir")));
        Assert.Equal(["Remove Design", "Remove Ada Lindqvist"], cut.FindAll("button.fl-combobox__remove[type=button]").Select(button => button.GetAttribute("aria-label")));
        Assert.Equal(["design", "ada"], cut.FindAll("input[type=hidden][name=team_ids]").Select(hidden => hidden.GetAttribute("value")));
        Assert.Equal("", cut.Find("input[role=combobox]").GetAttribute("value"));
        Assert.Equal(2, cut.FindAll("[role=option][aria-selected=true]").Count);

        await cut.Find("input[role=combobox]").InputAsync("res");
        await Option(cut, "Research").ClickAsync(new MouseEventArgs());
        Assert.Equal(["design", "ada", "research"], _model.Many);
        cut.Render(p => Many(p));
        Assert.Equal("", cut.Find("input[role=combobox]").GetAttribute("value"));
        Assert.Equal(AllLabels, Labels(cut));

        await Option(cut, "Design").ClickAsync(new MouseEventArgs());
        Assert.Equal(["ada", "research"], _model.Many);
        cut.Render(p => Many(p));
        await cut.Find("button[aria-label='Remove Research']").ClickAsync(new MouseEventArgs());
        Assert.Equal(["ada"], _model.Many);
        cut.Render(p => Many(p));
        Assert.Equal(["ada"], cut.FindAll("input[type=hidden]").Select(hidden => hidden.GetAttribute("value")));
    }

    [Fact]
    public async Task ListsKeepTheTypeTheHostBound()
    {
        var list = new ListChoice { Many = ["ada"] };
        var cut = _context.Render<FlCombobox<List<string>>>(p => p.Add(c => c.Options, Members).Add(c => c.Value, list.Many)
            .Add(c => c.ValueExpression, () => list.Many).Add(c => c.ValueChanged, v => list.Many = v!).AddUnmatched("aria-label", "Teams"));
        await Option(cut, "Design").ClickAsync(new MouseEventArgs());
        Assert.Equal(["ada", "design"], list.Many);

        IReadOnlyList<string> read = ["ada"];
        var readOnly = _context.Render<FlCombobox<IReadOnlyList<string>>>(p => p.Add(c => c.Options, Members).Add(c => c.Value, read)
            .Add(c => c.ValueExpression, () => read).Add(c => c.ValueChanged, v => read = v!).AddUnmatched("aria-label", "Teams"));
        await Option(readOnly, "Ada Lindqvist").ClickAsync(new MouseEventArgs());
        Assert.Empty(read);

        int number = 0;
        Exception error = Assert.ThrowsAny<Exception>(() => _context.Render<FlCombobox<int>>(p => p.Add(c => c.Value, number)
            .Add(c => c.ValueExpression, () => number).AddUnmatched("aria-label", "Count")));
        Assert.Contains("string", (error.InnerException ?? error).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ReadOnlyKeepsThePostedValueAndDisabledDropsItAndNeitherCanChange()
    {
        _model.Many = ["design"];
        var cut = _context.Render<FlCombobox<string[]>>(p => Many(p).Add(c => c.ReadOnly, true).AddUnmatched("aria-label", "Teams"));

        Assert.True(cut.Find("input[role=combobox]").HasAttribute("readonly"));
        Assert.Empty(cut.FindAll(".fl-combobox__remove"));
        Assert.True(cut.Find("button.fl-combobox__action").HasAttribute("disabled"));
        Assert.Equal("design", Assert.Single(cut.FindAll("input[type=hidden]")).GetAttribute("value"));
        Assert.Throws<MissingEventHandlerException>(() => Option(cut, "Research").Click());

        cut.Render(p => p.Add(c => c.ReadOnly, false).Add(c => c.Disabled, true));
        Assert.True(cut.Find("input[role=combobox]").HasAttribute("disabled"));
        Assert.Empty(cut.FindAll("input[type=hidden], .fl-combobox__remove"));
        Assert.Equal("Design", cut.Find(".fl-combobox__tag-label").TextContent);
        Assert.Throws<MissingEventHandlerException>(() => Option(cut, "Research").Click());
        Assert.Equal(["design"], _model.Many);
    }

    [Fact]
    public async Task ASlowAnswerToAnOlderTextNeverReplacesTheLatestOne()
    {
        var calls = new List<(string Text, TaskCompletionSource<IReadOnlyList<FlComboboxOption>> Answer, CancellationToken Token)>();
        ValueTask<IReadOnlyList<FlComboboxOption>> Search(string text, CancellationToken token)
        {
            var answer = new TaskCompletionSource<IReadOnlyList<FlComboboxOption>>();
            calls.Add((text, answer, token));
            return new(answer.Task);
        }
        var cut = _context.Render<FlCombobox<string?>>(p => One(p).Add(c => c.Search, Search).AddUnmatched("aria-label", "Owner"));
        Assert.Equal(AllLabels, Labels(cut));
        Assert.Empty(calls);

        Task first = cut.Find("input[role=combobox]").InputAsync(" p ");
        Assert.Equal("p", Assert.Single(calls).Text);
        Assert.Equal("true", cut.Find("[role=listbox]").GetAttribute("aria-busy"));
        Assert.Empty(cut.FindAll("[role=option]"));
        Assert.Equal("Searching…", cut.Find(".fl-combobox__status").TextContent.Trim());
        Assert.NotNull(cut.Find(".fl-combobox__status > svg.fl-icon--spin"));
        Assert.Equal("", cut.Find("[role=listbox]").GetAttribute("data-fl-query"));

        Task second = cut.Find("input[role=combobox]").InputAsync("pr");
        Assert.Equal(2, calls.Count);
        Assert.True(calls[0].Token.IsCancellationRequested);
        Assert.False(calls[1].Token.IsCancellationRequested);

        calls[1].Answer.SetResult([new("priya", "Priya Nair")]);
        await second;
        Assert.Equal(["Priya Nair"], Labels(cut));
        Assert.Equal("pr", cut.Find("[role=listbox]").GetAttribute("data-fl-query"));
        Assert.False(cut.Find("[role=listbox]").HasAttribute("aria-busy"));

        calls[0].Answer.SetResult([new("pia", "Pia Strand"), new("priya", "Priya Nair")]);
        await first;
        Assert.Equal(["Priya Nair"], Labels(cut));
        Assert.Equal("pr", cut.Find("[role=listbox]").GetAttribute("data-fl-query"));

        await Option(cut, "Priya Nair").ClickAsync(new MouseEventArgs());
        Assert.Equal("priya", _model.One);
        cut.Render(p => One(p));
        Assert.Equal("Priya Nair", cut.Find("input[role=combobox]").GetAttribute("value"));
        Assert.Equal(AllLabels, Labels(cut));
        Assert.Equal(2, calls.Count);
    }

    [Fact]
    public async Task AnAnswerThatArrivesAfterTheTextWasClearedIsDropped()
    {
        var answer = new TaskCompletionSource<IReadOnlyList<FlComboboxOption>>();
        var cut = _context.Render<FlCombobox<string?>>(p => One(p).Add(c => c.LoadingText, "Looking…")
            .Add(c => c.Search, (_, _) => new ValueTask<IReadOnlyList<FlComboboxOption>>(answer.Task)).AddUnmatched("aria-label", "Owner"));

        Task typed = cut.Find("input[role=combobox]").InputAsync("p");
        Assert.Equal("Looking…", cut.Find(".fl-combobox__status").TextContent.Trim());
        await cut.Find("input[role=combobox]").InputAsync("");
        Assert.Equal(AllLabels, Labels(cut));
        Assert.False(cut.Find("[role=listbox]").HasAttribute("aria-busy"));

        answer.SetResult([new("pia", "Pia Strand")]);
        await typed;
        Assert.Equal(AllLabels, Labels(cut));
    }

    [Fact]
    public async Task AFailedSearchOfTheLatestTextIsShownAndReportedAndTheNextTextSearchesAgain()
    {
        var answers = new List<TaskCompletionSource<IReadOnlyList<FlComboboxOption>>>();
        var errors = new List<Exception>();
        var cut = _context.Render<FlCombobox<string?>>(p => One(p).Add(c => c.Search, (_, _) =>
        {
            answers.Add(new());
            return new ValueTask<IReadOnlyList<FlComboboxOption>>(answers[^1].Task);
        }).Add(c => c.OnSearchError, (Exception error) => errors.Add(error)).AddUnmatched("aria-label", "Owner"));

        // A search that a newer text replaced fails unheard.
        Task first = cut.Find("input[role=combobox]").InputAsync("p");
        Task second = cut.Find("input[role=combobox]").InputAsync("pr");
        answers[0].SetException(new InvalidOperationException("The call was cancelled by its client."));
        await first;
        Assert.Empty(errors);
        Assert.Equal("true", cut.Find("[role=listbox]").GetAttribute("aria-busy"));

        // The search of the latest text fails once: the list says so, the host hears of it, and nothing is left unhandled.
        var failure = new InvalidOperationException("The directory is down.");
        answers[1].SetException(failure);
        await second;
        Assert.Same(failure, Assert.Single(errors));
        Assert.False(_context.Renderer.UnhandledException.IsCompleted);
        Assert.Null(cut.Find("[role=listbox]").GetAttribute("aria-busy"));
        Assert.Empty(cut.FindAll("[role=option]"));
        Assert.Equal("Could not search. Change the text to try again.", cut.Find("[role=status]").TextContent.Trim());

        Task third = cut.Find("input[role=combobox]").InputAsync("pri");
        answers[2].SetResult([new("priya", "Priya Shah")]);
        await third;
        Assert.Equal(["Priya Shah"], Labels(cut));
        Assert.True(cut.Find("[role=status]").HasAttribute("hidden"));
        Assert.Single(errors);
    }

    [Fact]
    public void AChosenValueKeepsItsLabelWhenTheOptionsNoLongerHoldIt()
    {
        _model.Many = ["jonas", "gone"];
        var cut = _context.Render<FlCombobox<string[]>>(p => Many(p).AddUnmatched("aria-label", "Teams"));
        Assert.Equal(["Jonas Weber", "gone"], cut.FindAll(".fl-combobox__tag-label").Select(label => label.TextContent));

        cut.Find("[role=option]").Click();
        cut.Render(p => Many(p, [new("design", "Design")]));

        Assert.Equal(["jonas", "gone", "ada"], _model.Many);
        Assert.Equal(["Jonas Weber", "gone", "Ada Lindqvist"], cut.FindAll(".fl-combobox__tag-label").Select(label => label.TextContent));
        Assert.Equal(["Design"], Labels(cut));
        Assert.Equal(["jonas", "gone", "ada"], cut.FindAll("input[type=hidden]").Select(hidden => hidden.GetAttribute("value")));
    }

    // Form ownership is per control, so a host's form reaches every input that posts a value, and the visible control too.
    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void AHostFormReachesEveryInputThatPostsTheValue(bool interactive, bool readOnly)
    {
        _context.Renderer.SetRendererInfo(interactive ? new RendererInfo("Server", true) : new RendererInfo("Static", false));
        _model.One = "jonas";
        _model.Many = ["ada", "design"];
        var one = _context.Render<FlCombobox<string?>>(p => One(p).Add(c => c.ReadOnly, readOnly).AddUnmatched("aria-label", "Owner")
            .AddUnmatched("name", "owner").AddUnmatched("form", "elsewhere"));
        var many = _context.Render<FlCombobox<string[]>>(p => Many(p).Add(c => c.ReadOnly, readOnly).AddUnmatched("aria-label", "Teams")
            .AddUnmatched("name", "teams").AddUnmatched("form", "elsewhere"));

        Assert.Equal("elsewhere", one.Find(interactive ? "input[role=combobox]" : "select").GetAttribute("form"));
        Assert.Equal(["jonas"], Posted(one, "owner"));
        Assert.Equal(["ada", "design"], Posted(many, "teams"));
        Assert.All(one.FindAll("[name]").Concat(many.FindAll("[name]")), control => Assert.Equal("elsewhere", control.GetAttribute("form")));

        one.Render(p => p.Add(c => c.Disabled, true));
        Assert.Empty(Posted(one, "owner"));

        static string?[] Posted(IRenderedComponent<IComponent> cut, string name) =>
            [.. cut.FindAll($"[name={name}]").Where(control => !control.HasAttribute("disabled") && (control.GetAttribute("type") != "checkbox" || control.HasAttribute("checked")))
                .SelectMany(control => control.LocalName == "select" ? control.QuerySelectorAll("option[selected]") : (IEnumerable<IElement>)[control])
                .Select(control => control.GetAttribute("value"))];
    }

    [Fact]
    public void WhilePrerenderingForAnInteractiveModeTheComboboxIsRenderedNotTheFallback()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Static", false));
        var cut = _context.Render<FlCombobox<string?>>(p => One(p).AddUnmatched("aria-label", "Owner").SetAssignedRenderMode(RenderMode.InteractiveServer));

        Assert.NotNull(cut.Find("input[role=combobox]"));
        Assert.Empty(cut.FindAll("select"));
    }

    [Fact]
    public void StaticOneChoiceIsANativeSelectWithTheSameOptionsAndName()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Static", false));
        _model.One = "research";
        var cut = _context.Render<FlCombobox<string?>>(p => One(p).Add(c => c.Size, FlSize.Large).Add(c => c.Placeholder, "Choose")
            .AddUnmatched("id", "owner").AddUnmatched("class", "host-box").AddUnmatched("aria-label", "Owner").AddUnmatched("NAME", "owner_id"));

        Assert.Equal("fl-select fl-select--l host-box", cut.Find("span").ClassName);
        IElement select = cut.Find("span > select.fl-select__control#owner");
        Assert.Equal("owner_id", select.GetAttribute("name"));
        Assert.Equal("Owner", select.GetAttribute("aria-label"));
        Assert.Equal(["ada", "jonas", "tomas", "design", "research"], cut.FindAll("option").Select(option => option.GetAttribute("value")));
        Assert.Equal("research", Assert.Single(cut.FindAll("option[selected]")).GetAttribute("value"));
        Assert.Equal("tomas", Assert.Single(cut.FindAll("option[disabled]")).GetAttribute("value"));
        Assert.Equal("Teams", Assert.Single(cut.FindAll("optgroup")).GetAttribute("label"));
        Assert.NotNull(cut.Find("span > select + svg.fl-select__chevron"));
        Assert.Empty(cut.FindAll("[role=combobox], [role=listbox], input"));

        cut.Render(p => p.Add(c => c.Clearable, true));
        Assert.Equal("Choose", cut.Find("option[value='']").TextContent);
        Assert.False(cut.Find("option[value='']").HasAttribute("selected"));

        cut.Render(p => p.Add(c => c.Clearable, false).Add(c => c.Value, null));
        Assert.True(cut.Find("option[value='']").HasAttribute("selected"));

        cut.Render(p => p.Add(c => c.Value, "retired").Add(c => c.ReadOnly, true));
        Assert.Equal("retired", Assert.Single(cut.FindAll("option[selected]")).TextContent);
        Assert.True(cut.Find("select").HasAttribute("disabled"));
        Assert.False(cut.Find("select").HasAttribute("name"));
        IElement hidden = Assert.Single(cut.FindAll("input[type=hidden]"));
        Assert.Equal(("owner_id", "retired"), (hidden.GetAttribute("name"), hidden.GetAttribute("value")));

        cut.Render(p => p.Add(c => c.ReadOnly, false).Add(c => c.Disabled, true));
        Assert.True(cut.Find("select").HasAttribute("disabled"));
        Assert.Empty(cut.FindAll("input[type=hidden]"));

        // A browser would leave a disabled option out of the post, so the chosen one stays on.
        cut.Render(p => p.Add(c => c.Disabled, false).Add(c => c.Value, "tomas"));
        Assert.True(cut.Find("option[value=tomas]").HasAttribute("selected"));
        Assert.Empty(cut.FindAll("option[disabled]"));
    }

    [Fact]
    public void StaticSeveralChoicesAreAGroupOfCheckboxesUnderOneName()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Static", false));
        _model.Many = ["design", "retired"];
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Teams").Add(f => f.Help, "Who is notified.").Add(f => f.Error, "Choose a team.")
            .AddChildContent<FlCombobox<string[]>>(c => Many(c).AddUnmatched("id", "teams")));

        IElement field = cut.Find(".fl-field");
        Assert.Equal("group", field.GetAttribute("role"));
        Assert.Equal("teams__label", field.GetAttribute("aria-labelledby"));
        Assert.Equal("teams__error teams__help", field.GetAttribute("aria-describedby"));
        IElement root = cut.Find("div.fl-combobox#teams");
        Assert.False(root.HasAttribute("role"));
        Assert.Equal(["ada", "jonas", "tomas", "design", "research", "retired"], cut.FindAll("input[type=checkbox]").Select(box => box.GetAttribute("value")));
        Assert.All(cut.FindAll("input[type=checkbox]"), box =>
        {
            Assert.Equal("_model.Many", box.GetAttribute("name"));
            Assert.Equal("true", box.GetAttribute("aria-invalid"));
            Assert.Equal(box.Id, box.ParentElement!.QuerySelector("label.fl-checkbox__label")!.GetAttribute("for"));
        });
        Assert.Equal(["design", "retired"], cut.FindAll("input[type=checkbox][checked]").Select(box => box.GetAttribute("value")));
        Assert.Equal("tomas", Assert.Single(cut.FindAll("input[type=checkbox][disabled]")).GetAttribute("value"));
        IElement group = Assert.Single(cut.FindAll("#teams > [role=group]"));
        Assert.Equal("Teams", cut.Find($"#{group.GetAttribute("aria-labelledby")}").TextContent);
        Assert.Equal(2, group.QuerySelectorAll("input[type=checkbox]").Length);
        Assert.Empty(cut.FindAll("[role=combobox], [role=listbox], select, input[type=hidden]"));
        FieldAssert.Wired(cut.Find(".fl-field"));

        var alone = _context.Render<FlCombobox<string[]>>(p => Many(p).Add(c => c.ReadOnly, true).AddUnmatched("aria-label", "Teams").AddUnmatched("name", "team_ids"));
        Assert.Equal(("group", "Teams"), (alone.Find("div.fl-combobox").GetAttribute("role"), alone.Find("div.fl-combobox").GetAttribute("aria-label")));
        Assert.All(alone.FindAll("input[type=checkbox]"), box => Assert.True(box.HasAttribute("disabled") && !box.HasAttribute("name") && !box.HasAttribute("aria-label")));
        Assert.Equal(["design", "retired"], alone.FindAll("input[type=hidden][name=team_ids]").Select(hidden => hidden.GetAttribute("value")));

        _model.Many = ["tomas"];
        var chosen = _context.Render<FlCombobox<string[]>>(p => Many(p).AddUnmatched("aria-label", "Teams"));
        Assert.True(chosen.Find("input[value=tomas]").HasAttribute("checked"));
        Assert.Empty(chosen.FindAll("input[disabled]"));
    }

    [Fact]
    public void FieldNamesTheInputAndPassesRequiredAndInvalidStateWithOrderedDescriptions()
    {
        var cut = _context.Render<FlField>(p => p.Add(f => f.Label, "Owner").Add(f => f.Help, "Who owns it.").Add(f => f.Required, true)
            .Add(f => f.Error, "Choose an owner.").AddChildContent<FlCombobox<string?>>(c => One(c).AddUnmatched("aria-describedby", "policy")));

        IElement input = cut.Find("input[role=combobox]");
        Assert.StartsWith("fl-one_", input.Id, StringComparison.Ordinal);
        Assert.Equal(input.Id, cut.Find("label.fl-field__label").GetAttribute("for"));
        Assert.Equal($"{input.Id}__error {input.Id}__help policy", input.GetAttribute("aria-describedby"));
        Assert.Equal("true", input.GetAttribute("aria-invalid"));
        Assert.Equal("true", input.GetAttribute("aria-required"));
        Assert.False(input.HasAttribute("required"));
        Assert.Equal($"{input.Id}__list", cut.Find("[role=listbox]").Id);
        FieldAssert.Wired(cut.Find(".fl-field"));

        cut.Render(p => p.Add(f => f.Error, null).Add(f => f.Required, false));
        input = cut.Find("input[role=combobox]");
        Assert.Null(input.GetAttribute("aria-invalid"));
        Assert.Null(input.GetAttribute("aria-required"));
    }

    [Fact]
    public async Task UsesFrameworkBindingAndValidationInsideAnEditForm()
    {
        var editContext = new EditContext(_model);
        var messages = new ValidationMessageStore(editContext);
        var changed = new List<string>();
        editContext.OnFieldChanged += (_, args) => changed.Add(args.FieldIdentifier.FieldName);
        Expression<Func<string[]>> expression = () => _model.Many;
        var cut = _context.Render<EditForm>(p => p.Add(f => f.EditContext, editContext)
            .Add(f => f.ChildContent, (RenderFragment<EditContext>)(_ => builder =>
            {
                builder.OpenComponent<FlCombobox<string[]>>(0);
                builder.AddComponentParameter(1, nameof(FlCombobox<string[]>.Options), Members);
                builder.AddComponentParameter(2, nameof(FlCombobox<string[]>.Value), _model.Many);
                builder.AddComponentParameter(3, nameof(FlCombobox<string[]>.ValueChanged), EventCallback.Factory.Create<string[]>(this, v => _model.Many = v));
                builder.AddComponentParameter(4, nameof(FlCombobox<string[]>.ValueExpression), expression);
                builder.AddAttribute(5, "aria-label", "Teams");
                builder.CloseComponent();
            })));

        await Option(cut, "Design").ClickAsync(new MouseEventArgs());
        Assert.Equal(["design"], _model.Many);
        Assert.Equal([nameof(Choice.Many)], changed);
        await cut.InvokeAsync(() =>
        {
            messages.Add(editContext.Field(nameof(Choice.Many)), "Choose another team.");
            editContext.NotifyValidationStateChanged();
        });
        Assert.Equal("true", cut.Find("input[role=combobox]").GetAttribute("aria-invalid"));
        Assert.Contains("invalid", cut.Find("input[role=combobox]").ClassList);
    }

    [Fact]
    public void LibraryTextsComeFromTheHostsProvider()
    {
        using var context = new BunitContext();
        context.Services.AddSingleton<IFlTextProvider>(new French());
        context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        _model.Many = ["design"];
        var cut = context.Render<FlCombobox<string[]>>(p => Many(p, []).AddUnmatched("aria-label", "Équipes"));

        Assert.Equal("Supprimer design", cut.Find(".fl-combobox__remove").GetAttribute("aria-label"));
        Assert.Equal("Afficher les options", cut.Find("button.fl-combobox__action").GetAttribute("aria-label"));
        Assert.Equal("Choix", cut.Find("[role=listbox]").GetAttribute("aria-label"));
        Assert.Equal("Aucun choix.", cut.Find(".fl-combobox__status").TextContent.Trim());
    }

    [Fact]
    public void ContradictoryInputsAreRejected()
    {
        var unnamed = Assert.Throws<InvalidOperationException>(() => _context.Render<FlCombobox<string?>>(p => One(p)));
        Assert.Contains("aria-label", unnamed.Message, StringComparison.Ordinal);
        var empty = Assert.Throws<InvalidOperationException>(() => _context.Render<FlCombobox<string?>>(p => One(p, [new("", "None")]).AddUnmatched("aria-label", "Owner")));
        Assert.Contains("empty", empty.Message, StringComparison.Ordinal);
        var duplicate = Assert.Throws<InvalidOperationException>(() =>
            _context.Render<FlCombobox<string?>>(p => One(p, [new("a", "One"), new("a", "Two")]).AddUnmatched("aria-label", "Owner")));
        Assert.Contains("unique", duplicate.Message, StringComparison.Ordinal);
        var blank = Assert.Throws<InvalidOperationException>(() => _context.Render<FlCombobox<string?>>(p => One(p, [new("a", " ")]).AddUnmatched("aria-label", "Owner")));
        Assert.Contains("blank", blank.Message, StringComparison.Ordinal);
        var missing = Assert.Throws<InvalidOperationException>(() => _context.Render<FlCombobox<string?>>(p => p.Add(c => c.Value, "ada").AddUnmatched("aria-label", "Owner")));
        Assert.Contains("ValueExpression", missing.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AllowNewOffersTheTrimmedTextAfterTheMatchesAndChoosingItAddsAValue()
    {
        _model.Many = ["design"];
        var cut = _context.Render<FlCombobox<string[]>>(p => Many(p).Add(c => c.AllowNew, true).AddUnmatched("id", "labels").AddUnmatched("name", "labels"));
        Assert.Empty(cut.FindAll(".fl-combobox__option--new"));

        await cut.Find("input[role=combobox]").InputAsync("  Ad  ");
        Assert.Equal(["Ada Lindqvist", "Add “Ad”"], Labels(cut));
        IElement added = cut.Find("[role=listbox] > :last-child");
        Assert.Equal("fl-combobox__option fl-combobox__option--new", added.ClassName);
        Assert.Equal(("option", "labels__new", "false"), (added.GetAttribute("role"), added.Id, added.GetAttribute("aria-selected")));
        Assert.Equal("true", added.QuerySelector(":scope > svg.fl-icon")!.GetAttribute("aria-hidden"));
        Assert.Equal("Ad", added.QuerySelector(".fl-combobox__option-label > bdi")!.TextContent);
        Assert.True(cut.Find(".fl-combobox__status").HasAttribute("hidden"));

        await added.ClickAsync(new MouseEventArgs());
        Assert.Equal(["design", "Ad"], _model.Many);
        cut.Render(p => Many(p));
        Assert.Equal(["Design", "Ad"], cut.FindAll(".fl-combobox__tag-label").Select(label => label.TextContent));
        Assert.Equal("Remove Ad", cut.FindAll(".fl-combobox__remove")[^1].GetAttribute("aria-label"));
        Assert.Equal(["design", "Ad"], cut.FindAll("input[type=hidden][name=labels]").Select(hidden => hidden.GetAttribute("value")));
        Assert.Equal("", cut.Find("input[role=combobox]").GetAttribute("value"));
        Assert.Equal("", cut.Find("[role=listbox]").GetAttribute("data-fl-query"));
        Assert.Equal(AllLabels, Labels(cut));

        await cut.Find("input[role=combobox]").InputAsync("Ad");
        Assert.Equal(["Ada Lindqvist"], Labels(cut));

        await cut.Find("input[role=combobox]").InputAsync("zz");
        Assert.Equal(["Add “zz”"], Labels(cut));
        Assert.True(cut.Find(".fl-combobox__status").HasAttribute("hidden"));
        await cut.Find("input[role=combobox]").BlurAsync(new FocusEventArgs());
        Assert.Equal(["design", "Ad"], _model.Many);
        Assert.Empty(cut.FindAll(".fl-combobox__option--new"));

        var list = new ListChoice();
        var bound = _context.Render<FlCombobox<List<string>>>(p => p.Add(c => c.Options, Members).Add(c => c.Value, list.Many).Add(c => c.AllowNew, true)
            .Add(c => c.ValueExpression, () => list.Many).Add(c => c.ValueChanged, v => list.Many = v!).AddUnmatched("aria-label", "Labels"));
        await bound.Find("input[role=combobox]").InputAsync("Billing");
        await bound.Find(".fl-combobox__option--new").ClickAsync(new MouseEventArgs());
        Assert.Equal(["Billing"], list.Many);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("gone")]
    [InlineData(" gone ")]
    [InlineData("jonas")]
    [InlineData("Jonas Weber")]
    [InlineData("Design")]
    public async Task AllowNewIsNotOfferedForBlankTextAChosenValueOrAnOption(string text)
    {
        _model.Many = ["gone"];
        var cut = _context.Render<FlCombobox<string[]>>(p => Many(p).Add(c => c.AllowNew, true).AddUnmatched("aria-label", "Labels"));

        await cut.Find("input[role=combobox]").InputAsync(text);
        Assert.Empty(cut.FindAll(".fl-combobox__option--new"));
    }

    [Fact]
    public async Task AllowNewComparesLabelsExactlyAndNeedsAChangeableComboboxThatAsksForIt()
    {
        var cut = _context.Render<FlCombobox<string[]>>(p => Many(p).Add(c => c.AllowNew, true).AddUnmatched("aria-label", "Labels"));
        await cut.Find("input[role=combobox]").InputAsync("jonas weber");
        Assert.Equal(["Jonas Weber", "Add “jonas weber”"], Labels(cut));

        cut.Render(p => p.Add(c => c.AllowNew, false));
        Assert.Empty(cut.FindAll(".fl-combobox__option--new"));
        cut.Render(p => p.Add(c => c.AllowNew, true).Add(c => c.ReadOnly, true));
        Assert.Empty(cut.FindAll(".fl-combobox__option--new"));
        cut.Render(p => p.Add(c => c.ReadOnly, false).Add(c => c.Disabled, true));
        Assert.Empty(cut.FindAll(".fl-combobox__option--new"));

        cut.Render(p => p.Add(c => c.Disabled, false).AddUnmatched("aria-label", "Labels").AddUnmatched("maxlength", "40"));
        Assert.Equal("40", cut.Find("input[role=combobox]").GetAttribute("maxlength"));
    }

    [Fact]
    public async Task AllowNewWaitsForTheSearchAndIsNotOfferedForAValueItReturns()
    {
        var searches = Channel.CreateUnbounded<TaskCompletionSource<IReadOnlyList<FlComboboxOption>>>();
        var cut = _context.Render<FlCombobox<string[]>>(p => Many(p, []).Add(c => c.AllowNew, true).AddUnmatched("aria-label", "Labels").Add(c => c.Search, (_, _) =>
        {
            var answer = new TaskCompletionSource<IReadOnlyList<FlComboboxOption>>();
            searches.Writer.TryWrite(answer);
            return new ValueTask<IReadOnlyList<FlComboboxOption>>(answer.Task);
        }));

        Task typed = cut.Find("input[role=combobox]").InputAsync("pr");
        var search = await NextSearchAsync(cut, searches);
        Assert.Empty(cut.FindAll("[role=option]"));
        Assert.Equal("Searching…", cut.Find(".fl-combobox__status").TextContent.Trim());
        search.SetResult([new("priya", "Priya Nair")]);
        await typed;
        Assert.Equal(["Priya Nair", "Add “pr”"], Labels(cut));
        Assert.True(cut.Find(".fl-combobox__status").HasAttribute("hidden"));

        typed = cut.Find("input[role=combobox]").InputAsync("priya");
        (await NextSearchAsync(cut, searches)).SetResult([new("priya", "Priya Nair")]);
        await typed;
        Assert.Equal(["Priya Nair"], Labels(cut));

        typed = cut.Find("input[role=combobox]").InputAsync("Pia");
        (await NextSearchAsync(cut, searches)).SetResult([]);
        await typed;
        await cut.Find(".fl-combobox__option--new").ClickAsync(new MouseEventArgs());
        Assert.Equal(["Pia"], _model.Many);
        Assert.False(searches.Reader.TryRead(out _));
    }

    [Fact]
    public async Task AllowNewIsNotOfferedForTheLabelOfAChosenValueWhoseOptionIsGone()
    {
        IReadOnlyList<FlComboboxOption> answer = [new("priya", "Priya Nair")];
        var cut = _context.Render<FlCombobox<string[]>>(p => Many(p, []).Add(c => c.AllowNew, true).AddUnmatched("aria-label", "Labels")
            .Add(c => c.Search, (_, _) => new ValueTask<IReadOnlyList<FlComboboxOption>>(answer)));

        await cut.Find("input[role=combobox]").InputAsync("pr");
        await cut.Find("[role=option]:not(.fl-combobox__option--new)").ClickAsync(new MouseEventArgs());
        Assert.Equal(["priya"], _model.Many);

        answer = [];
        await cut.Find("input[role=combobox]").InputAsync("Priya Nair");
        Assert.Empty(cut.FindAll(".fl-combobox__option--new"));
        await cut.Find("input[role=combobox]").InputAsync("Priya");
        Assert.Equal(["Add “Priya”"], Labels(cut));
    }

    [Fact]
    public async Task AllowNewIsNotOfferedForTheValueOfAnOptionThatItsLabelDoesNotShow()
    {
        var cut = _context.Render<FlCombobox<string[]>>(p => Many(p, [new("x7", "Billing")]).Add(c => c.AllowNew, true).AddUnmatched("aria-label", "Labels"));

        await cut.Find("input[role=combobox]").InputAsync("x7");
        Assert.Empty(Labels(cut));
        await cut.Find("input[role=combobox]").InputAsync("x8");
        Assert.Equal(["Add “x8”"], Labels(cut));
    }

    [Fact]
    public async Task AllowNewOffersNothingWhileTheSearchForTheLatestTextRuns()
    {
        var searches = Channel.CreateUnbounded<TaskCompletionSource<IReadOnlyList<FlComboboxOption>>>();
        var cut = _context.Render<FlCombobox<string[]>>(p => Many(p, []).Add(c => c.AllowNew, true).AddUnmatched("aria-label", "Labels").Add(c => c.Search, (_, _) =>
        {
            var answer = new TaskCompletionSource<IReadOnlyList<FlComboboxOption>>();
            searches.Writer.TryWrite(answer);
            return new ValueTask<IReadOnlyList<FlComboboxOption>>(answer.Task);
        }));

        Task typed = cut.Find("input[role=combobox]").InputAsync("pr");
        (await NextSearchAsync(cut, searches)).SetResult([]);
        await typed;
        Assert.Equal(["Add “pr”"], Labels(cut));

        typed = cut.Find("input[role=combobox]").InputAsync("pri");
        var search = await NextSearchAsync(cut, searches);
        Assert.Empty(cut.FindAll("[role=option]"));
        search.SetResult([]);
        await typed;
        Assert.Equal(["Add “pri”"], Labels(cut));
    }

    [Fact]
    public async Task AllowNewShowsAndAddsATextWithMarkupCharactersAsItWasTyped()
    {
        const string text = "<b>Q&A</b> \"draft\"";
        var cut = _context.Render<FlCombobox<string[]>>(p => Many(p, []).Add(c => c.AllowNew, true).AddUnmatched("aria-label", "Labels"));

        await cut.Find("input[role=combobox]").InputAsync(text);
        Assert.Equal(text, cut.Find(".fl-combobox__option--new bdi").TextContent);
        Assert.Empty(cut.FindAll(".fl-combobox__option--new b"));
        await cut.Find(".fl-combobox__option--new").ClickAsync(new MouseEventArgs());
        Assert.Equal([text], _model.Many);
    }

    [Fact]
    public async Task AllowNewPutsTheNewValueLastAndOutsideTheGroups()
    {
        var cut = _context.Render<FlCombobox<string[]>>(p => Many(p).Add(c => c.AllowNew, true).AddUnmatched("aria-label", "Labels"));

        await cut.Find("input[role=combobox]").InputAsync("es");
        Assert.Equal(["Design", "Research", "Add “es”"], Labels(cut));
        IElement added = cut.Find(".fl-combobox__option--new");
        Assert.Null(added.Closest(".fl-combobox__group"));
        Assert.Equal("listbox", added.ParentElement!.GetAttribute("role"));
        Assert.True(added.ParentElement.LastElementChild!.ClassList.Contains("fl-combobox__option--new"));
    }

    [Fact]
    public async Task AllowNewIsNotOfferedForAChosenValueOrTheLabelOfItsTagAfterItsOptionLeavesTheOptions()
    {
        _model.Many = ["a"];
        var cut = _context.Render<FlCombobox<string[]>>(p => Many(p, [new("a", "b"), new("c", "d")]).Add(c => c.AllowNew, true).AddUnmatched("aria-label", "Labels"));

        cut.Render(p => p.Add(c => c.Options, [new FlComboboxOption("c", "d")]));
        await cut.Find("input[role=combobox]").InputAsync("b");
        Assert.Empty(cut.FindAll(".fl-combobox__option--new"));
        await cut.Find("input[role=combobox]").InputAsync("a");
        Assert.Empty(cut.FindAll(".fl-combobox__option--new"));
        await cut.Find("input[role=combobox]").InputAsync("e");
        Assert.Equal(["Add “e”"], Labels(cut));
    }

    [Fact]
    public async Task UnderSearchAllowNewIsNotOfferedForAChosenValueOrAnOptionThatTheSearchDoesNotReturn()
    {
        _model.Many = ["ada"];
        var cut = _context.Render<FlCombobox<string[]>>(p => Many(p).Add(c => c.AllowNew, true).AddUnmatched("aria-label", "Labels")
            .Add(c => c.Search, (_, _) => new ValueTask<IReadOnlyList<FlComboboxOption>>(Array.Empty<FlComboboxOption>())));

        await cut.Find("input[role=combobox]").InputAsync("Ada Lindqvist");
        Assert.Empty(cut.FindAll(".fl-combobox__option--new"));
        await cut.Find("input[role=combobox]").InputAsync("Jonas Weber");
        Assert.Empty(cut.FindAll(".fl-combobox__option--new"));
        await cut.Find("input[role=combobox]").InputAsync("Jonas");
        Assert.Equal(["Add “Jonas”"], Labels(cut));
    }

    [Fact]
    public void TheTextOfANewValueComesFromTheHostsProvider()
    {
        using var context = new BunitContext();
        context.Services.AddSingleton<IFlTextProvider>(new French());
        context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        var cut = context.Render<FlCombobox<string[]>>(p => Many(p, []).Add(c => c.AllowNew, true).AddUnmatched("aria-label", "Étiquettes"));
        cut.Find("input[role=combobox]").Input("Urgent");
        Assert.Equal("Ajouter « Urgent »", cut.Find(".fl-combobox__option--new .fl-combobox__option-label").TextContent);
        Assert.Equal("Urgent", cut.Find(".fl-combobox__option--new bdi").TextContent);
    }

    [Theory]
    [InlineData("Ajouter {{{0}}}", "Ajouter {Urgent}", true)]
    [InlineData("Ajouter une valeur", "Ajouter une valeur", false)]
    public void TheTextOfANewValueIsFormattedAsEveryOtherText(string template, string label, bool placed)
    {
        using var context = new BunitContext();
        context.Services.AddSingleton<IFlTextProvider>(new AddText(template));
        context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        var cut = context.Render<FlCombobox<string[]>>(p => Many(p, []).Add(c => c.AllowNew, true).AddUnmatched("aria-label", "Étiquettes"));
        cut.Find("input[role=combobox]").Input("Urgent");

        Assert.Equal(label, cut.Find(".fl-combobox__option--new .fl-combobox__option-label").TextContent);
        Assert.Equal(placed, cut.FindAll(".fl-combobox__option--new bdi").Count == 1);
    }

    [Fact]
    public void AllowNewLeavesTheStaticCheckboxGroupAsItIs()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Static", false));
        _model.Many = ["design", "Billing"];
        var cut = _context.Render<FlCombobox<string[]>>(p => Many(p).Add(c => c.AllowNew, true).AddUnmatched("aria-label", "Labels"));

        Assert.Equal(["ada", "jonas", "tomas", "design", "research", "Billing"], cut.FindAll("input[type=checkbox]").Select(box => box.GetAttribute("value")));
        Assert.Empty(cut.FindAll("input[type=text], [role=combobox], .fl-combobox__option--new"));
    }

    [Fact]
    public async Task OneChoiceWithAllowNewTakesTheTypedTextAsTheValueAndTheOptionsAsSuggestions()
    {
        _model.One = "jonas";
        var cut = _context.Render<FlCombobox<string?>>(p => One(p).Add(c => c.AllowNew, true).AddUnmatched("id", "scope").AddUnmatched("name", "scope"));
        IElement input = cut.Find("input[role=combobox]");
        Assert.True(input.HasAttribute("data-fl-text"));
        Assert.Equal("list", input.GetAttribute("aria-autocomplete"));

        await input.InputAsync("  media.*  ");
        Assert.Equal("media.*", _model.One);
        Assert.Empty(cut.FindAll(".fl-combobox__option--new"));
        Assert.Equal("No option matches.", cut.Find(".fl-combobox__status").TextContent.Trim());

        await cut.Find("input[role=combobox]").InputAsync("Ada");
        Assert.Equal("Ada", _model.One);
        Assert.Equal(["Ada Lindqvist"], Labels(cut));
        await cut.Find("input[role=combobox]").InputAsync("Ada Lindqvist");
        Assert.Equal("ada", _model.One);
        await cut.Find("input[role=combobox]").InputAsync("Tomas Berg");
        Assert.Equal("ada", _model.One);

        await cut.Find("input[role=combobox]").InputAsync("media.*");
        await cut.Find("input[role=combobox]").BlurAsync(new FocusEventArgs());
        cut.Render(p => One(p));
        Assert.Equal("media.*", _model.One);
        Assert.Equal("media.*", cut.Find("input[role=combobox]").GetAttribute("value"));
        Assert.Equal("media.*", cut.Find("input[type=hidden][name=scope]").GetAttribute("value"));

        await Option(cut, "Jonas Weber").ClickAsync(new MouseEventArgs());
        cut.Render(p => One(p));
        Assert.Equal("jonas", _model.One);
        Assert.Equal("Jonas Weber", cut.Find("input[role=combobox]").GetAttribute("value"));

        await cut.Find("input[role=combobox]").InputAsync("");
        await cut.Find("input[role=combobox]").BlurAsync(new FocusEventArgs());
        Assert.Null(_model.One);

        var single = _context.Render<FlCombobox<string?>>(p => One(p).AddUnmatched("aria-label", "Owner"));
        Assert.False(single.Find("input[role=combobox]").HasAttribute("data-fl-text"));
    }

    [Fact]
    public async Task OneChoiceWithAllowNewTakesNoTextWhileItCannotChange()
    {
        _model.One = "jonas";
        var cut = _context.Render<FlCombobox<string?>>(p => One(p).Add(c => c.AllowNew, true).Add(c => c.ReadOnly, true).AddUnmatched("aria-label", "Scope"));
        await cut.Find("input[role=combobox]").InputAsync("media.*");
        await cut.Find("input[role=combobox]").BlurAsync(new FocusEventArgs());
        Assert.Equal("jonas", _model.One);
    }

    [Fact]
    public void StaticOneChoiceWithAllowNewIsATextInputWithTheOptionsAsSuggestions()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Static", false));
        _model.One = "media.*";
        var cut = _context.Render<FlCombobox<string?>>(p => One(p).Add(c => c.AllowNew, true).Add(c => c.Size, FlSize.Small).Add(c => c.Placeholder, "A name or a pattern")
            .AddUnmatched("id", "scope").AddUnmatched("name", "scope").AddUnmatched("class", "host-box").AddUnmatched("maxlength", "80"));

        Assert.Equal("fl-input fl-input--s host-box", cut.Find("span").ClassName);
        IElement input = cut.Find("span > input.fl-input__control#scope[type=text]");
        Assert.Equal(("scope", "media.*", "scope__list"), (input.GetAttribute("name"), input.GetAttribute("value"), input.GetAttribute("list")));
        Assert.Equal(("A name or a pattern", "80"), (input.GetAttribute("placeholder"), input.GetAttribute("maxlength")));
        Assert.Equal(["ada", "jonas", "design", "research"], cut.FindAll("datalist#scope__list > option").Select(option => option.GetAttribute("value")));
        Assert.Equal("Ada Lindqvist", cut.Find("datalist > option").GetAttribute("label"));
        Assert.Empty(cut.FindAll("select, [role=combobox], input[type=hidden]"));

        cut.Render(p => p.Add(c => c.Disabled, true));
        Assert.True(cut.Find("input").HasAttribute("disabled"));
    }

    public void Dispose() => _context.Dispose();

    private static async Task<TaskCompletionSource<IReadOnlyList<FlComboboxOption>>> NextSearchAsync(IRenderedComponent<IComponent> cut,
        Channel<TaskCompletionSource<IReadOnlyList<FlComboboxOption>>> searches)
    {
        CancellationToken token = Xunit.TestContext.Current.CancellationToken;
        var answer = await searches.Reader.ReadAsync(token).AsTask().WaitAsync(TimeSpan.FromSeconds(5), token);
        // The search is asked before the render that shows it is running, so let the dispatcher finish.
        await cut.InvokeAsync(() => { });
        return answer;
    }

    private static string[] Labels(IRenderedComponent<IComponent> cut) =>
        [.. cut.FindAll("[role=option] > .fl-combobox__option-label").Select(label => label.TextContent)];

    private static IElement Option(IRenderedComponent<IComponent> cut, string label) =>
        cut.FindAll("[role=option]").Single(option => option.QuerySelector(".fl-combobox__option-label")!.TextContent == label);

    private static string OptionValue(IElement option) =>
        System.Text.Encoding.UTF8.GetString(Convert.FromHexString(option.Id![(option.Id!.LastIndexOf('-') + 1)..]));

    private ComponentParameterCollectionBuilder<FlCombobox<string?>> One(ComponentParameterCollectionBuilder<FlCombobox<string?>> parameters,
        IReadOnlyList<FlComboboxOption>? options = null) =>
        parameters.Add(c => c.Options, options ?? Members).Add(c => c.Value, _model.One).Add(c => c.ValueExpression, () => _model.One)
            .Add(c => c.ValueChanged, v => _model.One = v);

    private ComponentParameterCollectionBuilder<FlCombobox<string[]>> Many(ComponentParameterCollectionBuilder<FlCombobox<string[]>> parameters,
        IReadOnlyList<FlComboboxOption>? options = null) =>
        parameters.Add(c => c.Options, options ?? Members).Add(c => c.Value, _model.Many).Add(c => c.ValueExpression, () => _model.Many)
            .Add(c => c.ValueChanged, v => _model.Many = v!);

    private sealed class Choice
    {
        public string? One { get; set; }
        public string[] Many { get; set; } = [];
    }

    private sealed class ListChoice
    {
        public List<string> Many { get; set; } = [];
    }

    private sealed class French : IFlTextProvider
    {
        public string? GetText(FlText text) => text switch
        {
            FlText.Remove => "Supprimer {0}",
            FlText.ComboboxShowOptions => "Afficher les options",
            FlText.ComboboxOptions => "Choix",
            FlText.ComboboxEmpty => "Aucun choix.",
            FlText.ComboboxAdd => "Ajouter « {0} »",
            _ => null,
        };
    }

    private sealed class AddText(string template) : IFlTextProvider
    {
        public string? GetText(FlText text) => text == FlText.ComboboxAdd ? template : null;
    }
}
