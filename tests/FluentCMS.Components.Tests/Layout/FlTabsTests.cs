using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace FluentCMS.Components.Tests.Layout;

public sealed class FlTabsTests : IDisposable
{
    private readonly BunitContext _context = new();

    private sealed record Tab(string Value, string Text)
    {
        public bool Disabled { get; init; }
        public string? Href { get; init; }
        public int? Count { get; init; }
        public FlTabStatus? Status { get; init; }
        public string? StatusText { get; init; }
        public FlIconDefinition? Icon { get; init; }
        public string? Content { get; init; }
        public IReadOnlyDictionary<string, object>? Attributes { get; init; }
    }

    private static readonly Tab[] Project =
    [
        new("overview", "Overview") { Content = "The overview" },
        new("members", "Members") { Content = "The members" },
        new("billing", "Billing") { Disabled = true, Content = "Billing" },
        new("settings", "Settings") { Content = "The settings" },
    ];

    private static RenderFragment Tabs(IEnumerable<Tab> tabs) => builder =>
    {
        foreach (Tab tab in tabs)
        {
            builder.OpenComponent<FlTab>(0);
            builder.SetKey(tab.Value);
            builder.AddComponentParameter(1, nameof(FlTab.Value), tab.Value);
            builder.AddComponentParameter(2, nameof(FlTab.Text), tab.Text);
            builder.AddComponentParameter(3, nameof(FlTab.Disabled), tab.Disabled);
            builder.AddComponentParameter(4, nameof(FlTab.Href), tab.Href);
            builder.AddComponentParameter(5, nameof(FlTab.Count), tab.Count);
            builder.AddComponentParameter(6, nameof(FlTab.Status), tab.Status);
            builder.AddComponentParameter(7, nameof(FlTab.StatusText), tab.StatusText);
            builder.AddComponentParameter(8, nameof(FlTab.Icon), tab.Icon);
            if (tab.Content is { } content)
            {
                builder.AddComponentParameter(9, nameof(FlTab.ChildContent), (RenderFragment)(b => b.AddContent(0, content)));
            }
            if (tab.Attributes is { } attributes)
            {
                builder.AddMultipleAttributes(10, attributes);
            }
            builder.CloseComponent();
        }
    };

    private IRenderedComponent<FlTabs> RenderTabs(IEnumerable<Tab> tabs, Action<ComponentParameterCollectionBuilder<FlTabs>>? more = null, string label = "Project") =>
        _context.Render<FlTabs>(p =>
        {
            p.Add(t => t.Label, label).Add(t => t.ChildContent, Tabs(tabs));
            more?.Invoke(p);
        });

    private NavigationManager Navigation => _context.Services.GetRequiredService<NavigationManager>();

    [Fact]
    public void ActionsStandBesideTheListAndBeforeThePanels()
    {
        var cut = RenderTabs(Project, p => p.Add(t => t.Actions, builder => builder.AddMarkupContent(0, "<button type=\"button\">Save view</button>")));

        var children = cut.Find("div.fl-tabs").Children;
        Assert.Equal("fl-tabs__list", children[0].ClassName);
        Assert.Equal("fl-tabs__actions", children[1].ClassName);
        Assert.Contains("fl-tabs__panel", children[2].ClassName);
        Assert.Empty(cut.FindAll(".fl-tabs__list button"));
        Assert.Equal("Save view", cut.Find("div.fl-tabs__actions > button").TextContent);

        Assert.Empty(RenderTabs(Project).FindAll(".fl-tabs__actions"));
    }

