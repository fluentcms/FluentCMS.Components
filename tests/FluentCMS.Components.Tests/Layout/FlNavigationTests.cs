using System.Text.Json;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;

namespace FluentCMS.Components.Tests.Layout;

public sealed class FlNavigationTests : IDisposable
{
    private readonly BunitContext _context = new();

    public FlNavigationTests() => _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
    private NavigationManager Navigation => _context.Services.GetRequiredService<NavigationManager>();

    private static RenderFragment Link(string text, string? href = null, FlNavigationMatch match = FlNavigationMatch.All,
        bool disabled = false, string? count = null, string? badge = null, FlIconDefinition? icon = null,
        bool expanded = false, EventCallback<bool> expandedChanged = default, RenderFragment? children = null,
        string? badgeHiddenText = null) => builder =>
    {
        int seq = 0;
        builder.OpenComponent<FlNavigationLink>(seq++);
        builder.AddComponentParameter(seq++, nameof(FlNavigationLink.Text), text);
        builder.AddComponentParameter(seq++, nameof(FlNavigationLink.Href), href);
        builder.AddComponentParameter(seq++, nameof(FlNavigationLink.Match), match);
        builder.AddComponentParameter(seq++, nameof(FlNavigationLink.Disabled), disabled);
        builder.AddComponentParameter(seq++, nameof(FlNavigationLink.Count), count);
        builder.AddComponentParameter(seq++, nameof(FlNavigationLink.Badge), badge);
        builder.AddComponentParameter(seq++, nameof(FlNavigationLink.BadgeHiddenText), badgeHiddenText);
        builder.AddComponentParameter(seq++, nameof(FlNavigationLink.Icon), icon);
        builder.AddComponentParameter(seq++, nameof(FlNavigationLink.Expanded), expanded);
        builder.AddComponentParameter(seq++, nameof(FlNavigationLink.ExpandedChanged), expandedChanged);
        builder.AddComponentParameter(seq++, nameof(FlNavigationLink.ChildContent), children);
        builder.CloseComponent();
    };

    private static RenderFragment Section(string? title, params RenderFragment[] links) => builder =>
    {
        builder.OpenComponent<FlNavigationSection>(0);
        builder.AddComponentParameter(1, nameof(FlNavigationSection.Title), title);
        builder.AddComponentParameter(2, nameof(FlNavigationSection.ChildContent), Join(links));
        builder.CloseComponent();
    };

    private static RenderFragment Join(params RenderFragment[] parts) => builder =>
    {
        foreach (RenderFragment part in parts)
        {
            builder.AddContent(0, part);
        }
    };

    private IRenderedComponent<FlNavigation> Render(RenderFragment content, bool collapsed = false,
        EventCallback<bool> collapsedChanged = default, Action<ComponentParameterCollectionBuilder<FlNavigation>>? more = null) =>
        _context.Render<FlNavigation>(p =>
        {
            p.Add(n => n.Label, "Main").Add(n => n.Collapsed, collapsed).Add(n => n.CollapsedChanged, collapsedChanged)
                .Add(n => n.ChildContent, content);
            more?.Invoke(p);
        });

    private static string[] Current(IRenderedComponent<FlNavigation> cut) =>
        [.. cut.FindAll("[aria-current]").Select(e => e.TextContent.Trim())];

    // Once a group is live the page toggles the details and the script writes what this state asks for.
    private static bool IsOpen(IElement details) => details.GetAttribute("data-fl-disclosure-open")!.StartsWith("1:", StringComparison.Ordinal);

    private static ChangeEventArgs Toggle(long sequence, bool open) => new() { Value = JsonSerializer.SerializeToElement(new { sequence, open }) };

    private static RenderFragment Plain(string text, string href) => builder =>
    {
        builder.OpenComponent<FlNavigationLink>(0);
        builder.AddComponentParameter(1, nameof(FlNavigationLink.Text), text);
        builder.AddComponentParameter(2, nameof(FlNavigationLink.Href), href);
        builder.CloseComponent();
    };

    [Fact]
    public void ARenderOfTheNavigationLeavesItsLinksAloneAndAMoveOfTheAddressRendersTheTwoItTouches()
    {
        Navigation.NavigateTo("/projects");
        var cut = Render(Section(null, Plain("Projects", "/projects"), Plain("Members", "/members"), Plain("Files", "/files")));
        var links = cut.FindComponents<FlNavigationLink>();
        int[] before = [.. links.Select(link => link.RenderCount)];

        cut.Render(p => p.AddUnmatched("class", "wide"));
        Assert.Equal(before, links.Select(link => link.RenderCount));

        Navigation.NavigateTo("/members");
        cut.WaitForAssertion(() => Assert.Equal(["Members"], Current(cut)));
        Assert.Equal([before[0] + 1, before[1] + 1, before[2]], links.Select(link => link.RenderCount));
    }

