using Bunit;
using Microsoft.Extensions.DependencyInjection;

namespace FluentCMS.Components.Tests.Navigation;

public sealed class FlBreadcrumbTests : IDisposable
{
    private readonly BunitContext _context = new();

    private static FlBreadcrumbItem[] Trail(int levels) =>
    [
        .. Enumerable.Range(1, levels - 1).Select(n => new FlBreadcrumbItem($"Level {n}", $"/level-{n}")),
        new FlBreadcrumbItem("Current page"),
    ];

    [Fact]
    public void RendersANamedNavigationWithAnOrderedListOfRealLinksAndOneCurrentNonLink()
    {
        var cut = _context.Render<FlBreadcrumb>(p => p.Add(b => b.Items, Trail(3)));

        var nav = cut.Find("nav.fl-breadcrumb");
        Assert.Equal("Breadcrumb", nav.GetAttribute("aria-label"));
        Assert.False(nav.HasAttribute("data-fl-breadcrumb"));
        var items = cut.FindAll("nav > ol.fl-breadcrumb__list > li.fl-breadcrumb__item");
        Assert.Equal(3, items.Count);
        Assert.Equal(["/level-1", "/level-2"], cut.FindAll("a.fl-breadcrumb__link").Select(a => a.GetAttribute("href")));
        Assert.Equal(["Level 1", "Level 2"], cut.FindAll("a.fl-breadcrumb__link").Select(a => a.TextContent));
        var current = cut.Find("span.fl-breadcrumb__current");
        Assert.Equal("page", current.GetAttribute("aria-current"));
        Assert.Equal("Current page", current.TextContent);
        Assert.Single(cut.FindAll("[aria-current]"));
        Assert.Same(items[^1], current.ParentElement);
        Assert.Empty(cut.FindAll("a[aria-current]"));
    }

    [Fact]
    public void SeparatorsAreDirectionalIconsHiddenFromAssistiveTechnologyBeforeEveryLevelButTheFirst()
    {
        var cut = _context.Render<FlBreadcrumb>(p => p.Add(b => b.Items, Trail(3)));

        var items = cut.FindAll("li.fl-breadcrumb__item");
        Assert.Empty(items[0].QuerySelectorAll(".fl-breadcrumb__separator"));
        foreach (var item in items.Skip(1))
        {
            var separator = Assert.Single(item.QuerySelectorAll("svg.fl-breadcrumb__separator"));
            Assert.Equal("true", separator.GetAttribute("aria-hidden"));
            Assert.Contains("fl-icon--directional", separator.ClassName);
            Assert.Same(item.FirstElementChild, separator);
        }
    }

    [Fact]
    public void AOneLevelTrailIsJustTheCurrentPage()
    {
        var cut = _context.Render<FlBreadcrumb>(p => p.Add(b => b.Items, [new FlBreadcrumbItem("Dashboard")]));

        Assert.Single(cut.FindAll("li"));
        Assert.Empty(cut.FindAll("a, svg, button"));
        Assert.Equal("page", cut.Find("li > span.fl-breadcrumb__current").GetAttribute("aria-current"));
    }

    [Fact]
    public void TheLastLevelIsNeverALinkEvenWhenItHasAnAddress()
    {
        var cut = _context.Render<FlBreadcrumb>(p => p.Add(b => b.Items,
            [new FlBreadcrumbItem("Projects", "/projects"), new FlBreadcrumbItem("Report", "/projects/report")]));

        Assert.Equal(["/projects"], cut.FindAll("a").Select(a => a.GetAttribute("href")));
        Assert.Equal("Report", cut.Find("[aria-current='page']").TextContent);
        Assert.Equal("SPAN", cut.Find("[aria-current='page']").TagName);
    }

    [Fact]
    public void DuplicateVisibleLabelsKeepTheirOwnDestinationsAndOrder()
    {
        var cut = _context.Render<FlBreadcrumb>(p => p.Add(b => b.Items,
        [
            new FlBreadcrumbItem("Settings", "/site/settings"),
            new FlBreadcrumbItem("Settings", "/site/settings/legacy"),
            new FlBreadcrumbItem("Settings"),
        ]));

        var links = cut.FindAll("a.fl-breadcrumb__link");
        Assert.Equal(["/site/settings", "/site/settings/legacy"], links.Select(a => a.GetAttribute("href")));
        Assert.Equal(["Settings", "Settings"], links.Select(a => a.TextContent));
        Assert.Equal("Settings", cut.Find(".fl-breadcrumb__current").TextContent);
    }

    [Fact]
    public void TruncatedTextKeepsItsFullNameInATooltip()
    {
        var cut = _context.Render<FlBreadcrumb>(p => p.Add(b => b.Items, [new FlBreadcrumbItem("Projects and programmes", "/p"), new FlBreadcrumbItem("Quarterly report for the board")]));

        Assert.Equal("Projects and programmes", cut.Find("a").GetAttribute("title"));
        Assert.Equal("Quarterly report for the board", cut.Find(".fl-breadcrumb__current").GetAttribute("title"));
    }