    [Fact]
    public void PanelTabsAreJumpLinksToPanelsThatAreAllInThePage()
    {
        Navigation.NavigateTo("tabs?theme=dark&dir=rtl#somewhere");
        var cut = RenderTabs(Project);

        IElement root = cut.Find("div.fl-tabs");
        string id = root.Id!;
        Assert.StartsWith("fl-tabs-project_", id, StringComparison.Ordinal);
        Assert.Equal("0", root.GetAttribute("data-fl-tabs"));
        IElement list = cut.Find("div.fl-tabs > nav.fl-tabs__list");
        Assert.Equal("Project", list.GetAttribute("aria-label"));
        Assert.Null(root.GetAttribute("aria-label"));

        var tabs = cut.FindAll("nav.fl-tabs__list > a.fl-tabs__tab");
        Assert.Equal(["Overview", "Members", "Billing", "Settings"], tabs.Select(t => t.TextContent));
        Assert.Equal($"{id}__tab-6f76657276696577", tabs[0].Id);
        Assert.Equal($"tabs?theme=dark&dir=rtl#{id}__panel-6f76657276696577", tabs[0].GetAttribute("href"));
        Assert.Equal($"{id}__panel-6f76657276696577", tabs[0].GetAttribute("aria-controls"));

        // The script, not the server, makes these tabs, so a page with no script has working links.
        foreach (IElement tab in tabs)
        {
            foreach (string scriptOwned in new[] { "role", "aria-selected", "tabindex" })
            {
                Assert.False(tab.HasAttribute(scriptOwned), $"{tab.TextContent} has {scriptOwned}");
            }
        }
        Assert.False(list.HasAttribute("role"));

        var panels = cut.FindAll("div.fl-tabs > div.fl-tabs__panel");
        Assert.Equal(["The overview", "The members", "The settings"], panels.Select(p => p.TextContent));
        // With no script a panel is plain content after the links: no landmark that two sets could name alike.
        Assert.All(panels, panel => Assert.False(panel.HasAttribute("hidden") || panel.HasAttribute("role") || panel.HasAttribute("tabindex") || panel.HasAttribute("aria-labelledby")));
        Assert.Equal(tabs.Where(t => t.HasAttribute("aria-controls")).Select(t => t.GetAttribute("aria-controls")), panels.Select(p => p.Id));
        // No Value: no panel is marked, and the first, Overview's, is the one shown.
        Assert.Equal([false, false, false], panels.Select(p => p.HasAttribute("data-fl-selected")));
    }

    [Fact]
    public void ADisabledTabBetweenEnabledOnesHasNoLinkAndNoPanel()
    {
        var cut = RenderTabs(Project);
        IElement billing = cut.FindAll("a.fl-tabs__tab")[2];
        Assert.Equal("true", billing.GetAttribute("aria-disabled"));
        Assert.False(billing.HasAttribute("href"));
        Assert.False(billing.HasAttribute("aria-controls"));
        Assert.False(billing.HasAttribute("role"));
        Assert.DoesNotContain(cut.FindAll(".fl-tabs__panel"), panel => panel.TextContent == "Billing");
    }

    [Fact]
    public void ADisabledTabThatTheHostSelectedKeepsItsPanel()
    {
        var cut = RenderTabs(Project, p => p.Add(t => t.Value, "billing"));
        IElement billing = cut.FindAll("a.fl-tabs__tab")[2];
        Assert.False(billing.HasAttribute("href"));
        Assert.NotNull(billing.GetAttribute("aria-controls"));
        Assert.Equal("Billing", cut.Find(".fl-tabs__panel[data-fl-selected]").TextContent);
    }

    [Fact]
    public void TheValueChoosesThePanelAndWithoutOneTheFirstPanelIsTheFirstEnabledTab()
    {
        Tab[] tabs = [new("a", "A") { Disabled = true }, new("b", "B") { Content = "b" }, new("c", "C") { Content = "c" }];
        var cut = RenderTabs(tabs, p => p.Add(t => t.Value, "c"));
        Assert.Equal("c", cut.Find(".fl-tabs__panel[data-fl-selected]").TextContent);

        // No tab is marked; the stylesheet and the script show the first panel, whichever tab the host put first.
        cut.Render(p => p.Add(t => t.Value, "nope"));
        Assert.Empty(cut.FindAll(".fl-tabs__panel[data-fl-selected]"));
        Assert.Equal(["b", "c"], cut.FindAll(".fl-tabs__panel").Select(p => p.TextContent));
    }

