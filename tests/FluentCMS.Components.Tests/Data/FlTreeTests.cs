using System.Text.Json;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace FluentCMS.Components.Tests.Data;

public sealed class FlTreeTests : IDisposable
{
    private readonly BunitContext _context = new();

    private static IReadOnlyList<FlTreeItem> Files() =>
    [
        new("projects", "Projects")
        {
            Icon = FlIcons.Folder, IconOpen = FlIcons.FolderOpen, Count = 3,
            Children =
            [
                new("brief", "Brief.pdf") { Icon = FlIcons.FileText },
                new("wireframes", "Wireframes") { Count = 1, Children = [new("home", "Home.png")] },
                new("archive", "Archive") { Branch = true },
            ],
        },
        new("members", "Members") { Count = 1 },
        new("restricted", "Restricted") { Disabled = true },
    ];

    private static IReadOnlyList<FlTreeItem> Site() =>
    [
        new("docs", "Documentation")
        {
            Href = "docs", Icon = FlIcons.Folder, IconOpen = FlIcons.FolderOpen,
            Children = [new("install", "Install") { Href = "docs/install" }, new("theming", "Theming") { Href = "docs/theming", Disabled = true }],
        },
        new("blog", "Blog") { Href = "blog", Branch = true },
        new("drafts", "Drafts") { Branch = true },
        new("about", "About"),
    ];

