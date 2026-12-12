using System.Text.Json;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace FluentCMS.Components.Tests.Overlays;

public sealed class FlCommandPaletteTests : IDisposable
{
    private static readonly FlCommandPaletteItem[] Items =
    [
        new("projects", "Projects") { Group = "Go to", Icon = FlIcons.Layers, Href = "projects", Keys = ["G", "P"] },
        new("members", "Members") { Group = "Go to", Href = "members" },
        new("new", "New project") { Group = "Commands", Icon = FlIcons.Plus },
        new("export", "Export the members") { Group = "Commands", Note = "Needs the owner role", Disabled = true, Href = "export" },
        new("report", "Quarterly report") { Note = "Project" },
    ];

    private readonly BunitContext _context = new();

    private void Interactive() => _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));

    private void Static() => _context.Renderer.SetRendererInfo(new RendererInfo("Static", false));

    private static ChangeEventArgs Toggle(long sequence, bool open) => new() { Value = JsonSerializer.SerializeToElement(new { sequence, open }) };

    private static string[] Labels(IRenderedComponent<FlCommandPalette> cut) =>
        [.. cut.FindAll("[role=option] > .fl-command-palette__text").Select(text => text.ChildNodes[0].TextContent)];

    [Fact]
    public void RendersANamedModalSearchWithGroupsLinksAndADisabledResult()
    {
        Interactive();
        var cut = _context.Render<FlCommandPalette>(p => p.Add(c => c.Items, Items).Add(c => c.Placeholder, "Find anything")
            .AddUnmatched("id", "cmd").AddUnmatched("class", "host").AddUnmatched("role", "region").AddUnmatched("data-test", "1"));

        IElement dialog = cut.Find("dialog");
        Assert.Equal("fl-command-palette host", dialog.ClassName);
        Assert.Equal("cmd", dialog.Id);
        Assert.Equal("Command palette", dialog.GetAttribute("aria-label"));
        Assert.Equal("any", dialog.GetAttribute("closedby"));
        Assert.Equal("Control+K", dialog.GetAttribute("data-fl-shortcut"));
        Assert.Equal("0:0", dialog.GetAttribute("data-fl-overlay-open"));
        Assert.Equal("1", dialog.GetAttribute("data-test"));
        Assert.False(dialog.HasAttribute("role"));
        Assert.False(dialog.HasAttribute("open"));
        Assert.Equal(["div", "div", "p", "footer"], dialog.Children.Select(child => child.LocalName));

        IElement input = cut.Find("dialog > .fl-command-palette__search > input.fl-command-palette__input[role=combobox]");
        Assert.Equal("cmd-input", input.Id);
        Assert.Equal("Search or run a command", input.GetAttribute("aria-label"));
        Assert.Equal("cmd-list", input.GetAttribute("aria-controls"));
        Assert.Equal("list", input.GetAttribute("aria-autocomplete"));
        Assert.Equal("true", input.GetAttribute("aria-expanded"));
        Assert.Equal("Find anything", input.GetAttribute("placeholder"));
        Assert.True(input.HasAttribute("autofocus"));
        // The active option is the script's: the component renders neither attribute.
        Assert.False(input.HasAttribute("aria-activedescendant"));
        Assert.Empty(cut.FindAll("[aria-selected]"));

        IElement list = cut.Find("dialog > div.fl-command-palette__list[role=listbox]#cmd-list");
        Assert.Equal("Results", list.GetAttribute("aria-label"));
        Assert.Equal("", list.GetAttribute("data-fl-query"));
        Assert.False(list.HasAttribute("hidden"));
        Assert.Equal(["Projects", "Members", "New project", "Export the members", "Quarterly report"], Labels(cut));
        Assert.Equal(["cmd-option-70726f6a65637473", "cmd-option-6d656d62657273", "cmd-option-6e6577", "cmd-option-6578706f7274", "cmd-option-7265706f7274"],
            cut.FindAll("[role=option]").Select(option => option.Id));

        IElement[] groups = [.. cut.FindAll("[role=listbox] > [role=group]")];
        Assert.Equal(["Go to", "Commands"], groups.Select(group => cut.Find($"#{group.GetAttribute("aria-labelledby")}").TextContent));
        Assert.Equal([2, 2], groups.Select(group => group.QuerySelectorAll("[role=option]").Length));
        Assert.Equal("cmd-option-7265706f7274", cut.Find("[role=listbox] > [role=option]").Id);

        // A destination is a link that Tab passes over. A result that cannot run is never a link.
        IElement projects = cut.Find("#cmd-option-70726f6a65637473");
        Assert.Equal("a", projects.LocalName);
        Assert.Equal("projects", projects.GetAttribute("href"));
        Assert.Equal("-1", projects.GetAttribute("tabindex"));
        Assert.NotNull(projects.QuerySelector("svg.fl-icon"));
        Assert.Equal(["G", "P"], projects.QuerySelectorAll(".fl-command-palette__shortcut > kbd.fl-kbd").Select(key => key.TextContent));
        IElement export = cut.Find("#cmd-option-6578706f7274");
        Assert.Equal("div", export.LocalName);
        Assert.Equal("true", export.GetAttribute("aria-disabled"));
        Assert.False(export.HasAttribute("href"));
        Assert.Equal("Needs the owner role", export.QuerySelector(".fl-command-palette__meta")!.TextContent);
        Assert.Equal(["Export the members", "Needs the owner role"], export.QuerySelector(".fl-command-palette__text")!.ChildNodes.Select(node => node.TextContent));
        Assert.Equal("div", cut.Find("#cmd-option-6e6577").LocalName);

        Assert.True(cut.Find("p.fl-command-palette__empty[role=status]").HasAttribute("hidden"));
        Assert.Equal(["to move", "Enter to run", "Esc to close"], cut.FindAll("footer.fl-command-palette__footer > span").Select(hint => hint.TextContent.Trim()));
    }

    [Fact]
    public async Task TypingFiltersTheLabelsAnswersTheTextAndSaysWhatMatchesNothing()
    {
        Interactive();
        var cut = _context.Render<FlCommandPalette>(p => p.Add(c => c.Items, Items).Add(c => c.EmptyHint, "Try the name of a project.").AddUnmatched("id", "cmd"));

        await cut.Find("input").InputAsync("MEM");
        Assert.Equal(["Members", "Export the members"], Labels(cut));
        Assert.Equal("MEM", cut.Find("[role=listbox]").GetAttribute("data-fl-query"));
        Assert.Equal("true", cut.Find("input").GetAttribute("aria-expanded"));

        await cut.Find("input").InputAsync("invoice");
        Assert.Empty(cut.FindAll("[role=option]"));
        Assert.True(cut.Find("[role=listbox]").HasAttribute("hidden"));
        Assert.Equal("false", cut.Find("input").GetAttribute("aria-expanded"));
        IElement empty = cut.Find("p.fl-command-palette__empty");
        Assert.False(empty.HasAttribute("hidden"));
        Assert.Equal("Nothing matches “invoice”", empty.QuerySelector("strong")!.TextContent);
        Assert.Equal("Try the name of a project.", empty.QuerySelector("span")!.TextContent);

        // A text of spaces is no text: the items are back and nothing is said.
        await cut.Find("input").InputAsync("  ");
        Assert.Equal(5, cut.FindAll("[role=option]").Count);
        Assert.True(cut.Find("p.fl-command-palette__empty").HasAttribute("hidden"));
    }

    [Fact]
    public async Task ASearchShowsOnlyTheAnswerToTheLatestText()
    {
        Interactive();
        var calls = new List<(string Text, TaskCompletionSource<IReadOnlyList<FlCommandPaletteItem>> Answer, CancellationToken Token)>();
        ValueTask<IReadOnlyList<FlCommandPaletteItem>> Search(string text, CancellationToken token)
        {
            var answer = new TaskCompletionSource<IReadOnlyList<FlCommandPaletteItem>>();
            calls.Add((text, answer, token));
            return new(answer.Task);
        }
        var cut = _context.Render<FlCommandPalette>(p => p.Add(c => c.Items, Items).Add(c => c.Search, Search).AddUnmatched("id", "cmd"));

        Task first = cut.Find("input").InputAsync(" p ");
        Assert.Equal("p", Assert.Single(calls).Text);
        Assert.Equal("true", cut.Find("[role=listbox]").GetAttribute("aria-busy"));
        Assert.Empty(cut.FindAll("[role=option]"));
        IElement status = cut.Find("p.fl-command-palette__empty");
        Assert.False(status.HasAttribute("hidden"));
        Assert.Equal("Searching…", status.QuerySelector("strong")!.TextContent);
        Assert.NotNull(status.QuerySelector("svg.fl-icon--spin"));
        // The list still answers the text before this one.
        Assert.Equal("", cut.Find("[role=listbox]").GetAttribute("data-fl-query"));

        Task second = cut.Find("input").InputAsync("pr");
        Assert.Equal(2, calls.Count);
        Assert.True(calls[0].Token.IsCancellationRequested);
        Assert.False(calls[1].Token.IsCancellationRequested);

        // The newer answer arrives first, and the older one, which ignored its token, arrives after it.
        calls[1].Answer.SetResult([new("pr-1", "Pricing page") { Href = "pricing" }]);
        await second;
        calls[0].Answer.SetResult([new("p-1", "Pavel Novak")]);
        await first;

        cut.WaitForAssertion(() => Assert.Equal(["Pricing page"], Labels(cut)));
        Assert.Equal("pr", cut.Find("[role=listbox]").GetAttribute("data-fl-query"));
        Assert.False(cut.Find("[role=listbox]").HasAttribute("aria-busy"));
        Assert.True(cut.Find("p.fl-command-palette__empty").HasAttribute("hidden"));

        // An empty text asks nothing and shows the items.
        await cut.Find("input").InputAsync("");
        Assert.Equal(2, calls.Count);
        Assert.Equal(5, cut.FindAll("[role=option]").Count);
    }

    [Fact]
    public async Task AFailureOfASearchThatANewerTextReplacedIsNotRaised()
    {
        Interactive();
        var answers = new List<TaskCompletionSource<IReadOnlyList<FlCommandPaletteItem>>>();
        var cut = _context.Render<FlCommandPalette>(p => p.Add(c => c.Search, (_, _) =>
        {
            answers.Add(new());
            return new ValueTask<IReadOnlyList<FlCommandPaletteItem>>(answers[^1].Task);
        }).AddUnmatched("id", "cmd"));

        Task first = cut.Find("input").InputAsync("a");
        Task second = cut.Find("input").InputAsync("ab");
        answers[0].SetException(new OperationCanceledException());
        await first;
        answers[1].SetResult([new("ab", "Abacus")]);
        await second;

        cut.WaitForAssertion(() => Assert.Equal(["Abacus"], Labels(cut)));
    }

    [Fact]
    public async Task AFailedSearchOfTheLatestTextIsShownAndReportedAndTheNextTextSearchesAgain()
    {
        Interactive();
        var answers = new List<TaskCompletionSource<IReadOnlyList<FlCommandPaletteItem>>>();
        var errors = new List<Exception>();
        var cut = _context.Render<FlCommandPalette>(p => p.Add(c => c.Search, (_, _) =>
        {
            answers.Add(new());
            return new ValueTask<IReadOnlyList<FlCommandPaletteItem>>(answers[^1].Task);
        }).Add(c => c.OnSearchError, (Exception error) => errors.Add(error)).AddUnmatched("id", "cmd"));

        Task first = cut.Find("input").InputAsync("a");
        var failure = new HttpRequestException("The index is down.");
        answers[0].SetException(failure);
        await first;
        Assert.Same(failure, Assert.Single(errors));
        Assert.False(_context.Renderer.UnhandledException.IsCompleted);
        var status = cut.Find("[role=status]");
        Assert.False(status.HasAttribute("hidden"));
        Assert.Equal("Could not search. Change the text to try again.", status.TextContent.Trim());
        Assert.Empty(cut.FindAll("[role=option]"));
        Assert.Null(cut.Find("[role=listbox]").GetAttribute("aria-busy"));

        Task second = cut.Find("input").InputAsync("ab");
        answers[1].SetResult([new("ab", "Abacus")]);
        await second;
        Assert.Equal(["Abacus"], Labels(cut));
        Assert.True(cut.Find("[role=status]").HasAttribute("hidden"));
        Assert.Single(errors);
    }

    [Fact]
    public async Task ChoosingClosesThePaletteEmptiesItAndTellsTheHostOnce()
    {
        Interactive();
        var ran = new List<string>();
        var cut = _context.Render<FlCommandPalette>(p => p.Add(c => c.Items, Items).Add(c => c.OnRun, item => ran.Add(item.Id)).AddUnmatched("id", "cmd"));

        await cut.Find("dialog").TriggerEventAsync("onfloverlaytoggle", Toggle(1, true));
        Assert.Equal("1:1", cut.Find("dialog").GetAttribute("data-fl-overlay-open"));
        await cut.Find("input").InputAsync("new");
        Assert.Equal(["New project"], Labels(cut));

        await cut.Find("#cmd-option-6e6577").ClickAsync(new());
        Assert.Equal(["new"], ran);
        Assert.Equal("0:1", cut.Find("dialog").GetAttribute("data-fl-overlay-open"));
        Assert.Equal("", cut.Find("input").GetAttribute("value") ?? "");
        Assert.Equal(5, cut.FindAll("[role=option]").Count);

        // A second press that was sent before the palette closed runs nothing.
        await cut.Find("#cmd-option-6e6577").ClickAsync(new());
        Assert.Equal(["new"], ran);

        // A link tells the host too; the browser follows it.
        await cut.Find("dialog").TriggerEventAsync("onfloverlaytoggle", Toggle(2, true));
        await cut.Find("#cmd-option-70726f6a65637473").ClickAsync(new());
        Assert.Equal(["new", "projects"], ran);

        // A result that cannot run has no handler, so a click that a script sends cannot run it.
        Assert.Throws<MissingEventHandlerException>(() => cut.Find("#cmd-option-6578706f7274").Click());
        Assert.Equal(2, ran.Count);
    }

    [Fact]
    public async Task AToggleOfThePageIsFollowedAndAClosedPaletteOpensAgainOnItsItems()
    {
        Interactive();
        var cut = _context.Render<FlCommandPalette>(p => p.Add(c => c.Items, Items).AddUnmatched("id", "cmd"));
        IElement dialog = cut.Find("dialog");

        await dialog.TriggerEventAsync("onfloverlaytoggle", Toggle(1, true));
        await cut.Find("input").InputAsync("mem");
        Assert.Equal(2, cut.FindAll("[role=option]").Count);
        await dialog.TriggerEventAsync("onfloverlaytoggle", Toggle(2, false));
        Assert.Equal("0:2", cut.Find("dialog").GetAttribute("data-fl-overlay-open"));
        Assert.Equal(5, cut.FindAll("[role=option]").Count);
        Assert.Equal("", cut.Find("[role=listbox]").GetAttribute("data-fl-query"));

        // An answer to a toggle that was already answered changes nothing.
        await dialog.TriggerEventAsync("onfloverlaytoggle", Toggle(1, true));
        Assert.Equal("0:2", cut.Find("dialog").GetAttribute("data-fl-overlay-open"));
    }

    [Fact]
    public async Task ABoundPaletteShowsWhatItsHostHolds()
    {
        Interactive();
        var heard = new List<bool>();
        var cut = _context.Render<FlCommandPalette>(p => p.Add(c => c.Items, Items).Add(c => c.Open, true)
            .Add(c => c.OpenChanged, open => heard.Add(open)).AddUnmatched("id", "cmd"));
        Assert.Equal("1:0", cut.Find("dialog").GetAttribute("data-fl-overlay-open"));

        // The host keeps its value, which refuses the close: the palette shows again.
        await cut.Find("dialog").TriggerEventAsync("onfloverlaytoggle", Toggle(1, false));
        Assert.Equal([false], heard);
        Assert.Equal("1:1", cut.Find("dialog").GetAttribute("data-fl-overlay-open"));

        await cut.Find("#cmd-option-6e6577").ClickAsync(new());
        Assert.Equal([false, false], heard);
        cut.Render(p => p.Add(c => c.Open, false));
        Assert.Equal("0:1", cut.Find("dialog").GetAttribute("data-fl-overlay-open"));
    }

    [Fact]
    public async Task APaletteThatItsHostClosesOpensAgainEmpty()
    {
        Interactive();
        int searches = 0;
        var answer = new TaskCompletionSource<IReadOnlyList<FlCommandPaletteItem>>();
        CancellationToken token = default;
        var cut = _context.Render<FlCommandPalette>(p => p.Add(c => c.Items, Items).Add(c => c.Open, true)
            .Add(c => c.Search, (_, cancellation) =>
            {
                searches++;
                token = cancellation;
                return new ValueTask<IReadOnlyList<FlCommandPaletteItem>>(answer.Task);
            }).AddUnmatched("id", "cmd"));

        Task typing = cut.Find("input").InputAsync("pr");
        Assert.Equal("true", cut.Find("[role=listbox]").GetAttribute("aria-busy"));

        // The page reports no close that the host made, so the component empties itself and gives the search up.
        cut.Render(p => p.Add(c => c.Open, false));
        Assert.Equal("0:0", cut.Find("dialog").GetAttribute("data-fl-overlay-open"));
        Assert.True(token.IsCancellationRequested);
        Assert.Equal("", cut.Find("input").GetAttribute("value") ?? "");
        Assert.Equal(5, cut.FindAll("[role=option]").Count);
        Assert.False(cut.Find("[role=listbox]").HasAttribute("aria-busy"));

        answer.SetResult([new("late", "Late answer")]);
        await typing;
        Assert.Equal(5, cut.FindAll("[role=option]").Count);
        Assert.Equal(1, searches);
    }

    [Fact]
    public void WithoutAnInteractiveModeItIsASearchFormThatGoesToThePageOfResults()
    {
        Static();
        var cut = _context.Render<FlCommandPalette>(p => p.Add(c => c.Items, Items).Add(c => c.SearchAction, "search").Add(c => c.SearchName, "text")
            .Add(c => c.Placeholder, "Find anything").Add(c => c.SearchFields, "<input type=\"hidden\" name=\"theme\" value=\"dark\">").AddUnmatched("id", "cmd"));

        IElement dialog = cut.Find("dialog.fl-command-palette#cmd");
        Assert.Equal("Command palette", dialog.GetAttribute("aria-label"));
        Assert.Equal("any", dialog.GetAttribute("closedby"));
        Assert.Equal("Control+K", dialog.GetAttribute("data-fl-shortcut"));
        // A closed palette carries no state where nothing would answer a toggle.
        Assert.False(dialog.HasAttribute("data-fl-overlay-open"));
        Assert.Equal(["form", "footer"], dialog.Children.Select(child => child.LocalName));

        IElement form = cut.Find("dialog > form.fl-command-palette__search[role=search]");
        Assert.Equal("get", form.GetAttribute("method"));
        Assert.Equal("search", form.GetAttribute("action"));
        IElement input = form.QuerySelector("input.fl-command-palette__input")!;
        Assert.Equal("search", input.GetAttribute("type"));
        Assert.Equal("text", input.GetAttribute("name"));
        Assert.Equal("cmd-input", input.Id);
        Assert.Equal("Search or run a command", input.GetAttribute("aria-label"));
        Assert.True(input.HasAttribute("autofocus"));
        Assert.False(input.HasAttribute("role"));
        Assert.Equal("dark", form.QuerySelector("input[type=hidden][name=theme]")!.GetAttribute("value"));
        Assert.Empty(cut.FindAll("[role=listbox], [role=option], [role=status]"));
        Assert.Equal(["Enter to search", "Esc to close"], cut.FindAll("footer > span").Select(hint => hint.TextContent.Trim()));
    }

    [Fact]
    public void WithoutAnInteractiveModeAndWithoutAPageOfResultsItRendersNothing()
    {
        Static();
        var cut = _context.Render<FlCommandPalette>(p => p.Add(c => c.Items, Items).AddUnmatched("id", "cmd"));

        Assert.Equal("", cut.Markup.Trim());
    }

    [Fact]
    public void TheShortcutAndTheNamesAreTheHostsToChange()
    {
        Interactive();
        var cut = _context.Render<FlCommandPalette>(p => p.Add(c => c.Shortcut, null).Add(c => c.Label, "Search the articles")
            .Add(c => c.InputLabel, "Search by title").Add(c => c.LoadingText, "Looking…").AddUnmatched("id", "find"));

        IElement dialog = cut.Find("dialog");
        Assert.False(dialog.HasAttribute("data-fl-shortcut"));
        Assert.Equal("Search the articles", dialog.GetAttribute("aria-label"));
        Assert.Equal("Search by title", cut.Find("input").GetAttribute("aria-label"));
        // With no item there is no result to show, and nothing is said before a text is typed.
        Assert.Equal("false", cut.Find("input").GetAttribute("aria-expanded"));
        Assert.True(cut.Find("[role=listbox]").HasAttribute("hidden"));
        Assert.True(cut.Find("[role=status]").HasAttribute("hidden"));

        cut.Render(p => p.Add(c => c.Shortcut, " Control+J "));
        Assert.Equal("Control+J", cut.Find("dialog").GetAttribute("data-fl-shortcut"));
    }

    [Fact]
    public void TheTextsComeFromTheProvider()
    {
        _context.Services.AddSingleton<IFlTextProvider>(new French());
        Interactive();
        var cut = _context.Render<FlCommandPalette>(p => p.Add(c => c.Items, Items).AddUnmatched("id", "cmd"));

        Assert.Equal("Palette de commandes", cut.Find("dialog").GetAttribute("aria-label"));
        Assert.Equal("Rechercher", cut.Find("input").GetAttribute("aria-label"));
        Assert.Equal("Résultats", cut.Find("[role=listbox]").GetAttribute("aria-label"));
        cut.Find("input").Input("zzz");
        Assert.Equal("Rien pour « zzz »", cut.Find("p.fl-command-palette__empty > strong").TextContent);
    }

    [Fact]
    public void RefusesAMissingIdAndItemsThatCannotBeToldApart()
    {
        Interactive();
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlCommandPalette>(p => p.Add(c => c.Items, Items)));
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlCommandPalette>(p => p
            .Add(c => c.Items, [new("a", "One"), new("a", "Two")]).AddUnmatched("id", "cmd")));
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlCommandPalette>(p => p
            .Add(c => c.Items, [new("a", " ")]).AddUnmatched("id", "cmd")));
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlCommandPalette>(p => p
            .Add(c => c.SearchName, " ").AddUnmatched("id", "cmd")));
    }

    public void Dispose() => _context.Dispose();

    private sealed class French : IFlTextProvider
    {
        public string? GetText(FlText text) => text switch
        {
            FlText.CommandPalette => "Palette de commandes",
            FlText.CommandPaletteSearch => "Rechercher",
            FlText.CommandPaletteResults => "Résultats",
            FlText.CommandPaletteEmpty => "Rien pour « {0} »",
            _ => null,
        };
    }
}