    [Fact]
    public void TabsAndPanelsFollowTheHostOrderWhenTabsAreAddedAndMoved()
    {
        Tab a = new("a", "A") { Content = "a" }, b = new("b", "B") { Content = "b" }, c = new("c", "C") { Content = "c" };
        var cut = RenderTabs([a, b], p => p.Add(t => t.Value, "a"));
        string[] ids = [.. cut.FindAll("[id]").Select(e => e.Id!)];

        cut.Render(p => p.Add(t => t.ChildContent, Tabs([c, a, b])));
        Assert.Equal(["C", "A", "B"], cut.FindAll("a.fl-tabs__tab").Select(t => t.TextContent));
        Assert.Equal(["c", "a", "b"], cut.FindAll(".fl-tabs__panel").Select(p => p.TextContent));
        Assert.All(ids, id => Assert.NotNull(cut.Find($"[id='{id}']")));

        cut.Render(p => p.Add(t => t.ChildContent, Tabs([b, a, c])));
        Assert.Equal(["B", "A", "C"], cut.FindAll("a.fl-tabs__tab").Select(t => t.TextContent));
        Assert.Equal(["b", "a", "c"], cut.FindAll(".fl-tabs__panel").Select(p => p.TextContent));
        Assert.Equal(cut.FindAll("a.fl-tabs__tab").Select(t => t.GetAttribute("aria-controls")), cut.FindAll(".fl-tabs__panel").Select(p => p.Id));
    }

    [Fact]
    public async Task AnOpenDecisionKeepsThePressOpenAndTheUserCanTurnBack()
    {
        List<string?> received = [];
        var decisions = new List<TaskCompletionSource>();
        string? value = "overview";
        var cut = RenderTabs(Project, p => p.Add(t => t.Value, value).Add(t => t.ValueChanged, async (string? v) =>
        {
            received.Add(v);
            var decision = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            decisions.Add(decision);
            await decision.Task;
            value = v;
        }));
        string Answered() => cut.Find("div.fl-tabs").GetAttribute("data-fl-tabs")!;

        Task members = cut.FindAll("a.fl-tabs__tab")[1].ClickAsync(new MouseEventArgs());
        Assert.Equal("0", Answered());
        // Overview is still the value, but the user turns back to it while Members is open: the host hears it.
        Task overview = cut.FindAll("a.fl-tabs__tab")[0].ClickAsync(new MouseEventArgs());
        Assert.Equal(["members", "overview"], received);
        Assert.Equal("0", Answered());

        decisions[0].SetResult();
        await members;
        cut.WaitForAssertion(() => Assert.Equal("1", Answered()));
        decisions[1].SetResult();
        await overview;
        cut.WaitForAssertion(() => Assert.Equal("2", Answered()));
        Assert.Equal("overview", value);
    }

    [Fact]
    public async Task APressReportsTheTabToTheHostAndCountsTheAnswer()
    {
        List<string?> received = [];
        string? value = "overview";
        var cut = RenderTabs(Project, p => p.Add(t => t.Value, value).Add(t => t.ValueChanged, (string? v) =>
        {
            received.Add(v);
            value = v;
        }));

        await cut.FindAll("a.fl-tabs__tab")[1].ClickAsync(new MouseEventArgs());
        Assert.Equal(["members"], received);
        cut.Render(p => p.Add(t => t.Value, value));
        Assert.Equal("The members", cut.Find(".fl-tabs__panel[data-fl-selected]").TextContent);
        Assert.Equal("1", cut.Find("div.fl-tabs").GetAttribute("data-fl-tabs"));

        // The script passes on only presses that changed what the page shows, so each press .NET hears is
        // reported, even on the tab that is the value: the page may have shown another one in between.
        await cut.FindAll("a.fl-tabs__tab")[1].ClickAsync(new MouseEventArgs());
        Assert.Equal(["members", "members"], received);
        Assert.Equal("2", cut.Find("div.fl-tabs").GetAttribute("data-fl-tabs"));
    }