    [Fact]
    public void AnIconLevelIsNamedByItsTextAndDrawsOnlyTheIcon()
    {
        var cut = _context.Render<FlBreadcrumb>(p => p.Add(b => b.Items,
            [new FlBreadcrumbItem("Home", "/") { Icon = FlIcons.House }, new FlBreadcrumbItem("Settings")]));

        var link = cut.Find("a.fl-breadcrumb__link");
        Assert.Equal("Home", link.GetAttribute("aria-label"));
        Assert.Equal("", link.TextContent);
        Assert.Equal("true", Assert.Single(link.QuerySelectorAll("svg.fl-icon")).GetAttribute("aria-hidden"));
        Assert.False(link.HasAttribute("title"));
    }

    [Fact]
    public void AllLevelsAreRenderedLinkedAndVisibleWhenTheTrailIsShortEnough()
    {
        var cut = _context.Render<FlBreadcrumb>(p => p.Add(b => b.Items, Trail(5)).Add(b => b.MaxItems, 5));

        Assert.False(cut.Find("nav").HasAttribute("data-fl-breadcrumb"));
        Assert.Empty(cut.FindAll("button, [hidden], [data-fl-overflow], [data-fl-more]"));
        Assert.Equal(4, cut.FindAll("a.fl-breadcrumb__link").Count);
    }

    [Fact]
    public void ALongTrailRendersEveryAncestorAsALinkWithTheMiddleMarkedForTheScript()
    {
        var cut = _context.Render<FlBreadcrumb>(p => p.Add(b => b.Items, Trail(6)).Add(b => b.MaxItems, 3));

        var nav = cut.Find("nav");
        Assert.Equal("", nav.GetAttribute("data-fl-breadcrumb"));
        Assert.Equal(["/level-1", "/level-2", "/level-3", "/level-4", "/level-5"], cut.FindAll("a.fl-breadcrumb__link").Select(a => a.GetAttribute("href")));
        var items = cut.FindAll("li.fl-breadcrumb__item:not([data-fl-more])");
        Assert.Equal([false, true, true, true, false, false], items.Select(i => i.HasAttribute("data-fl-overflow")));
        Assert.Empty(cut.FindAll("[hidden]"));
        Assert.Empty(cut.FindAll("[id]"));
    }

    [Fact]
    public void TheButtonForTheLeftOutLevelsSitsAfterTheRootAndSaysHowManyThereAre()
    {
        var cut = _context.Render<FlBreadcrumb>(p => p.Add(b => b.Items, Trail(6)).Add(b => b.MaxItems, 3));

        var all = cut.FindAll("ol > li");
        Assert.Equal(7, all.Count);
        var more = all[1];
        Assert.True(more.HasAttribute("data-fl-more"));
        var button = Assert.Single(more.QuerySelectorAll("button.fl-breadcrumb__more"));
        Assert.Equal("button", button.GetAttribute("type"));
        Assert.Equal("Show 3 more levels", button.GetAttribute("aria-label"));
        Assert.Equal("false", button.GetAttribute("aria-expanded"));
        Assert.Equal("true", Assert.Single(more.QuerySelectorAll("svg.fl-breadcrumb__separator")).GetAttribute("aria-hidden"));
        Assert.Single(cut.FindAll("button"));
        Assert.Equal(["Level 1", "Level 5", "Current page"], all.Where(i => !i.HasAttribute("data-fl-overflow") && !i.HasAttribute("data-fl-more")).Select(i => i.TextContent.Trim()));
    }

    [Fact]
    public void OneLeftOutLevelUsesTheSingularText()
    {
        var cut = _context.Render<FlBreadcrumb>(p => p.Add(b => b.Items, Trail(4)).Add(b => b.MaxItems, 3));

        Assert.Equal("Show 1 more level", cut.Find("button").GetAttribute("aria-label"));
        Assert.Single(cut.FindAll("[data-fl-overflow]"));
    }

    [Fact]
    public void LabelsComeFromTheHostTextProviderAndFallBackToEnglish()
    {
        _context.Services.AddSingleton<IFlTextProvider>(new FrenchTexts());
        var cut = _context.Render<FlBreadcrumb>(p => p.Add(b => b.Items, Trail(6)).Add(b => b.MaxItems, 3));

        Assert.Equal("Fil d'Ariane", cut.Find("nav").GetAttribute("aria-label"));
        Assert.Equal("Afficher 3 niveaux de plus", cut.Find("button").GetAttribute("aria-label"));

        var single = _context.Render<FlBreadcrumb>(p => p.Add(b => b.Items, Trail(4)).Add(b => b.MaxItems, 3));
        Assert.Equal("Show 1 more level", single.Find("button").GetAttribute("aria-label"));
    }