    [Fact]
    public void ALinkThatLeavesHandsTheCurrentPageToTheNextBestAndALaterOneCanTakeIt()
    {
        Navigation.NavigateTo("/content/new");
        RenderFragment Content(bool exact, bool late) => Section(null, Join(
            Plain("Content", "/content/"), exact ? Plain("New", "/content/new") : Join(), late ? Plain("Late", "/CONTENT/new/") : Join(),
            Link("Below", "/content", FlNavigationMatch.Prefix)));
        var cut = Render(Content(exact: true, late: false));
        Assert.Equal(["New"], Current(cut));

        cut.Render(p => p.Add(n => n.ChildContent, Content(exact: false, late: false)));
        Assert.Equal(["Below"], Current(cut));

        cut.Render(p => p.Add(n => n.ChildContent, Content(exact: false, late: true)));
        Assert.Equal(["Late"], Current(cut));
    }

    [Fact]
    public async Task AGroupTakesItsStateFromTheElementAndReportsOnlyAChange()
    {
        var reported = new List<bool>();
        var cut = Render(Section(null, Link("Settings", expandedChanged: EventCallback.Factory.Create<bool>(this, reported.Add),
            children: Join(Link("General", "/settings/general")))));
        var details = cut.Find("details");
        Assert.Equal("0:0", details.GetAttribute("data-fl-disclosure-open"));

        // The browser opened the group itself, as for a match of find in page: no click came before it.
        await details.TriggerEventAsync("onfldisclosuretoggle", Toggle(1, true));
        Assert.Equal("1:1", details.GetAttribute("data-fl-disclosure-open"));
        // The element is still open. A component that flipped its state for each report would now close it.
        await details.TriggerEventAsync("onfldisclosuretoggle", Toggle(2, true));
        Assert.Equal("1:2", details.GetAttribute("data-fl-disclosure-open"));
        await details.TriggerEventAsync("onfldisclosuretoggle", Toggle(2, false));
        Assert.Equal("1:2", details.GetAttribute("data-fl-disclosure-open"));
        await details.TriggerEventAsync("onfldisclosuretoggle", Toggle(3, false));
        Assert.Equal("0:3", details.GetAttribute("data-fl-disclosure-open"));

        Assert.Equal([true, false], reported);
        // A render must not write the attribute over a toggle it has not heard of yet.
        Assert.False(details.HasAttribute("open"));
        await Assert.ThrowsAsync<MissingEventHandlerException>(() => cut.Find("summary").ClickAsync());
    }

    [Fact]
    public void CurrentFollowsChangedDestinationsWithoutNewNavigation()
    {
        Navigation.NavigateTo("/projects");
        var cut = Render(Section(null, Link("First", "/projects"), Link("Second", "/docs")));
        Assert.Equal(["First"], Current(cut));
        var before = cut.FindComponents<FlNavigationLink>().Select(c => c.Instance).ToArray();

        cut.Render(p => p.Add(n => n.ChildContent, Section(null, Link("First", "/docs"), Link("Second", "/projects"))));

        Assert.Equal(before, cut.FindComponents<FlNavigationLink>().Select(c => c.Instance).ToArray());
        Assert.Equal(["/docs", "/projects"], cut.FindAll("a").Select(a => a.GetAttribute("href")));
        Assert.Equal(["Second"], Current(cut));
    }

    [Fact]
    public void CurrentFollowsALinkThatIsDisabledOrChangesItsMatchWithoutNewNavigation()
    {
        Navigation.NavigateTo("/content/new");
        RenderFragment Content(bool disabled, FlNavigationMatch match) => Section(null,
            Link("Content", "/content", FlNavigationMatch.Prefix), Link("New", "/content/new", match, disabled));
        var cut = Render(Content(false, FlNavigationMatch.All));
        Assert.Equal(["New"], Current(cut));

        cut.Render(p => p.Add(n => n.ChildContent, Content(true, FlNavigationMatch.All)));
        Assert.Equal(["Content"], Current(cut));

        cut.Render(p => p.Add(n => n.ChildContent, Content(false, FlNavigationMatch.Prefix)));
        Assert.Equal(["New"], Current(cut));
    }

    [Fact]
    public void ANavigationIsANamedNavLandmarkAroundSectionsOfNativeLinks()
    {
        Navigation.NavigateTo("/projects");
        var cut = Render(Section(null, Link("Projects", "/projects", count: "128", badge: "New", icon: FlIcons.Folder)));

        var nav = cut.Find("nav.fl-navigation");
        Assert.Equal("Main", nav.GetAttribute("aria-label"));
        var link = cut.Find("nav > .fl-navigation__body > ul.fl-navigation__list > li > a.fl-navigation__link");
        Assert.Equal("/projects", link.GetAttribute("href"));
        Assert.Equal("page", link.GetAttribute("aria-current"));
        Assert.Equal(["Projects", "New", "128"], link.QuerySelectorAll(".fl-navigation__label, .fl-navigation__badge, .fl-navigation__count").Select(e => e.TextContent));
        Assert.NotNull(link.QuerySelector("svg.fl-icon[aria-hidden='true']"));
        Assert.Empty(cut.FindAll("ul[aria-labelledby], ul[aria-label]"));
    }