    [Fact]
    public async Task AHostThatRefusesKeepsItsSelectionAndStillAnswers()
    {
        List<string?> received = [];
        var cut = RenderTabs(Project, p => p.Add(t => t.Value, "overview").Add(t => t.ValueChanged, (string? v) => received.Add(v)));

        await cut.FindAll("a.fl-tabs__tab")[3].ClickAsync(new MouseEventArgs());
        Assert.Equal(["settings"], received);
        Assert.Equal("The overview", cut.Find(".fl-tabs__panel[data-fl-selected]").TextContent);
        // The answer changes even though the selection did not, so the script can put the old one back.
        Assert.Equal("1", cut.Find("div.fl-tabs").GetAttribute("data-fl-tabs"));
    }

    [Fact]
    public async Task WithoutABindingTheTabsKeepTheirOwnSelectionUntilTheHostSetsOne()
    {
        var cut = RenderTabs(Project, p => p.Add(t => t.Value, "overview"));
        await cut.FindAll("a.fl-tabs__tab")[1].ClickAsync(new MouseEventArgs());
        Assert.Equal("The members", cut.Find(".fl-tabs__panel[data-fl-selected]").TextContent);

        cut.Render(p => p.Add(t => t.Value, "settings"));
        Assert.Equal("The settings", cut.Find(".fl-tabs__panel[data-fl-selected]").TextContent);
    }

    [Fact]
    public async Task APressWithAModifierIsLeftToTheBrowser()
    {
        List<string?> received = [];
        var cut = RenderTabs(Project, p => p.Add(t => t.Value, "overview").Add(t => t.ValueChanged, (string? v) => received.Add(v)));
        await cut.FindAll("a.fl-tabs__tab")[1].ClickAsync(new MouseEventArgs { CtrlKey = true });
        Assert.Empty(received);
        Assert.Equal("0", cut.Find("div.fl-tabs").GetAttribute("data-fl-tabs"));
    }

    [Fact]
    public void ADisabledTabHasNoHandler()
    {
        var cut = RenderTabs(Project);
        IElement billing = cut.FindAll("a.fl-tabs__tab")[2];
        Assert.Throws<MissingEventHandlerException>(() => billing.Click());
    }

    [Fact]
    public void PageTabsAreLinksWithTheCurrentPageAndNoTabsPattern()
    {
        Tab[] pages =
        [
            new("general", "General") { Href = "settings" },
            new("roles", "Roles") { Href = "settings/roles" },
            new("keys", "API keys") { Href = "settings/keys", Count = 3 },
            new("billing", "Billing") { Href = "settings/billing", Disabled = true },
        ];
        var cut = RenderTabs(pages, p => p.Add(t => t.Value, "general"), label: "Site settings");

        IElement root = cut.Find("div.fl-tabs");
        Assert.False(root.HasAttribute("data-fl-tabs"));
        Assert.Equal("Site settings", cut.Find("nav.fl-tabs__list").GetAttribute("aria-label"));
        var links = cut.FindAll("nav.fl-tabs__list > a.fl-tabs__tab");
        Assert.Equal(["settings", "settings/roles", "settings/keys", null], links.Select(l => l.GetAttribute("href")));
        Assert.Equal(["page", null, null, null], links.Select(l => l.GetAttribute("aria-current")));
        Assert.Equal("link", links[3].GetAttribute("role"));
        Assert.Equal("true", links[3].GetAttribute("aria-disabled"));
        Assert.All(links, link => Assert.False(link.HasAttribute("id") || link.HasAttribute("aria-controls")));
        Assert.Empty(cut.FindAll(".fl-tabs__panel"));
        Assert.Throws<MissingEventHandlerException>(() => links[1].Click());

        cut.Render(p => p.Add(t => t.Value, null));
        Assert.Empty(cut.FindAll("[aria-current]"));
    }