    [Fact]
    public void TheHostNamesEachNavigationWhenThereAreSeveral()
    {
        var cut = _context.Render<FlBreadcrumb>(p => p.Add(b => b.Items, Trail(2)).Add(b => b.Label, "Section path")
            .AddUnmatched("aria-label", "Ignored").AddUnmatched("aria-labelledby", "elsewhere"));

        Assert.Equal("Section path", cut.Find("nav").GetAttribute("aria-label"));
        Assert.False(cut.Find("nav").HasAttribute("aria-labelledby"));
    }

    [Fact]
    public void HostAttributesAndClassesGoOnTheNavigationWithoutReplacingTheOwnedOnes()
    {
        var host = new Dictionary<string, object>
        {
            ["CLASS"] = "docs-medium",
            ["id"] = "trail",
            ["data-fl-breadcrumb"] = "expanded",
            ["data-extra"] = "1",
        };
        var cut = _context.Render<FlBreadcrumb>(p => p.Add(b => b.Items, Trail(2)).Add(b => b.AdditionalAttributes, host));

        var nav = cut.Find("nav");
        Assert.Equal("fl-breadcrumb docs-medium", nav.GetAttribute("class"));
        Assert.Equal("trail", nav.Id);
        Assert.Equal("1", nav.GetAttribute("data-extra"));
        Assert.False(nav.HasAttribute("data-fl-breadcrumb"));
    }

    [Fact]
    public void RerenderingWithNewItemsReplacesTheTrailInOrder()
    {
        var cut = _context.Render<FlBreadcrumb>(p => p.Add(b => b.Items, Trail(3)));
        cut.Render(p => p.Add(b => b.Items, [new FlBreadcrumbItem("Root", "/r"), new FlBreadcrumbItem("Child", "/r/c"), new FlBreadcrumbItem("Leaf")]).Add(b => b.MaxItems, 3));

        Assert.Equal(["/r", "/r/c"], cut.FindAll("a").Select(a => a.GetAttribute("href")));
        Assert.Equal("Leaf", cut.Find("[aria-current]").TextContent);
        Assert.False(cut.Find("nav").HasAttribute("data-fl-breadcrumb"));
    }

    [Fact]
    public void TheMarkupDoesNotDependOnWhoRendersIt()
    {
        string first = _context.Render<FlBreadcrumb>(p => p.Add(b => b.Items, Trail(6)).Add(b => b.MaxItems, 3)).Markup;
        string second = _context.Render<FlBreadcrumb>(p => p.Add(b => b.Items, Trail(6)).Add(b => b.MaxItems, 3)).Markup;

        Assert.Equal(first, second);
        Assert.DoesNotContain(" id=", first);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(-4)]
    public void MaxItemsBelowThreeIsRejectedBecauseTheRootTheParentAndTheCurrentPageStay(int max)
    {
        var error = Assert.Throws<InvalidOperationException>(() => _context.Render<FlBreadcrumb>(p => p.Add(b => b.Items, Trail(6)).Add(b => b.MaxItems, max)));

        Assert.Contains("MaxItems", error.Message);
    }

    [Fact]
    public void AnEmptyTrailIsRejected()
    {
        var error = Assert.Throws<InvalidOperationException>(() => _context.Render<FlBreadcrumb>(p => p.Add(b => b.Items, [])));

        Assert.Contains("Items", error.Message);
    }

    // Record 0018: a level that shows text is cut at the end of its own text, in WebKit too. An icon has no text.
    [Fact]
    public void ALevelOfTextTakesTheDirectionOfItsText()
    {
        var cut = _context.Render<FlBreadcrumb>(p => p.Add(b => b.Items,
        [
            new FlBreadcrumbItem("Home", "/") { Icon = FlIcons.House },
            new FlBreadcrumbItem("Content", "/content"),
            new FlBreadcrumbItem("Archive"),
            new FlBreadcrumbItem("Settings") { Icon = FlIcons.Settings },
            new FlBreadcrumbItem("Report"),
        ]));

        Assert.Equal(["Content", "Archive", "Report"], cut.FindAll("[dir=auto]").Select(level => level.TextContent));
        Assert.Equal(3, cut.FindAll(":is(.fl-breadcrumb__link, .fl-breadcrumb__text, .fl-breadcrumb__current)[dir=auto]").Count);
    }