    [Fact]
    public void BrandSwitcherBodyAndFooterKeepTheOrderOfTheDesign()
    {
        var cut = Render(Section(null, Link("Home", "/")), more: p => p
            .Add(n => n.BrandHref, "/")
            .Add(n => n.Brand, "<span class=\"fl-navigation__name\">Northwind</span>")
            .Add(n => n.Switcher, "<select aria-label=\"Workspace\"></select>")
            .Add(n => n.Footer, "<button type=\"button\">Collapse</button>"));

        Assert.Equal(["a", "div", "div", "div"], cut.Find("nav").Children.Select(c => c.LocalName));
        Assert.Equal(["fl-navigation__brand", "fl-navigation__switcher", "fl-navigation__body", "fl-navigation__footer"],
            cut.Find("nav").Children.Select(c => c.ClassName));
        Assert.Equal("/", cut.Find("a.fl-navigation__brand").GetAttribute("href"));
    }

    [Fact]
    public void ABrandWithoutAnAddressIsNotALink()
    {
        var cut = Render(Section(null, Link("Home", "/")), more: p => p.Add(n => n.Brand, "Northwind"));

        Assert.Equal("div", cut.Find(".fl-navigation__brand").LocalName);
    }

    [Theory]
    [InlineData("/projects", true)]
    [InlineData("/projects/", true)]
    [InlineData("/PROJECTS", true)]
    [InlineData("/projects?tab=2#top", true)]
    [InlineData("/projects/42", false)]
    [InlineData("/projects-archive", false)]
    [InlineData("/project", false)]
    [InlineData("/", false)]
    public void AnExactLinkIsCurrentOnlyForItsOwnPath(string location, bool current)
    {
        Navigation.NavigateTo(location);
        var cut = Render(Section(null, Link("Projects", "/projects")));

        Assert.Equal(current, cut.Find("a").HasAttribute("aria-current"));
    }

    [Theory]
    [InlineData("/projects", true)]
    [InlineData("/projects/", true)]
    [InlineData("/projects/42", true)]
    [InlineData("/projects/42/edit?x=1", true)]
    [InlineData("/projects-archive", false)]
    [InlineData("/project", false)]
    [InlineData("/members", false)]
    public void APrefixLinkIsCurrentAtItsPathAndBelowItNeverAcrossAPathBoundary(string location, bool current)
    {
        Navigation.NavigateTo(location);
        var cut = Render(Section(null, Link("Projects", "/projects", FlNavigationMatch.Prefix)));

        Assert.Equal(current, cut.Find("a").HasAttribute("aria-current"));
    }

    [Fact]
    public void ALinkToAnotherSiteIsNeverCurrent()
    {
        Navigation.NavigateTo("/projects");
        var cut = Render(Section(null, Link("Docs", "https://example.com/projects")));

        Assert.Empty(cut.FindAll("[aria-current]"));
    }

    [Fact]
    public void ALinkThatIsNeverCurrentDoesNotTakeTheMarkFromALaterLinkWithTheSamePath()
    {
        Navigation.NavigateTo("/media");
        var cut = Render(Join(
            Section("Switch language", Link("English", "/media?locale=en", FlNavigationMatch.None)),
            Section(null, Link("Media", "/media"))));

        Assert.Equal(["Media"], Current(cut));
    }

    [Fact]
    public void ALinkThatIsNeverCurrentIsNotCurrentAtItsOwnPathAlone()
    {
        Navigation.NavigateTo("/media");
        var cut = Render(Section(null, Link("Media", "/media", FlNavigationMatch.None)));

        Assert.Empty(cut.FindAll("[aria-current]"));
    }