    [Fact]
    public void TwoSetsAndTwoNamesakesGetIdsOfTheirOwnThatAHostIdReplaces()
    {
        var first = RenderTabs(Project);
        var namesake = RenderTabs(Project);
        var other = RenderTabs(Project, label: "Views of projects");
        var hosted = RenderTabs(Project, p => p.AddUnmatched("id", "project-tabs"));

        string a = first.Find("div.fl-tabs").Id!;
        Assert.Equal(a + "_2", namesake.Find("div.fl-tabs").Id);
        Assert.StartsWith("fl-tabs-views-of-projects_", other.Find("div.fl-tabs").Id, StringComparison.Ordinal);
        Assert.Equal("project-tabs", hosted.Find("div.fl-tabs").Id);
        Assert.Equal("project-tabs__tab-6d656d62657273", hosted.FindAll("a.fl-tabs__tab")[1].Id);
        Assert.Equal("project-tabs__panel-6d656d62657273", hosted.FindAll(".fl-tabs__panel")[1].Id);

        // A new tab ahead of the others leaves their ids alone.
        string members = first.FindAll("a.fl-tabs__tab")[1].Id!;
        first.Render(p => p.Add(t => t.ChildContent, Tabs([new Tab("new", "New") { Content = "new" }, .. Project])));
        Assert.Equal(members, first.FindAll("a.fl-tabs__tab").Single(t => t.TextContent == "Members").Id);
    }

    [Fact]
    public void IconCountAndStatusFollowTheDesign()
    {
        Tab[] tabs =
        [
            new("members", "Members") { Icon = FlIcons.Users, Count = 14, Content = "m" },
            new("access", "Access") { Status = FlTabStatus.Danger, StatusText = "2 problems", Content = "a" },
            new("news", "Integrations") { Status = FlTabStatus.Accent, StatusText = "new", Content = "n" },
            new("seo", "SEO") { Icon = FlIcons.Search, Count = 3, Status = FlTabStatus.Warning, StatusText = "1 problem", Content = "s" },
        ];
        var cut = RenderTabs(tabs);
        var links = cut.FindAll("a.fl-tabs__tab");
        Assert.NotNull(links[0].QuerySelector(":scope > svg.fl-icon[aria-hidden='true']:first-child"));
        Assert.Equal("14", links[0].QuerySelector(":scope > .fl-tabs__count")!.TextContent);
        Assert.Equal(["Members 14", "Access", "Integrations", "SEO 3"], links.Select(l => l.TextContent));
        // A tab with a status is named in full, with no space before the comma: "SEO , 1 problem" was the fault.
        Assert.Equal([null, "Access, 2 problems", "Integrations, new", "SEO 3, 1 problem"], links.Select(l => l.GetAttribute("aria-label")));
        Assert.Equal("fl-tabs__dot fl-tabs__dot--danger", links[1].QuerySelector(".fl-tabs__dot")!.ClassName);
        Assert.Equal("fl-tabs__dot", links[2].QuerySelector(".fl-tabs__dot")!.ClassName);
        Assert.Empty(cut.FindAll(".fl-tabs__tab .fl-visually-hidden"));
        // The dot leads, before the icon and the text.
        IElement seo = links[3];
        Assert.Equal(3, seo.Children.Length);
        Assert.Equal("fl-tabs__dot fl-tabs__dot--warning", seo.Children[0].ClassName);
        Assert.True(seo.Children[1].ClassList.Contains("fl-icon"));
        Assert.Equal("fl-tabs__count", seo.Children[2].ClassName);
    }

    [Fact]
    public void AHostNamesATabWithoutAStatusAndTheStatusNamesOneWithIt()
    {
        var plain = new Dictionary<string, object> { ["aria-label"] = "Overview of the project" };
        var cut = RenderTabs([
            new("overview", "Overview") { Content = "o", Attributes = plain },
            new("access", "Access") { Status = FlTabStatus.Danger, StatusText = "2 problems", Content = "a", Attributes = plain },
        ]);
        Assert.Equal(["Overview of the project", "Access, 2 problems"], cut.FindAll("a.fl-tabs__tab").Select(l => l.GetAttribute("aria-label")));
    }