    private void Interactive() => _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));

    private void Static() => _context.Renderer.SetRendererInfo(new RendererInfo("Static", false));

    private static Task RequestAsync(IRenderedComponent<FlTree> cut, string request) =>
        cut.Find("ul.fl-tree").TriggerEventAsync("onfltreerequest", new ChangeEventArgs { Value = JsonSerializer.SerializeToElement(request) });

    private static IElement Item(IRenderedComponent<FlTree> cut, string id) => cut.Find($"[data-fl-tree-item='{id}']");

    private static string[] Ids(IRenderedComponent<FlTree> cut) =>
        [.. cut.FindAll("[data-fl-tree-item]").Select(item => item.GetAttribute("data-fl-tree-item")!)];

    [Fact]
    public void StaticFormIsNestedListsOfLinksWithTheCurrentPageAndNothingToOperate()
    {
        Static();
        int loads = 0;
        var cut = _context.Render<FlTree>(p => p.Add(c => c.Label, "Site").Add(c => c.Items, Site()).Add(c => c.Current, "install")
            .Add(c => c.Selected, "about").Add(c => c.LoadChildren, (_, _) =>
            {
                loads++;
                return Task.FromResult<IReadOnlyList<FlTreeItem>>([]);
            }));

        var list = cut.Find("ul.fl-tree");
        Assert.Equal("Site", list.GetAttribute("aria-label"));
        Assert.Empty(cut.FindAll("[role=tree], [role=treeitem], [role=group], [role=status], [tabindex], [aria-expanded], [aria-selected], [aria-level], [data-fl-tree], [data-fl-tree-item], .fl-tree__toggle"));
        Assert.Equal(["docs", "docs/install", "blog"], cut.FindAll("a[href]").Select(link => link.GetAttribute("href")));
        Assert.Equal("Install", Assert.Single(cut.FindAll("[aria-current]")).TextContent);
        Assert.Equal("page", cut.Find("a[href='docs/install']").GetAttribute("aria-current"));

        // Every level the host listed is open, with the icon of an open branch; a branch that would load is its link alone.
        Assert.Equal(2, cut.FindAll("ul.fl-tree > li:first-child > ul.fl-tree__group > li").Count);
        Assert.Contains(cut.Find("a[href='docs'] > svg > path").GetAttribute("d")!, FlIcons.FolderOpen.Content, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("a[href='blog'] + ul"));
        Assert.Equal(0, loads);

        // As a link button: a link that cannot be followed keeps its role and is no Tab stop.
        var disabled = cut.Find("ul.fl-tree__group > li:last-child > a");
        Assert.False(disabled.HasAttribute("href"));
        Assert.Equal("link", disabled.GetAttribute("role"));
        Assert.Equal("true", disabled.GetAttribute("aria-disabled"));

        // No address, nothing to follow: text.
        Assert.Equal(["Drafts", "About"], cut.FindAll("li > span.fl-tree__row").Select(row => row.TextContent));
    }

    [Fact]
    public void TreeFormRendersRolesLevelsAndEveryState()
    {
        Interactive();
        var cut = _context.Render<FlTree>(p => p.Add(c => c.Label, "Files").Add(c => c.Items, Files())
            .Add(c => c.Selected, "brief").Add(c => c.Expanded, ["projects"]).Add(c => c.Current, "members"));

        var tree = cut.Find("ul.fl-tree[role=tree][data-fl-tree]");
        Assert.Equal("Files", tree.GetAttribute("aria-label"));
        Assert.Empty(cut.FindAll("[tabindex], a, [role=status]"));
        Assert.Equal(["projects", "brief", "wireframes", "archive", "members", "restricted"], Ids(cut));
        Assert.All(cut.FindAll("[data-fl-tree-item]"), item => Assert.Equal("treeitem", item.GetAttribute("role")));
        Assert.Equal(["1", "2", "2", "2", "1", "1"], cut.FindAll("[data-fl-tree-item]").Select(item => item.GetAttribute("aria-level")));

        var projects = Item(cut, "projects");
        Assert.Equal("true", projects.GetAttribute("aria-expanded"));
        Assert.Equal("group", projects.QuerySelector(":scope > ul.fl-tree__group")!.GetAttribute("role"));
        Assert.Equal("true", projects.QuerySelector(":scope > .fl-tree__row > .fl-tree__toggle")!.GetAttribute("aria-hidden"));
        Assert.Contains(projects.QuerySelector(":scope > .fl-tree__row > svg > path")!.GetAttribute("d")!, FlIcons.FolderOpen.Content, StringComparison.Ordinal);
        Assert.Equal("3", projects.QuerySelector(":scope > .fl-tree__row > .fl-tree__count > [aria-hidden=true]")!.TextContent);
        Assert.Equal("3 items", projects.QuerySelector(":scope > .fl-tree__row > .fl-tree__count > .fl-visually-hidden")!.TextContent);
        Assert.Equal("1 item", Item(cut, "members").QuerySelector(".fl-tree__count > .fl-visually-hidden")!.TextContent);

        // Closed: no group in the page. A leaf has neither the state nor the toggle.
        var wireframes = Item(cut, "wireframes");
        Assert.Equal("false", wireframes.GetAttribute("aria-expanded"));
        Assert.Null(wireframes.QuerySelector("ul"));
        Assert.False(Item(cut, "brief").HasAttribute("aria-expanded"));
        Assert.Null(Item(cut, "brief").QuerySelector(".fl-tree__toggle"));
        // With no loader, a branch that would load is not one.
        Assert.False(Item(cut, "archive").HasAttribute("aria-expanded"));
        Assert.Null(Item(cut, "archive").QuerySelector(".fl-tree__toggle"));

        Assert.Equal("true", Item(cut, "brief").GetAttribute("aria-selected"));
        Assert.Equal(5, cut.FindAll("[aria-selected=false]").Count);
        Assert.Equal("page", Assert.Single(cut.FindAll("[aria-current]")).GetAttribute("aria-current"));
        Assert.Equal("members", Assert.Single(cut.FindAll("[aria-current]")).GetAttribute("data-fl-tree-item"));
        Assert.Equal("restricted", Assert.Single(cut.FindAll("[aria-disabled=true]")).GetAttribute("data-fl-tree-item"));
        Assert.Empty(cut.FindAll("[aria-busy]"));
    }

    [Fact]
    public void TreeOfLinksKeepsItsLinksAndSelectsNone()
    {
        Interactive();
        var cut = _context.Render<FlTree>(p => p.Add(c => c.Label, "Site").Add(c => c.Items, Site()).Add(c => c.Current, "install")
            .Add(c => c.Expanded, ["docs"]).Add(c => c.Selected, "install"));

        Assert.Equal(["docs", "docs/install", "blog"], cut.FindAll("li[role=treeitem] > a.fl-tree__row").Select(link => link.GetAttribute("href")));
        Assert.Empty(cut.FindAll("a[tabindex], a[aria-current]"));
        Assert.Equal("page", Item(cut, "install").GetAttribute("aria-current"));
        // A link is followed, not selected; the items with no address still can be.
        Assert.Equal(["drafts", "about"], cut.FindAll("[aria-selected]").Select(item => item.GetAttribute("data-fl-tree-item")));
        // A disabled link has no address left, and is still read.
        Assert.NotNull(Item(cut, "theming").QuerySelector(":scope > span.fl-tree__row"));
        Assert.Equal("true", Item(cut, "theming").GetAttribute("aria-disabled"));
    }

    [Fact]
    public void PrerenderForAnInteractiveModeRendersTheTreeItWillBe()
    {
        Static();
        var cut = _context.Render<FlTree>(p => p.Add(c => c.Label, "Files").Add(c => c.Items, Files()).Add(c => c.Expanded, ["projects"])
            .SetAssignedRenderMode(RenderMode.InteractiveServer));

        Assert.NotNull(cut.Find("ul.fl-tree[role=tree][data-fl-tree]"));
        Assert.Equal("true", Item(cut, "projects").GetAttribute("aria-expanded"));
        Assert.Equal(6, cut.FindAll("[role=treeitem]").Count);
    }

    [Fact]
    public async Task WithoutCallbacksTheTreeKeepsWhatWasOpenedAndSelectedUntilTheHostPassesAnotherValue()
    {
        Interactive();
        IReadOnlyList<FlTreeItem> items = Files();
        var cut = _context.Render<FlTree>(p => p.Add(c => c.Label, "Files").Add(c => c.Items, items).Add(c => c.Expanded, ["projects"]));

        await RequestAsync(cut, "expand:wireframes");
        await RequestAsync(cut, "expand:wireframes");
        Assert.Equal("true", Item(cut, "wireframes").GetAttribute("aria-expanded"));
        Assert.Equal("3", Item(cut, "home").GetAttribute("aria-level"));
        await RequestAsync(cut, "select:home");
        Assert.Equal("home", Assert.Single(cut.FindAll("[aria-selected=true]")).GetAttribute("data-fl-tree-item"));

        // Another render with the same values changes nothing.
        cut.Render(p => p.Add(c => c.Items, items).Add(c => c.Expanded, ["projects"]));
        Assert.Equal("true", Item(cut, "wireframes").GetAttribute("aria-expanded"));
        Assert.Equal("true", Item(cut, "home").GetAttribute("aria-selected"));

        await RequestAsync(cut, "collapse:projects");
        Assert.Equal(["projects", "members", "restricted"], Ids(cut));
        await RequestAsync(cut, "collapse:projects");
        Assert.Equal("false", Item(cut, "projects").GetAttribute("aria-expanded"));

        cut.Render(p => p.Add(c => c.Items, items).Add(c => c.Expanded, ["projects", "wireframes"]).Add(c => c.Selected, "brief"));
        Assert.Equal("true", Item(cut, "projects").GetAttribute("aria-expanded"));
        Assert.Equal("true", Item(cut, "brief").GetAttribute("aria-selected"));
    }

    [Fact]
    public async Task ABoundHostGetsEachChangeOnceAsAProposalAndWhatItKeepsIsShown()
    {
        Interactive();
        List<string> proposals = [];
        List<string?> choices = [];
        string[] open = ["elsewhere", "projects"];
        var cut = _context.Render<FlTree>(p => p.Add(c => c.Label, "Files").Add(c => c.Items, Files()).Add(c => c.Selected, "brief")
            .Add(c => c.Expanded, open).Add(c => c.ExpandedChanged, ids => proposals.Add(string.Join(",", ids))).Add(c => c.SelectedChanged, choices.Add));

        await RequestAsync(cut, "expand:wireframes");
        await RequestAsync(cut, "collapse:projects");
        await RequestAsync(cut, "select:members");
        // An id the tree does not hold is the host's and stays in the proposal.
        Assert.Equal(["elsewhere,projects,wireframes", "elsewhere"], proposals);
        Assert.Equal(["members"], choices);

        // The host kept its values: nothing moved.
        Assert.Equal("true", Item(cut, "projects").GetAttribute("aria-expanded"));
        Assert.Equal("false", Item(cut, "wireframes").GetAttribute("aria-expanded"));
        Assert.Equal("true", Item(cut, "brief").GetAttribute("aria-selected"));
        Assert.Equal(open, cut.Instance.Expanded);

        // What is already so, cannot be, or is not in the tree asks nothing.
        await RequestAsync(cut, "expand:projects");
        await RequestAsync(cut, "collapse:wireframes");
        await RequestAsync(cut, "expand:brief");
        await RequestAsync(cut, "select:brief");
        await RequestAsync(cut, "select:restricted");
        await RequestAsync(cut, "select:gone");
        await RequestAsync(cut, "toggle:projects");
        await RequestAsync(cut, "projects");
        await cut.Find("ul.fl-tree").TriggerEventAsync("onfltreerequest", new ChangeEventArgs { Value = JsonSerializer.SerializeToElement(new { id = "projects" }) });
        Assert.Equal(2, proposals.Count);
        Assert.Single(choices);
    }

    [Fact]
    public async Task ASecondRequestWaitsForTheHostsAnswerToTheFirst()
    {
        Interactive();
        var gate = new TaskCompletionSource();
        IReadOnlyList<string> open = [];
        List<string> proposals = [];
        IReadOnlyList<FlTreeItem> items = Files();
        IRenderedComponent<FlTree> cut = null!;
        cut = _context.Render<FlTree>(p => p.Add(c => c.Label, "Files").Add(c => c.Items, items).Add(c => c.Expanded, open)
            .Add(c => c.ExpandedChanged, async ids =>
            {
                proposals.Add(string.Join(",", ids));
                await gate.Task;
                open = ids;
                cut.Render(q => q.Add(c => c.Expanded, open));
            }));

        Task first = RequestAsync(cut, "expand:projects");
        Task second = RequestAsync(cut, "expand:members");
        Task third = RequestAsync(cut, "collapse:projects");
        Assert.Equal(["projects"], proposals);
        gate.SetResult();
        await Task.WhenAll(first, second, third);

        // Members has nothing to open, and the close is built from the list with Projects in it.
        Assert.Equal(["projects", ""], proposals);
    }

    [Fact]
    public async Task ABranchLoadsOnceWhenItOpensAndShowsThatItWaits()
    {
        Interactive();
        List<(string Id, TaskCompletionSource<IReadOnlyList<FlTreeItem>> Answer)> loads = [];
        var cut = _context.Render<FlTree>(p => p.Add(c => c.Label, "Files").Add(c => c.Items, Files()).Add(c => c.Expanded, ["projects"])
            .Add(c => c.LoadChildren, (item, _) =>
            {
                loads.Add((item.Id, new()));
                return loads[^1].Answer.Task;
            }));

        // With a loader the branch has a toggle, and nothing loads until it opens.
        var archive = Item(cut, "archive");
        Assert.Equal("false", archive.GetAttribute("aria-expanded"));
        Assert.Empty(loads);
        Assert.Equal("", cut.Find("p.fl-visually-hidden[role=status]").TextContent);

        await RequestAsync(cut, "expand:archive");
        await RequestAsync(cut, "expand:archive");
        cut.Render();
        Assert.Equal("archive", Assert.Single(loads).Id);
        Assert.Equal("true", archive.GetAttribute("aria-expanded"));
        Assert.Equal("true", archive.GetAttribute("aria-busy"));
        Assert.Null(archive.QuerySelector("ul"));
        Assert.Contains("fl-icon--spin", archive.QuerySelector(".fl-tree__toggle > svg")!.ClassName, StringComparison.Ordinal);
        Assert.Equal("Loading", cut.Find("[role=status]").TextContent);

        loads[0].Answer.SetResult([new("old", "Old.pdf"), new("older", "Older") { Branch = true }]);
        cut.WaitForAssertion(() => Assert.Equal(["old", "older"], archive.QuerySelectorAll("ul > li").Select(item => item.GetAttribute("data-fl-tree-item"))));
        Assert.False(archive.HasAttribute("aria-busy"));
        Assert.Equal("3", Item(cut, "old").GetAttribute("aria-level"));
        Assert.Equal("", cut.Find("[role=status]").TextContent);

        // Closed and opened again, it shows what it loaded.
        await RequestAsync(cut, "collapse:archive");
        await RequestAsync(cut, "expand:archive");
        Assert.NotNull(Item(cut, "old"));
        Assert.Single(loads);

        // A loaded branch that loads in turn, and one with nothing in it.
        await RequestAsync(cut, "expand:older");
        cut.WaitForAssertion(() => Assert.Equal(2, loads.Count));
        loads[1].Answer.SetResult([]);
        cut.WaitForAssertion(() => Assert.Equal("No items", Item(cut, "older").QuerySelector("ul > li[aria-disabled=true]")?.TextContent));
        var empty = Item(cut, "older").QuerySelector("ul > li")!;
        Assert.Equal("treeitem", empty.GetAttribute("role"));
        Assert.Equal("4", empty.GetAttribute("aria-level"));
        Assert.False(empty.HasAttribute("aria-selected"));
        Assert.False(empty.HasAttribute("data-fl-tree-item"));
    }

    [Fact]
    public async Task AFailedLoadLeavesARowThatTriesAgain()
    {
        Interactive();
        int loads = 0;
        var answer = new TaskCompletionSource<IReadOnlyList<FlTreeItem>>();
        var cut = _context.Render<FlTree>(p => p.Add(c => c.Label, "Files").Add(c => c.Items, Files()).Add(c => c.Expanded, ["projects", "archive"])
            .Add(c => c.LoadChildren, (_, _) => ++loads == 1 ? Task.FromException<IReadOnlyList<FlTreeItem>>(new TimeoutException("No answer.")) : answer.Task));

        var archive = Item(cut, "archive");
        cut.WaitForAssertion(() => Assert.NotNull(archive.QuerySelector("ul[role=group] > li[data-fl-tree-retry=archive]")));
        var retry = archive.QuerySelector("ul > li")!;
        Assert.Equal("treeitem", retry.GetAttribute("role"));
        Assert.Equal("3", retry.GetAttribute("aria-level"));
        Assert.Equal("Could not load. Try again", retry.TextContent);
        Assert.False(retry.HasAttribute("aria-selected"));
        Assert.Equal("true", archive.GetAttribute("aria-expanded"));
        Assert.False(archive.HasAttribute("aria-busy"));
        Assert.Equal("Archive could not be loaded", cut.Find("[role=status]").TextContent);
        Assert.Equal(1, loads);

        await RequestAsync(cut, "retry:archive");
        await RequestAsync(cut, "retry:archive");
        cut.WaitForAssertion(() => Assert.Equal(2, loads));
        Assert.Equal("true", archive.GetAttribute("aria-busy"));
        Assert.Null(archive.QuerySelector("ul"));
        Assert.Equal("Loading", cut.Find("[role=status]").TextContent);

        answer.SetResult([new("old", "Old.pdf")]);
        cut.WaitForAssertion(() => Assert.NotNull(Item(cut, "old")));
        Assert.Equal(2, loads);
    }

    [Fact]
    public async Task AnAnswerThatNobodyWaitsForIsDropped()
    {
        Interactive();
        List<(TaskCompletionSource<IReadOnlyList<FlTreeItem>> Answer, CancellationToken Cancelled)> loads = [];
        IReadOnlyList<FlTreeItem> items = Files();
        Func<FlTreeItem, CancellationToken, Task<IReadOnlyList<FlTreeItem>>> loader = (_, cancelled) =>
        {
            loads.Add((new(), cancelled));
            return loads[^1].Answer.Task;
        };
        var cut = _context.Render<FlTree>(p => p.Add(c => c.Label, "Files").Add(c => c.Items, items).Add(c => c.Expanded, ["projects"])
            .Add(c => c.LoadChildren, loader));

        // Closed while it loads: the load is given up, and opening it again asks again.
        await RequestAsync(cut, "expand:archive");
        cut.WaitForAssertion(() => Assert.Single(loads));
        await RequestAsync(cut, "collapse:archive");
        Assert.True(loads[0].Cancelled.IsCancellationRequested);
        await RequestAsync(cut, "expand:archive");
        cut.WaitForAssertion(() => Assert.Equal(2, loads.Count));
        Assert.False(loads[1].Cancelled.IsCancellationRequested);

        loads[0].Answer.SetResult([new("late", "Late.pdf")]);
        await cut.InvokeAsync(() => { });
        Assert.Empty(cut.FindAll("[data-fl-tree-item=late]"));
        Assert.Equal("true", Item(cut, "archive").GetAttribute("aria-busy"));
        loads[1].Answer.SetResult([new("fresh", "Fresh.pdf")]);
        cut.WaitForAssertion(() => Assert.NotNull(Item(cut, "fresh")));
        Assert.Empty(cut.FindAll("[data-fl-tree-item=late]"));

        // Another instance of the items is other data: what was loaded goes, and the open branch asks again.
        cut.Render(p => p.Add(c => c.Items, Files()).Add(c => c.Expanded, ["projects", "archive"]).Add(c => c.LoadChildren, loader));
        cut.WaitForAssertion(() => Assert.Equal(3, loads.Count));
        Assert.Empty(cut.FindAll("[data-fl-tree-item=fresh]"));
        Assert.Equal("true", Item(cut, "archive").GetAttribute("aria-busy"));

        // And an answer to the items that were replaced is late too.
        cut.Render(p => p.Add(c => c.Items, Files()).Add(c => c.Expanded, ["projects", "archive"]).Add(c => c.LoadChildren, loader));
        cut.WaitForAssertion(() => Assert.Equal(4, loads.Count));
        Assert.True(loads[2].Cancelled.IsCancellationRequested);
        loads[2].Answer.SetResult([new("stale", "Stale.pdf")]);
        loads[3].Answer.SetResult([new("current", "Current.pdf")]);
        cut.WaitForAssertion(() => Assert.NotNull(Item(cut, "current")));
        Assert.Empty(cut.FindAll("[data-fl-tree-item=stale]"));

        // Nothing answers a tree that is gone.
        cut.Render(p => p.Add(c => c.Items, Files()).Add(c => c.Expanded, ["projects", "archive"]).Add(c => c.LoadChildren, loader));
        cut.WaitForAssertion(() => Assert.Equal(5, loads.Count));
        ((IDisposable)cut.Instance).Dispose();
        Assert.True(loads[4].Cancelled.IsCancellationRequested);
        int renders = cut.RenderCount;
        loads[4].Answer.SetResult([]);
        await cut.InvokeAsync(() => { });
        Assert.Equal(renders, cut.RenderCount);
    }

    [Fact]
    public async Task LoadedItemsWithAnIdTheTreeHoldsFailTheBranchWhichTheHostHearsOfAndCanBeTriedAgain()
    {
        Interactive();
        var answers = new List<TaskCompletionSource<IReadOnlyList<FlTreeItem>>>();
        var errors = new List<FlTreeLoadError>();
        var cut = _context.Render<FlTree>(p => p.Add(c => c.Label, "Files").Add(c => c.Items, Files()).Add(c => c.Expanded, ["projects", "archive"])
            .Add(c => c.LoadChildren, (_, _) =>
            {
                answers.Add(new());
                return answers[^1].Task;
            })
            .Add(c => c.OnLoadError, (FlTreeLoadError error) => errors.Add(error)));
        cut.WaitForAssertion(() => Assert.Single(answers));
        var archive = Item(cut, "archive");
        var brief = Item(cut, "brief");
        Assert.Equal("true", archive.GetAttribute("aria-busy"));

        answers[0].SetResult([new("old", "Old.pdf"), new("brief", "Brief again.pdf")]);
        cut.WaitForAssertion(() => Assert.Single(errors));
        Assert.False(_context.Renderer.UnhandledException.IsCompleted);
        Assert.Equal("archive", errors[0].Item.Id);
        Assert.Contains("'brief'", Assert.IsType<InvalidOperationException>(errors[0].Exception).Message, StringComparison.Ordinal);

        // The tree that is left holds none of the refused items and can be asked again.
        Assert.False(archive.HasAttribute("aria-busy"));
        Assert.NotNull(archive.QuerySelector("[data-fl-tree-retry=archive]"));
        Assert.Null(archive.QuerySelector("[data-fl-tree-item]"));
        Assert.Equal("Brief.pdf", brief.TextContent);
        Assert.Equal("Archive could not be loaded", cut.Find("[role=status]").TextContent);

        await RequestAsync(cut, "retry:archive");
        cut.WaitForAssertion(() => Assert.Equal(2, answers.Count));
        answers[1].SetResult([new("old", "Old.pdf")]);
        cut.WaitForAssertion(() => Assert.NotNull(Item(cut, "old")));
        Assert.Single(errors);
    }

    [Fact]
    public async Task AFailedLoadReachesTheHostOnceAndOnlyWhileItsBranchWaitsForIt()
    {
        Interactive();
        var answers = new List<TaskCompletionSource<IReadOnlyList<FlTreeItem>>>();
        var errors = new List<FlTreeLoadError>();
        var cut = _context.Render<FlTree>(p => p.Add(c => c.Label, "Files").Add(c => c.Items, Files()).Add(c => c.Expanded, ["projects", "archive"])
            .Add(c => c.LoadChildren, (_, _) =>
            {
                answers.Add(new());
                return answers[^1].Task;
            })
            .Add(c => c.OnLoadError, (FlTreeLoadError error) => errors.Add(error)));
        cut.WaitForAssertion(() => Assert.Single(answers));

        // A load given up by closing its branch fails unheard.
        await RequestAsync(cut, "collapse:archive");
        answers[0].SetException(new OperationCanceledException());
        await cut.InvokeAsync(() => { });
        Assert.Empty(errors);

        await RequestAsync(cut, "expand:archive");
        cut.WaitForAssertion(() => Assert.Equal(2, answers.Count));
        var failure = new HttpRequestException("The store is down.");
        answers[1].SetException(failure);
        cut.WaitForAssertion(() => Assert.Single(errors));
        Assert.Same(failure, errors[0].Exception);
        Assert.Equal("archive", errors[0].Item.Id);
        Assert.NotNull(Item(cut, "archive").QuerySelector("[data-fl-tree-retry=archive]"));
    }

    [Fact]
    public async Task ARequestStillWaitingWhenTheTreeGoesIsDropped()
    {
        Interactive();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = new List<string>();
        var cut = _context.Render<FlTree>(p => p.Add(c => c.Label, "Files").Add(c => c.Items, Files())
            .Add(c => c.SelectedChanged, async (string? id) =>
            {
                calls.Add("select:" + id);
                await gate.Task;
            })
            .Add(c => c.ExpandedChanged, (IReadOnlyList<string> expanded) => calls.Add("expand:" + string.Join(',', expanded))));

        Task first = RequestAsync(cut, "select:members");
        Task second = RequestAsync(cut, "expand:projects");
        Assert.Equal(["select:members"], calls);

        // A request that started may finish; the one that waits behind it never reaches the host that is gone.
        await _context.DisposeComponentsAsync();
        gate.SetResult();
        await Task.WhenAll(first, second);
        Assert.Equal(["select:members"], calls);
    }

    [Fact]
    public void TextsComeFromTheHostsProvider()
    {
        _context.Services.AddSingleton<IFlTextProvider, TreeTexts>();
        Interactive();
        var gate = new TaskCompletionSource<IReadOnlyList<FlTreeItem>>();
        IReadOnlyList<FlTreeItem> items =
        [
            new("a", "Dossier") { Count = 1280, Branch = true, Children = [] },
            new("b", "Membres") { Count = 1 },
            new("c", "Archive") { Branch = true },
            new("d", "Partage") { Branch = true },
        ];
        var cut = _context.Render<FlTree>(p => p.Add(c => c.Label, "Fichiers").Add(c => c.Items, items).Add(c => c.Expanded, ["a", "c", "d"])
            .Add(c => c.LoadChildren, (item, _) => item.Id == "c" ? Task.FromException<IReadOnlyList<FlTreeItem>>(new InvalidOperationException()) : gate.Task));

        Assert.Equal("1,280 éléments", Item(cut, "a").QuerySelector(".fl-tree__count > .fl-visually-hidden")!.TextContent);
        Assert.Equal("1 élément", Item(cut, "b").QuerySelector(".fl-tree__count > .fl-visually-hidden")!.TextContent);
        Assert.Equal("Vide", Item(cut, "a").QuerySelector("ul > li")!.TextContent);
        cut.WaitForAssertion(() => Assert.Equal("Réessayer", Item(cut, "c").QuerySelector("ul > li")?.TextContent));
        Assert.Equal("Chargement", cut.Find("[role=status]").TextContent);
        gate.SetResult([]);
        cut.WaitForAssertion(() => Assert.Equal("Échec : Archive", cut.Find("[role=status]").TextContent));
    }

    [Fact]
    public void OwnsItsAttributesAndKeepsTheHostsOwn()
    {
        Interactive();
        var host = new Dictionary<string, object>
        {
            ["CLASS"] = "extra", ["id"] = "files", ["data-x"] = "1", ["ROLE"] = "list", ["TabIndex"] = "0", ["ARIA-LABEL"] = "Other", ["DATA-FL-TREE"] = "no",
        };
        var cut = _context.Render<FlTree>(p => p.Add(c => c.Label, "Files").Add(c => c.Items, Files()).Add(c => c.AdditionalAttributes, host));

        var tree = cut.Find("ul#files[data-x='1']");
        Assert.Equal("fl-tree extra", tree.ClassName);
        Assert.Equal("tree", tree.GetAttribute("role"));
        Assert.Equal("Files", tree.GetAttribute("aria-label"));
        Assert.Equal("", tree.GetAttribute("data-fl-tree"));
        Assert.False(tree.HasAttribute("tabindex"));
        Assert.Equal(7, host.Count);
    }

    [Fact]
    public void RejectsATreeWithNoNameAndItemsWithNoIdentity()
    {
        Interactive();
        Assert.Contains("Label", Assert.Throws<InvalidOperationException>(() =>
            _context.Render<FlTree>(p => p.Add(c => c.Label, " ").Add(c => c.Items, Files()))).Message, StringComparison.Ordinal);
        using (var nameless = new BunitContext())
        {
            nameless.Renderer.SetRendererInfo(new RendererInfo("Server", true));
            Assert.Contains("Items", Assert.Throws<InvalidOperationException>(() =>
                nameless.Render<FlTree>(p => p.Add(c => c.Label, "Files").Add(c => c.Items, null!))).Message, StringComparison.Ordinal);
        }

        foreach (IReadOnlyList<FlTreeItem> items in new IReadOnlyList<FlTreeItem>[]
        {
            [new("a", "One"), new("b", "Two") { Children = [new("a", "Again")] }],
            [new(" ", "No id")],
            [new("a", " ")],
        })
        {
            using var context = new BunitContext();
            context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
            Assert.Contains("Id", Assert.Throws<InvalidOperationException>(() =>
                context.Render<FlTree>(p => p.Add(c => c.Label, "Files").Add(c => c.Items, items))).Message, StringComparison.Ordinal);
        }
    }

    private static IReadOnlyList<FlTreeItem> Chain(int depth, string prefix = "n")
    {
        FlTreeItem? item = null;
        for (int level = depth; level >= 1; level--)
        {
            item = new FlTreeItem($"{prefix}{level}", $"Level {level}") { Children = item is null ? null : [item] };
        }
        return [item!];
    }

    [Fact]
    public void ATreeAsDeepAsItsLimitRendersInEitherFormAndOneLevelDeeperIsRefused()
    {
        string[] all = [.. Enumerable.Range(1, 64).Select(level => $"n{level}")];
        foreach (bool interactive in new[] { false, true })
        {
            using var context = new BunitContext();
            context.Renderer.SetRendererInfo(interactive ? new RendererInfo("Server", true) : new RendererInfo("Static", false));

            var cut = context.Render<FlTree>(p => p.Add(c => c.Label, "Deep").Add(c => c.Items, Chain(64)).Add(c => c.Expanded, all));
            Assert.Equal(64, cut.FindAll("li.fl-tree__item").Count);
            if (interactive)
            {
                Assert.Equal("64", cut.Find("[data-fl-tree-item=n64]").GetAttribute("aria-level"));
            }

            string message = Assert.Throws<InvalidOperationException>(() =>
                context.Render<FlTree>(p => p.Add(c => c.Label, "Deep").Add(c => c.Items, Chain(65)))).Message;
            Assert.Contains("MaxDepth", message, StringComparison.Ordinal);
            Assert.Contains("'n65'", message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void AHierarchyFarPastTheLimitIsRefusedWithoutRecursingThroughIt()
    {
        Static();
        Assert.Contains("MaxDepth", Assert.Throws<InvalidOperationException>(() =>
            _context.Render<FlTree>(p => p.Add(c => c.Label, "Deep").Add(c => c.Items, Chain(200_000)))).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void LimitsTheHostSetsHoldInEitherForm()
    {
        IReadOnlyList<FlTreeItem> Items(int count) => [.. Enumerable.Range(1, count).Select(i => new FlTreeItem($"i{i}", $"Item {i}"))];
        foreach (bool interactive in new[] { false, true })
        {
            using var context = new BunitContext();
            context.Renderer.SetRendererInfo(interactive ? new RendererInfo("Server", true) : new RendererInfo("Static", false));

            var cut = context.Render<FlTree>(p => p.Add(c => c.Label, "Few").Add(c => c.Items, Items(5)).Add(c => c.MaxItems, 5));
            Assert.Equal(5, cut.FindAll("li.fl-tree__item").Count);
            Assert.Contains("MaxItems", Assert.Throws<InvalidOperationException>(() =>
                context.Render<FlTree>(p => p.Add(c => c.Label, "Few").Add(c => c.Items, Items(6)).Add(c => c.MaxItems, 5))).Message, StringComparison.Ordinal);

            cut = context.Render<FlTree>(p => p.Add(c => c.Label, "Shallow").Add(c => c.Items, Chain(2)).Add(c => c.Expanded, ["n1"]).Add(c => c.MaxDepth, 2));
            Assert.Equal(2, cut.FindAll("li.fl-tree__item").Count);
            Assert.Contains("MaxDepth", Assert.Throws<InvalidOperationException>(() =>
                context.Render<FlTree>(p => p.Add(c => c.Label, "Shallow").Add(c => c.Items, Chain(3)).Add(c => c.MaxDepth, 2))).Message, StringComparison.Ordinal);

            Assert.Throws<InvalidOperationException>(() =>
                context.Render<FlTree>(p => p.Add(c => c.Label, "None").Add(c => c.Items, Items(1)).Add(c => c.MaxItems, 0)));
            Assert.Throws<InvalidOperationException>(() =>
                context.Render<FlTree>(p => p.Add(c => c.Label, "None").Add(c => c.Items, Items(1)).Add(c => c.MaxDepth, 0)));
        }
    }

    [Fact]
    public async Task LoadedItemsPastALimitFailTheBranchAndAnswersWithinItAreKept()
    {
        Interactive();
        var answers = new List<TaskCompletionSource<IReadOnlyList<FlTreeItem>>>();
        var errors = new List<FlTreeLoadError>();
        IReadOnlyList<FlTreeItem> items = [new("top", "Top") { Children = [new("shares", "Shares") { Branch = true }] }, new("other", "Other")];
        var cut = _context.Render<FlTree>(p => p.Add(c => c.Label, "Files").Add(c => c.Items, items).Add(c => c.Expanded, ["top", "shares"])
            .Add(c => c.MaxDepth, 3).Add(c => c.MaxItems, 5)
            .Add(c => c.LoadChildren, (_, _) =>
            {
                answers.Add(new());
                return answers[^1].Task;
            })
            .Add(c => c.OnLoadError, (FlTreeLoadError error) => errors.Add(error)));
        cut.WaitForAssertion(() => Assert.Single(answers));

        // Level 3 is the last: a child of a loaded item would be on level 4.
        answers[0].SetResult([new("deep", "Deep") { Children = [new("deeper", "Deeper")] }]);
        cut.WaitForAssertion(() => Assert.Single(errors));
        Assert.False(_context.Renderer.UnhandledException.IsCompleted);
        Assert.Contains("MaxDepth", errors[0].Exception.Message, StringComparison.Ordinal);
        Assert.NotNull(Item(cut, "shares").QuerySelector("[data-fl-tree-retry=shares]"));
        Assert.Empty(cut.FindAll("[data-fl-tree-item=deep]"));

        // Three items are held: two more fit, and a third is one too many.
        await RequestAsync(cut, "retry:shares");
        cut.WaitForAssertion(() => Assert.Equal(2, answers.Count));
        answers[1].SetResult([new("a", "A"), new("b", "B"), new("c", "C")]);
        cut.WaitForAssertion(() => Assert.Equal(2, errors.Count));
        Assert.Contains("MaxItems", errors[1].Exception.Message, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-fl-tree-item=a]"));

        await RequestAsync(cut, "retry:shares");
        cut.WaitForAssertion(() => Assert.Equal(3, answers.Count));
        answers[2].SetResult([new("a", "A"), new("b", "B")]);
        cut.WaitForAssertion(() => Assert.Equal("3", Item(cut, "b").GetAttribute("aria-level")));
        Assert.Equal(2, errors.Count);
    }

    [Fact]
    public async Task ALoadChecksOnlyItsOwnItemsAndLeavesTheRestOfTheTreeUnread()
    {
        Interactive();
        var answers = new Dictionary<string, TaskCompletionSource<IReadOnlyList<FlTreeItem>>>();
        var closed = new CountingList([new("c1", "C1"), new("c2", "C2") { Children = [new("c3", "C3")] }]);
        IReadOnlyList<FlTreeItem> items = [new("a", "A") { Branch = true }, new("b", "B") { Branch = true }, new("c", "C") { Children = closed }];
        var cut = _context.Render<FlTree>(p => p.Add(c => c.Label, "Files").Add(c => c.Items, items)
            .Add(c => c.LoadChildren, (item, _) =>
            {
                answers[item.Id] = new();
                return answers[item.Id].Task;
            }));

        await RequestAsync(cut, "expand:a");
        cut.WaitForAssertion(() => Assert.True(answers.ContainsKey("a")));
        var loaded = new CountingList([new("a1", "A1"), new("a2", "A2")]);
        answers["a"].SetResult(loaded);
        cut.WaitForAssertion(() => Assert.NotNull(Item(cut, "a2")));
        await RequestAsync(cut, "collapse:a");

        closed.Reads = 0;
        loaded.Reads = 0;
        await RequestAsync(cut, "expand:b");
        cut.WaitForAssertion(() => Assert.True(answers.ContainsKey("b")));
        var fresh = new CountingList([new("b1", "B1")]);
        answers["b"].SetResult(fresh);
        cut.WaitForAssertion(() => Assert.NotNull(Item(cut, "b1")));

        Assert.Equal(0, closed.Reads);
        Assert.Equal(0, loaded.Reads);
        Assert.True(fresh.Reads > 0);

        // What was loaded before is still held: the closed branch opens on it with no new load.
        await RequestAsync(cut, "expand:a");
        Assert.NotNull(Item(cut, "a1"));
        Assert.Equal(2, answers.Count);
    }

    public void Dispose() => _context.Dispose();

    private sealed class TreeTexts : IFlTextProvider
    {
        public string? GetText(FlText text) => text switch
        {
            FlText.TreeItems => "{0:N0} éléments",
            FlText.TreeOneItem => "1 élément",
            FlText.TreeEmpty => "Vide",
            FlText.TreeRetry => "Réessayer",
            FlText.TreeLoadFailed => "Échec : {0}",
            FlText.Loading => "Chargement",
            _ => null,
        };
    }

    private sealed class CountingList(IReadOnlyList<FlTreeItem> items) : IReadOnlyList<FlTreeItem>
    {
        public int Reads { get; set; }

        public int Count => items.Count;

        public FlTreeItem this[int index]
        {
            get
            {
                Reads++;
                return items[index];
            }
        }

        public IEnumerator<FlTreeItem> GetEnumerator()
        {
            Reads++;
            return items.GetEnumerator();
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