    // A short badge often needs words that the eye does not (#265).
    [Fact]
    public void ABadgeShowsItsWordAndHasAHiddenPartThatIsReadAfterIt()
    {
        Navigation.NavigateTo("/");
        var cut = Render(Section(null, Link("Content types", "/types", count: "4", badge: "Global", badgeHiddenText: "shared by all sites")));

        var badge = cut.Find("a.fl-navigation__link > .fl-navigation__badge");
        Assert.Equal("Global", badge.ChildNodes[0].TextContent);
        Assert.Equal(" shared by all sites", badge.QuerySelector(":scope > .fl-visually-hidden")!.TextContent);
        Assert.Equal(["Content types", "Global shared by all sites", "4"],
            cut.Find("a.fl-navigation__link").QuerySelectorAll(".fl-navigation__label, .fl-navigation__badge, .fl-navigation__count").Select(e => e.TextContent));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void ABadgeWithNoHiddenPartHasNoHiddenText(string? hidden)
    {
        Navigation.NavigateTo("/");
        var cut = Render(Section(null, Link("Files", "/files", badge: "New", badgeHiddenText: hidden)));

        Assert.Empty(cut.FindAll(".fl-navigation__badge .fl-visually-hidden"));
        Assert.Equal("New", cut.Find(".fl-navigation__badge").TextContent);
    }

    [Fact]
    public void AHiddenPartOfABadgeNeedsTheBadge()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render(Section(null, Link("Files", "/files", badgeHiddenText: "since your last visit"))));
        Assert.Contains("BadgeHiddenText", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ALinkThatIsNeverCurrentKeepsItsAddressIconCountAndBadge()
    {
        Navigation.NavigateTo("/media");
        var cut = Render(Section(null, Link("English", "/media?locale=en", FlNavigationMatch.None, count: "12", badge: "New", icon: FlIcons.Languages)));

        var link = cut.Find("a.fl-navigation__link");
        Assert.Equal("/media?locale=en", link.GetAttribute("href"));
        Assert.False(link.HasAttribute("aria-current"));
        Assert.False(link.HasAttribute("aria-disabled"));
        Assert.Equal(["English", "New", "12"], link.QuerySelectorAll(".fl-navigation__label, .fl-navigation__badge, .fl-navigation__count").Select(e => e.TextContent));
        Assert.NotNull(link.QuerySelector("svg.fl-icon[aria-hidden='true']"));
    }

    [Fact]
    public void ACurrentLinkThatBecomesNeverCurrentHandsTheMarkToTheNextAndTakesItBack()
    {
        Navigation.NavigateTo("/media");
        RenderFragment Content(FlNavigationMatch match) => Section(null, Link("First", "/media", match), Link("Second", "/media"));
        var cut = Render(Content(FlNavigationMatch.All));
        Assert.Equal(["First"], Current(cut));

        cut.Render(p => p.Add(n => n.ChildContent, Content(FlNavigationMatch.None)));
        Assert.Equal(["Second"], Current(cut));

        cut.Render(p => p.Add(n => n.ChildContent, Content(FlNavigationMatch.All)));
        Assert.Equal(["First"], Current(cut));
    }

    [Fact]
    public void AGroupDoesNotOpenForALinkThatIsNeverCurrent()
    {
        Navigation.NavigateTo("/media");
        var cut = Render(Section(null, Link("Language", children: Join(Link("English", "/media?locale=en", FlNavigationMatch.None)))));

        Assert.False(cut.Find("details").HasAttribute("open"));
        Assert.False(IsOpen(cut.Find("details")));
        Assert.Empty(cut.FindAll("[aria-current]"));
    }

    [Fact]
    public void InARailALinkThatIsNeverCurrentLeavesItsGroupUnmarked()
    {
        Navigation.NavigateTo("/media");
        var cut = Render(Section(null, Link("Language", children: Join(Link("English", "/media", FlNavigationMatch.None)))), collapsed: true);

        Assert.Empty(cut.FindAll("[aria-current]"));
        Assert.Empty(cut.Find("details").QuerySelectorAll("[aria-current]"));
    }

    [Fact]
    public void ALinkThatIsNeverCurrentLeavesWithoutMovingTheMark()
    {
        Navigation.NavigateTo("/media");
        RenderFragment Content(bool never) => Section(null, never ? Link("English", "/media", FlNavigationMatch.None) : Join(), Plain("Media", "/media"));
        var cut = Render(Content(never: true));
        Assert.Equal(["Media"], Current(cut));

        cut.Render(p => p.Add(n => n.ChildContent, Content(never: false)));
        Assert.Equal(["Media"], Current(cut));

        RenderFragment Elsewhere(bool never) => Section(null, never ? Link("English", "/media", FlNavigationMatch.None) : Join(), Plain("Members", "/members"));
        cut.Render(p => p.Add(n => n.ChildContent, Elsewhere(never: true)));
        Assert.Empty(Current(cut));
        var members = cut.FindComponents<FlNavigationLink>()[^1];
        Assert.Equal("Members", members.Instance.Text);
        int renders = members.RenderCount;

        cut.Render(p => p.Add(n => n.ChildContent, Elsewhere(never: false)));
        Assert.Empty(Current(cut));
        Assert.Equal(renders, members.RenderCount);
    }

    [Fact]
    public void ALinkThatIsNeverCurrentAndJoinsLaterDoesNotTakeTheMark()
    {
        Navigation.NavigateTo("/media");
        RenderFragment Content(bool late) => Section(null, late ? Link("English", "/media?locale=en", FlNavigationMatch.None) : Join(), Link("Media", "/media"));
        var cut = Render(Content(late: false));
        Assert.Equal(["Media"], Current(cut));

        cut.Render(p => p.Add(n => n.ChildContent, Content(late: true)));
        Assert.Equal(2, cut.FindAll("a").Count);
        Assert.Equal(["Media"], Current(cut));
    }

    [Fact]
    public void TheCurrentLinkFollowsLaterChangesOfTheAddress()
    {
        Navigation.NavigateTo("/projects");
        var cut = Render(Section(null, Link("Projects", "/projects"), Link("Members", "/members")));
        Assert.Equal(["Projects"], Current(cut));

        Navigation.NavigateTo("/members");
        cut.WaitForAssertion(() => Assert.Equal(["Members"], Current(cut)));

        Navigation.NavigateTo("/elsewhere");
        cut.WaitForAssertion(() => Assert.Empty(Current(cut)));
    }

    [Fact]
    public void WhenTwoLinksMatchOnlyTheMostSpecificOneIsCurrent()
    {
        Navigation.NavigateTo("/content/new/7");
        var cut = Render(Section(null,
            Link("Content", "/content", FlNavigationMatch.Prefix),
            Link("New", "/content/new", FlNavigationMatch.Prefix)));

        Assert.Equal(["New"], Current(cut));
    }

    [Fact]
    public void ADisabledLinkHasNoDestinationAndIsNeverCurrent()
    {
        Navigation.NavigateTo("/reports");
        var cut = Render(Section(null, Link("Reports", "/reports", disabled: true, count: "3")));

        var link = cut.Find("a.fl-navigation__link");
        Assert.False(link.HasAttribute("href"));
        Assert.False(link.HasAttribute("aria-current"));
        Assert.Equal("true", link.GetAttribute("aria-disabled"));
        Assert.Equal("link", link.GetAttribute("role"));
    }

    [Fact]
    public void AGroupIsANativeDisclosureWhoseSummaryNeverClaimsToBeCurrent()
    {
        Navigation.NavigateTo("/settings/roles");
        var cut = Render(Section(null, Link("Settings", icon: FlIcons.Settings, children: Join(
            Link("General", "/settings/general"), Link("Roles", "/settings/roles")))));

        var group = cut.Find("li > details.fl-navigation__group");
        Assert.True(group.HasAttribute("open"));
        var summary = group.QuerySelector(":scope > summary.fl-navigation__link")!;
        Assert.Contains("Settings", summary.TextContent, StringComparison.Ordinal);
        Assert.NotNull(summary.QuerySelector(".fl-navigation__chevron"));
        Assert.Equal(["Roles"], Current(cut));
        Assert.Equal(["General", "Roles"], group.QuerySelectorAll(":scope > ul.fl-navigation__children > li > a").Select(a => a.TextContent.Trim()));
    }

    [Fact]
    public void AGroupThatHoldsNoCurrentLinkIsClosedUnlessTheHostOpensIt()
    {
        Navigation.NavigateTo("/projects");
        var closed = Render(Section(null, Link("Settings", children: Join(Link("General", "/settings/general")))));
        Assert.False(closed.Find("details").HasAttribute("open"));
        Assert.Empty(closed.FindAll("[aria-current]"));

        var open = Render(Section(null, Link("Settings", expanded: true, children: Join(Link("General", "/settings/general")))));
        Assert.True(open.Find("details").HasAttribute("open"));
    }

    [Fact]
    public async Task OpeningAndClosingAGroupFollowsTheSummaryAndReportsTheState()
    {
        var reported = new List<bool>();
        var cut = Render(Section(null, Link("Settings", expandedChanged: EventCallback.Factory.Create<bool>(this, reported.Add),
            children: Join(Link("General", "/settings/general")))));

        await cut.Find("details").TriggerEventAsync("onfldisclosuretoggle", Toggle(1, true));
        Assert.True(IsOpen(cut.Find("details")));
        await cut.Find("details").TriggerEventAsync("onfldisclosuretoggle", Toggle(2, false));
        Assert.False(IsOpen(cut.Find("details")));
        Assert.Equal([true, false], reported);
    }

    [Fact]
    public void AGroupOpensWhenTheAddressMovesIntoIt()
    {
        Navigation.NavigateTo("/projects");
        var cut = Render(Section(null, Link("Projects", "/projects"), Link("Settings", children: Join(Link("General", "/settings/general")))));
        Assert.False(cut.Find("details").HasAttribute("open"));

        Navigation.NavigateTo("/settings/general");
        cut.WaitForAssertion(() =>
        {
            Assert.True(IsOpen(cut.Find("details")));
            Assert.Equal(["General"], Current(cut));
        });
    }

    [Fact]
    public void TheHostCanChangeExpandedAgainAfterTheUserHasToggledTheGroup()
    {
        RenderFragment Content(bool expanded) => Section(null, Link("Settings", expanded: expanded, children: Join(Link("General", "/settings/general"))));
        var cut = Render(Content(false));

        cut.Render(p => p.Add(n => n.ChildContent, Content(true)));
        Assert.True(IsOpen(cut.Find("details")));
        cut.Render(p => p.Add(n => n.ChildContent, Content(false)));
        Assert.False(IsOpen(cut.Find("details")));
    }

    [Fact]
    public async Task OpeningAGroupInTheRailAsksTheHostToExpandAndKeepsTheSameSummary()
    {
        var requests = new List<bool>();
        var callback = EventCallback.Factory.Create<bool>(this, requests.Add);
        var cut = Render(Section(null, Link("Settings", icon: FlIcons.Settings, children: Join(Link("General", "/settings/general")))),
            collapsed: true, collapsedChanged: callback);
        var summary = cut.Find("summary");
        Assert.Contains("fl-navigation--collapsed", cut.Find("nav").ClassList);
        Assert.Equal("Settings", summary.GetAttribute("title"));

        await summary.ClickAsync();

        Assert.Equal([false], requests);
        // A live rail draws the panel the click opened, and the sidebar draws what the user has open.
        Assert.True(IsOpen(cut.Find("details")));

        cut.Render(p => p.Add(n => n.Collapsed, false));
        Assert.DoesNotContain("fl-navigation--collapsed", cut.Find("nav").ClassList);
        Assert.False(cut.Find("summary").HasAttribute("title"));
        Assert.True(IsOpen(cut.Find("details")));
    }

    [Fact]
    public void AGroupOverTheCurrentLinkStaysClosedInTheRailAndOpensWhenTheSidebarExpands()
    {
        Navigation.NavigateTo("/settings/roles");
        var cut = Render(Section(null, Link("Settings", children: Join(Link("Roles", "/settings/roles")))), collapsed: true);

        Assert.False(cut.Find("details").HasAttribute("open"));
        Assert.False(IsOpen(cut.Find("details")));
        Assert.Equal(["Roles"], Current(cut));

        cut.Render(p => p.Add(n => n.Collapsed, false));
        Assert.True(IsOpen(cut.Find("details")));
        Assert.Equal(["Roles"], Current(cut));
    }

    [Fact]
    public async Task ARailWithNoHostCallbackExpandsItselfAndCollapsesAgainWhenTheHostChangesTheState()
    {
        var cut = Render(Section(null, Link("Settings", children: Join(Link("General", "/settings/general")))), collapsed: true);

        await cut.Find("summary").ClickAsync();
        Assert.DoesNotContain("fl-navigation--collapsed", cut.Find("nav").ClassList);
        Assert.True(IsOpen(cut.Find("details")));
        Assert.False(cut.Find("summary").HasAttribute("title"));

        // A render with another class keeps what the user did.
        cut.Render(p => p.AddUnmatched("class", "wide"));
        Assert.DoesNotContain("fl-navigation--collapsed", cut.Find("nav").ClassList);

        cut.Render(p => p.Add(n => n.Collapsed, false));
        cut.Render(p => p.Add(n => n.Collapsed, true));
        Assert.Contains("fl-navigation--collapsed", cut.Find("nav").ClassList);
    }

    [Fact]
    public async Task ARailWithAHostCallbackLeavesItsStateToTheHost()
    {
        var requests = new List<bool>();
        var cut = Render(Section(null, Link("Settings", children: Join(Link("General", "/settings/general")))), collapsed: true,
            collapsedChanged: EventCallback.Factory.Create<bool>(this, requests.Add));

        await cut.Find("summary").ClickAsync();

        Assert.Equal([false], requests);
        Assert.Contains("fl-navigation--collapsed", cut.Find("nav").ClassList);
        Assert.Empty(cut.FindAll("[data-fl-bound]"));
    }

    [Fact]
    public async Task AGroupThatWasOpenBeforeTheRailIsDrawnClosedThereOpensWithOneActivationAndKeepsItsStateForTheSidebar()
    {
        var requests = new List<bool>();
        var cut = Render(Section(null, Link("Settings", expanded: true, children: Join(Link("General", "/settings/general")))),
            collapsedChanged: EventCallback.Factory.Create<bool>(this, requests.Add));
        Assert.True(cut.Find("details").HasAttribute("open"));

        cut.Render(p => p.Add(n => n.Collapsed, true));
        Assert.False(IsOpen(cut.Find("details")));
        cut.Render(p => p.Add(n => n.Collapsed, false));
        Assert.True(IsOpen(cut.Find("details")));

        cut.Render(p => p.Add(n => n.Collapsed, true));
        await cut.Find("summary").ClickAsync();
        Assert.Equal([false], requests);
        cut.Render(p => p.Add(n => n.Collapsed, false));
        Assert.True(IsOpen(cut.Find("details")));
    }

    [Fact]
    public async Task ADisabledLinkDropsTheTabindexAndActionsOfTheHostButKeepsItsOtherAttributes()
    {
        int clicks = 0;
        RenderFragment Host(bool disabled) => builder =>
        {
            builder.OpenComponent<FlNavigationLink>(0);
            builder.AddComponentParameter(1, nameof(FlNavigationLink.Text), "Reports");
            builder.AddComponentParameter(2, nameof(FlNavigationLink.Href), "/reports");
            builder.AddComponentParameter(3, nameof(FlNavigationLink.Disabled), disabled);
            builder.AddAttribute(4, "tabindex", "0");
            builder.AddAttribute(5, "onclick", EventCallback.Factory.Create<Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this, () => clicks++));
            builder.AddAttribute(6, "data-x", "1");
            builder.AddAttribute(7, "contenteditable", "true");
            builder.CloseComponent();
        };
        var cut = Render(Section(null, Host(false)));
        await cut.Find("a").ClickAsync();
        Assert.Equal(1, clicks);
        Assert.Equal("0", cut.Find("a").GetAttribute("tabindex"));

        cut.Render(p => p.Add(n => n.ChildContent, Section(null, Host(true))));

        var link = cut.Find("a");
        Assert.False(link.HasAttribute("tabindex"));
        Assert.False(link.HasAttribute("href"));
        Assert.False(link.HasAttribute("contenteditable"));
        Assert.Equal("1", link.GetAttribute("data-x"));
        Assert.Equal("true", link.GetAttribute("aria-disabled"));
        await Assert.ThrowsAsync<Bunit.MissingEventHandlerException>(() => link.ClickAsync());
        Assert.Equal(1, clicks);
    }
    [Fact]
    public async Task ClosingThePanelOfARailThatTheHostRefusedAsksNothingAndReportsTheClose()
    {
        var requests = new List<bool>();
        var reports = new List<bool>();
        var cut = Render(Section(null, Link("Settings", expandedChanged: EventCallback.Factory.Create<bool>(this, reports.Add),
            children: Join(Link("General", "/settings/general")))), collapsed: true,
            collapsedChanged: EventCallback.Factory.Create<bool>(this, requests.Add));

        await cut.Find("summary").ClickAsync();
        Assert.Equal([false], requests);
        Assert.Equal([true], reports);

        await cut.Find("summary").ClickAsync();
        Assert.Equal([false], requests);
        Assert.Equal([true, false], reports);

        await cut.Find("summary").ClickAsync();
        Assert.Equal([false, false], requests);
        Assert.Contains("fl-navigation--collapsed", cut.Find("nav").ClassList);
    }