    [Fact]
    public void TheSeparatorBeforeTheStatusIsALibraryTextThatAHostTranslates()
    {
        _context.Services.AddSingleton<IFlTextProvider>(new Arabic());
        var cut = RenderTabs([new("access", "الوصول") { Status = FlTabStatus.Danger, StatusText = "مشكلتان", Content = "a" }]);
        Assert.Equal("الوصول، مشكلتان", cut.Find("a.fl-tabs__tab").GetAttribute("aria-label"));
    }

    private sealed class Arabic : IFlTextProvider
    {
        public string? GetText(FlText text) => text == FlText.TabStatus ? "، {0}" : null;
    }

    [Fact]
    public void HostAttributesGoToTheRootAndTheTabWithoutTakingWhatTheComponentOwns()
    {
        Tab[] tabs = [new("a", "A")
        {
            Content = "a",
            Attributes = new Dictionary<string, object> { ["class"] = "mine", ["data-force"] = "hover", ["aria-controls"] = "elsewhere", ["role"] = "button", ["aria-selected"] = "true" },
        }];
        var cut = RenderTabs(tabs, p => p.Add(t => t.Contained, true).AddUnmatched("class", "band").AddUnmatched("data-test", "x").AddUnmatched("role", "region"));
        IElement root = cut.Find("div");
        Assert.Equal("fl-tabs fl-tabs--contained band", root.ClassName);
        Assert.Equal("x", root.GetAttribute("data-test"));
        Assert.False(root.HasAttribute("role"));
        IElement tab = cut.Find("a");
        Assert.Equal("fl-tabs__tab mine", tab.ClassName);
        Assert.Equal("hover", tab.GetAttribute("data-force"));
        Assert.EndsWith("__panel-61", tab.GetAttribute("aria-controls"), StringComparison.Ordinal);
        Assert.False(tab.HasAttribute("role") || tab.HasAttribute("aria-selected"));
    }

    [Fact]
    public void AtTheBaseOfTheApplicationTheLinkIsTheQueryAndTheFragment()
    {
        Navigation.NavigateTo("?theme=dark");
        var cut = RenderTabs(Project);
        Assert.StartsWith("?theme=dark#fl-tabs-project_", cut.Find("a").GetAttribute("href"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("name")]
    [InlineData("duplicate")]
    [InlineData("mixed")]
    [InlineData("status")]
    [InlineData("page-with-panel")]
    [InlineData("blank-label")]
    public void ContradictionsAreRefused(string fault)
    {
        Tab[] tabs = fault switch
        {
            "duplicate" => [new("a", "A"), new("a", "B")],
            "mixed" => [new("a", "A") { Href = "a" }, new("b", "B")],
            "status" => [new("a", "A") { Status = FlTabStatus.Warning }],
            "page-with-panel" => [new("a", "A") { Href = "a", Content = "x" }],
            "blank-label" => [new("a", " ")],
            _ => [new("a", "A")],
        };
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlTabs>(p =>
        {
            if (fault != "name")
            {
                p.Add(t => t.Label, "Project");
            }
            p.Add(t => t.ChildContent, Tabs(tabs));
        }));
    }

    [Fact]
    public void ATabOutsideTabsIsRefused() =>
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlTab>(p => p.Add(t => t.Value, "a").Add(t => t.Text, "A")));

    [Fact]
    public void ALabelChangeRedrawsTheTabWithoutRedrawingForever()
    {
        var cut = RenderTabs([new("a", "A") { Content = "a" }, new("b", "B") { Content = "b" }]);
        cut.Render(p => p.Add(t => t.ChildContent, Tabs([new Tab("a", "Renamed") { Content = "a" }, new Tab("b", "B") { Content = "b" }])));
        Assert.Equal(["Renamed", "B"], cut.FindAll("a").Select(a => a.TextContent));
    }

    public void Dispose() => _context.Dispose();
}