    [Fact]
    public void AnAncestorWithoutAnAddressIsTextAndNotALink()
    {
        var cut = _context.Render<FlBreadcrumb>(p => p.Add(b => b.Items,
            [new FlBreadcrumbItem("Home", "/"), new FlBreadcrumbItem("Content", " "), new FlBreadcrumbItem("Settings") { Icon = FlIcons.Settings }, new FlBreadcrumbItem("Report")]));

        Assert.Equal(["Home"], cut.FindAll("a").Select(a => a.TextContent));
        var levels = cut.FindAll("li > span.fl-breadcrumb__text");
        Assert.Equal(2, levels.Count);
        Assert.Equal("Content", levels[0].TextContent);
        Assert.Equal("Content", levels[0].GetAttribute("title"));
        Assert.False(levels[0].HasAttribute("tabindex"));
        // An icon level without an address is named by its text on the icon, since there is no link to carry the name.
        var icon = levels[1].QuerySelector("svg.fl-icon")!;
        Assert.Equal("img", icon.GetAttribute("role"));
        Assert.Equal("Settings", icon.GetAttribute("aria-label"));
    }

    [Fact]
    public void ALevelWithoutTextIsRejected()
    {
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlBreadcrumb>(p => p.Add(b => b.Items,
            [new FlBreadcrumbItem(" ", "/files"), new FlBreadcrumbItem("Report")])));
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlBreadcrumb>(p => p.Add(b => b.Items,
            [new FlBreadcrumbItem("Files", "/files"), new FlBreadcrumbItem("")])));
    }

    [Fact]
    public void TheCurrentPageNeedsVisibleTextSoItCannotBeIconOnly()
    {
        var error = Assert.Throws<InvalidOperationException>(() => _context.Render<FlBreadcrumb>(p => p.Add(b => b.Items,
            [new FlBreadcrumbItem("Files", "/files"), new FlBreadcrumbItem("Report") { Icon = FlIcons.House }])));

        Assert.Contains("Icon", error.Message);
    }

    [Fact]
    public void TheSameInstanceMovesFromShortThroughOverflowAndBackWithNothingStale()
    {
        var cut = _context.Render<FlBreadcrumb>(p => p.Add(b => b.Items, Trail(3)).Add(b => b.MaxItems, 3));
        Assert.Empty(cut.FindAll("button, [data-fl-overflow], [data-fl-more]"));
        Assert.False(cut.Find("nav").HasAttribute("data-fl-breadcrumb"));

        cut.Render(p => p.Add(b => b.Items, Trail(6)).Add(b => b.MaxItems, 3));
        Assert.Equal("", cut.Find("nav").GetAttribute("data-fl-breadcrumb"));
        Assert.Equal(["/level-1", "/level-2", "/level-3", "/level-4", "/level-5"], cut.FindAll("a").Select(a => a.GetAttribute("href")));
        Assert.Equal("Show 3 more levels", Assert.Single(cut.FindAll("button")).GetAttribute("aria-label"));
        Assert.Equal("false", cut.Find("button").GetAttribute("aria-expanded"));
        Assert.Equal(3, cut.FindAll("[data-fl-overflow]").Count);
        Assert.Equal("Current page", cut.Find("[aria-current=page]").TextContent);

        cut.Render(p => p.Add(b => b.Items, Trail(5)).Add(b => b.MaxItems, 3));
        Assert.Equal("Show 2 more levels", cut.Find("button").GetAttribute("aria-label"));
        Assert.Equal(2, cut.FindAll("[data-fl-overflow]").Count);
        Assert.Equal(["/level-1", "/level-2", "/level-3", "/level-4"], cut.FindAll("a").Select(a => a.GetAttribute("href")));

        cut.Render(p => p.Add(b => b.Items, Trail(5)).Add(b => b.MaxItems, 5));
        Assert.Empty(cut.FindAll("button, [data-fl-overflow], [data-fl-more], [hidden]"));
        Assert.False(cut.Find("nav").HasAttribute("data-fl-breadcrumb"));
        Assert.Equal(["/level-1", "/level-2", "/level-3", "/level-4"], cut.FindAll("a").Select(a => a.GetAttribute("href")));
        Assert.Single(cut.FindAll("[aria-current]"));

        cut.Render(p => p.Add(b => b.Items, Trail(1)));
        Assert.Empty(cut.FindAll("a, button, svg"));
        Assert.Equal("Current page", cut.Find("[aria-current=page]").TextContent);

        cut.Render(p => p.Add(b => b.Items, Trail(6)).Add(b => b.MaxItems, 4));
        Assert.Equal("Show 2 more levels", cut.Find("button").GetAttribute("aria-label"));
        Assert.Equal([false, true, true, false, false, false], cut.FindAll("li:not([data-fl-more])").Select(i => i.HasAttribute("data-fl-overflow")));
    }
    public void Dispose() => _context.Dispose();

    private sealed class FrenchTexts : IFlTextProvider
    {
        public string? GetText(FlText text) => text switch
        {
            FlText.BreadcrumbNavigation => "Fil d'Ariane",
            FlText.BreadcrumbShowMoreLevels => "Afficher {0} niveaux de plus",
            _ => null,
        };
    }
}