    [Fact]
    public void OnlyALiveRailHoldsTheClickBackFromTheBrowser()
    {
        Navigation.NavigateTo("/x");
        RenderFragment Content() => Section(null, Link("Settings", children: Join(Link("General", "/settings/general"))));

        // Prerendered or static markup is the markup of the first interactive render, and the browser keeps the toggle.
        _context.Renderer.SetRendererInfo(new RendererInfo("Static", false));
        Assert.DoesNotContain("preventdefault", Render(Content(), collapsed: true).Markup, StringComparison.OrdinalIgnoreCase);

        _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        Assert.Contains("preventdefault", Render(Content(), collapsed: true).Markup, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("preventdefault", Render(Content()).Markup, StringComparison.OrdinalIgnoreCase);
    }
    [Fact]
    public async Task AnExpandedNavigationNeverAsksTheHostToExpand()
    {
        var requests = new List<bool>();
        var cut = Render(Section(null, Link("Settings", children: Join(Link("General", "/settings/general")))),
            collapsedChanged: EventCallback.Factory.Create<bool>(this, requests.Add));

        await cut.Find("details").TriggerEventAsync("onfldisclosuretoggle", Toggle(1, true));

        Assert.True(IsOpen(cut.Find("details")));
        Assert.Empty(requests);
    }

    [Fact]
    public void ARailKeepsEveryTextInThePageAndNamesEachLinkWithATitle()
    {
        Navigation.NavigateTo("/projects");
        var cut = Render(Section("Workspace", Link("Projects", "/projects", icon: FlIcons.Folder, count: "128")), collapsed: true);

        var link = cut.Find("a.fl-navigation__link");
        Assert.Equal("Projects", link.GetAttribute("title"));
        Assert.Equal("Projects", link.QuerySelector(".fl-navigation__label")!.TextContent);
        Assert.Equal("128", link.QuerySelector(".fl-navigation__count")!.TextContent);
        Assert.Equal("page", link.GetAttribute("aria-current"));
    }

    [Fact]
    public void AGroupHoldsEachCurrentLinkOnceWhenTheyAreNestedAndOutside()
    {
        Navigation.NavigateTo("/settings");
        var cut = Render(Section(null,
            Link("Home", "/", FlNavigationMatch.Prefix),
            Link("Settings", children: Join(Link("Overview", "/settings", FlNavigationMatch.Prefix)))));

        Assert.Equal(["Overview"], Current(cut));
        Assert.True(cut.Find("details").HasAttribute("open"));
    }

    [Fact]
    public void ASectionIsNamedByItsHeadingWhenTheHostGivesAnIdAndByALabelWhenNot()
    {
        var named = Render(Section("Workspace", Link("Projects", "/projects")));
        var ul = named.Find("ul.fl-navigation__list");
        Assert.Equal("Workspace", ul.GetAttribute("aria-label"));
        Assert.Equal("Workspace", named.Find(".fl-navigation__heading").TextContent);
        Assert.False(named.Find(".fl-navigation__heading").HasAttribute("id"));

   }

    [Fact]
    public void AnIdentifiedSectionTakesItsNameFromItsHeading()
    {
        var cut = Render(builder =>
        {
            builder.OpenComponent<FlNavigationSection>(0);
            builder.AddComponentParameter(1, nameof(FlNavigationSection.Title), "Manage");
            builder.AddAttribute(2, "id", "nav-manage");
            builder.AddAttribute(3, "class", "extra");
            builder.AddComponentParameter(4, nameof(FlNavigationSection.ChildContent), Link("Roles", "/roles"));
            builder.CloseComponent();
        });

        var ul = cut.Find("ul.fl-navigation__list");
        Assert.Equal("nav-manage", ul.Id);
        Assert.Equal("nav-manage-heading", ul.GetAttribute("aria-labelledby"));
        Assert.False(ul.HasAttribute("aria-label"));
        Assert.Equal("nav-manage-heading", cut.Find(".fl-navigation__heading").Id);
        Assert.Equal("fl-navigation__list extra", ul.ClassName);
    }

    [Fact]
    public void HostAttributesAndClassesLandOnTheNavButTheNavKeepsItsOwnName()
    {
        var cut = Render(Section(null, Link("Home", "/")), more: p => p
            .AddUnmatched("CLASS", "wide").AddUnmatched("data-x", "1").AddUnmatched("aria-label", "Other").AddUnmatched("aria-labelledby", "x"));

        var nav = cut.Find("nav[data-x='1']");
        Assert.Equal("fl-navigation wide", nav.ClassName);
        Assert.Equal("Main", nav.GetAttribute("aria-label"));
        Assert.False(nav.HasAttribute("aria-labelledby"));
    }

    [Fact]
    public void ALongLabelStaysInsideItsLabelPartForTheStylesheetToTruncate()
    {
        const string Long = "Konfigurationseinstellungen fÃ¼r Ã¼bersetzte Inhalte und VerÃ¶ffentlichungsablÃ¤ufe";
        var cut = Render(Section(null, Link(Long, "/long", badge: "Neu", count: "1.204")));

        Assert.Equal(Long, cut.Find("a > .fl-navigation__label").TextContent);
    }

    [Fact]
    public void LinkAttributesAndClassesLandOnTheAnchorWithoutOverridingTheDestination()
    {
        var cut = Render(builder =>
        {
            builder.OpenComponent<FlNavigationLink>(0);
            builder.AddComponentParameter(1, nameof(FlNavigationLink.Text), "Projects");
            builder.AddComponentParameter(2, nameof(FlNavigationLink.Href), "/projects");
            builder.AddAttribute(4, "aria-current", "false");
            builder.AddAttribute(5, "class", "extra");
            builder.AddAttribute(6, "data-x", "1");
            builder.CloseComponent();
        });

        var link = cut.Find("a[data-x='1']");
        Assert.Equal("/projects", link.GetAttribute("href"));
        Assert.Equal("fl-navigation__link extra", link.ClassName);
        Assert.False(link.HasAttribute("aria-current"));
    }

    [Fact]
    public void AGroupOutsideTheRailKeepsItsNameAndChevronAsPartsOfTheSummary()
    {
        var cut = Render(Section(null, Link("Settings", icon: FlIcons.Settings, count: "3", children: Join(Link("General", "/g")))));

        Assert.Equal(["Settings", "3"], cut.Find("summary").QuerySelectorAll(".fl-navigation__label, .fl-navigation__count").Select(e => e.TextContent));
        Assert.Equal(2, cut.Find("summary").QuerySelectorAll("svg.fl-icon").Length);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public void ANavigationNeedsALabel(string? label)
    {
        var error = Assert.Throws<InvalidOperationException>(() => _context.Render<FlNavigation>(p => p.Add(n => n.Label, label)));
        Assert.Contains("Label", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ABlankSectionTitleIsRejected()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render(Section("  ", Link("Home", "/"))));
        Assert.Contains("Title", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ALinkNeedsText()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render(Section(null, Link(" ", "/x"))));
        Assert.Contains("Text", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ALinkNeedsADestinationUnlessItIsDisabledOrAGroup()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render(Section(null, Link("Projects"))));
        Assert.Contains("Href", error.Message, StringComparison.Ordinal);
        Assert.NotNull(Render(Section(null, Link("Projects", disabled: true))).Find("a.fl-navigation__link"));
    }

    [Fact]
    public void AGroupCannotAlsoBeALinkOrBeDisabledOrNest()
    {
        Assert.Contains("Href", Assert.Throws<InvalidOperationException>(() =>
            Render(Section(null, Link("Settings", "/settings", children: Join(Link("General", "/g")))))).Message, StringComparison.Ordinal);
        Assert.Contains("Disabled", Assert.Throws<InvalidOperationException>(() =>
            Render(Section(null, Link("Settings", disabled: true, children: Join(Link("General", "/g")))))).Message, StringComparison.Ordinal);
        Assert.Contains("nest", Assert.Throws<InvalidOperationException>(() =>
            Render(Section(null, Link("Settings", children: Join(Link("More", children: Join(Link("Deep", "/d")))))))).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void LinksAndSectionsNeedANavigationAround()
    {
        Assert.Contains("FlNavigation", Assert.Throws<InvalidOperationException>(() =>
            _context.Render<FlNavigationLink>(p => p.Add(l => l.Text, "x").Add(l => l.Href, "/x"))).Message, StringComparison.Ordinal);
        Assert.Contains("FlNavigation", Assert.Throws<InvalidOperationException>(() =>
            _context.Render<FlNavigationSection>(p => p.AddChildContent("x"))).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheNavigationStopsListeningToTheAddressWhenItIsDisposed()
    {
        var cut = Render(Section(null, Link("Projects", "/projects")));
        cut.Dispose();

        Navigation.NavigateTo("/projects");
    }

    public void Dispose() => _context.Dispose();
}
