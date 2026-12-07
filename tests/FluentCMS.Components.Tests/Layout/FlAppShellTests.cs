using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace FluentCMS.Components.Tests.Layout;

public sealed class FlAppShellTests : IDisposable
{
    private readonly BunitContext _context = new();
    private NavigationManager Location => _context.Services.GetRequiredService<NavigationManager>();

    // The drawer of the shell asks whether the page is interactive. A test adds its services before the first render.
    private BunitContext Ready
    {
        get
        {
            _context.Renderer.SetRendererInfo(new RendererInfo("Static", false));
            return _context;
        }
    }

    private IRenderedComponent<FlAppShell> Render(Action<ComponentParameterCollectionBuilder<FlAppShell>>? more = null) =>
        Ready.Render<FlAppShell>(p =>
        {
            p.AddUnmatched("id", "shell");
            more?.Invoke(p);
        });

    [Fact]
    public void LandmarksAndPartsAreInTheOrderOfTheDesign()
    {
        var cut = Render(p => p.Add(s => s.Navigation, "<nav aria-label=\"Main\">links</nav>")
            .Add(s => s.HeaderStart, "<span>start</span>").Add(s => s.HeaderCenter, "<form role=\"search\"></form>").Add(s => s.HeaderEnd, "<span>end</span>")
            .AddChildContent("<h1>Title</h1>"));

        var shell = cut.Find("div.fl-app-shell#shell");
        Assert.Equal(["a", "aside", "header", "main"], shell.Children.Select(c => c.LocalName));
        Assert.Equal("fl-app-shell__skip", shell.Children[0].ClassName);
        Assert.Equal(["fl-app-shell__start", "fl-app-shell__center", "fl-app-shell__end"],
            cut.FindAll("header > div").Select(d => d.ClassName));
        Assert.Equal("shell-main", cut.Find("main").Id);
        Assert.Equal("-1", cut.Find("main").GetAttribute("tabindex"));
        Assert.Equal("Title", cut.Find("main h1").TextContent);
    }

    [Fact]
    public void TheDrawerIsANamedDialogThatHoldsTheNavigationAndAMenuButtonOpensItByCommand()
    {
        var cut = Render(p => p.Add(s => s.Navigation, "<nav aria-label=\"Main\">links</nav>"));

        // The drawer of the library at the inline start, with the class that the shell places it by.
        var dialog = cut.Find("aside > dialog.fl-drawer.fl-drawer--start.fl-app-shell__drawer");
        Assert.Equal("shell-drawer", dialog.Id);
        Assert.Equal("shell-drawer-title", dialog.GetAttribute("aria-labelledby"));
        Assert.Equal("Navigation", dialog.QuerySelector("h2#shell-drawer-title")!.TextContent);
        Assert.False(dialog.HasAttribute("aria-label"));
        Assert.Equal("any", dialog.GetAttribute("closedby"));
        Assert.False(dialog.HasAttribute("open"));
        // Static rendering: the drawer is the browser's alone.
        Assert.False(dialog.HasAttribute("data-fl-overlay-open"));
        Assert.Equal("Main", dialog.QuerySelector(".fl-drawer__body > nav")!.GetAttribute("aria-label"));
        Assert.Null(dialog.QuerySelector(".fl-drawer__footer"));

        var menu = cut.Find("header > button.fl-app-shell__menu");
        Assert.Equal("show-modal", menu.GetAttribute("command"));
        Assert.Equal("shell-drawer", menu.GetAttribute("commandfor"));
        Assert.Equal("Open navigation", menu.GetAttribute("aria-label"));
        Assert.Equal("dialog", menu.GetAttribute("aria-haspopup"));
        Assert.Equal("button", menu.GetAttribute("type"));

        var close = dialog.QuerySelector(".fl-drawer__header > button.fl-drawer__close")!;
        Assert.Equal("close", close.GetAttribute("command"));
        Assert.Equal("shell-drawer", close.GetAttribute("commandfor"));
        Assert.Equal("Close navigation", close.GetAttribute("aria-label"));
    }

    [Fact]
    public void TheNavigationIsRenderedOnceSoNoIdOrLandmarkAppearsTwice()
    {
        var cut = Render(p => p.Add(s => s.Navigation, "<nav id=\"host-nav\" aria-label=\"Main\"><a id=\"host-link\" href=\"/\">Home</a></nav>")
            .AddChildContent("<p id=\"host-body\">x</p>"));

        Assert.Single(cut.FindAll("nav"));
        Assert.Single(cut.FindAll("#host-nav"));
        Assert.Single(cut.FindAll("#host-link"));
        var ids = cut.FindAll("[id]").Select(e => e.Id).ToArray();
        Assert.Equal(ids.Length, ids.Distinct().Count());
        Assert.Single(cut.FindAll("main"));
    }

    [Fact]
    public void AnOmittedSlotRendersNoElementAndTheMenuButtonStays()
    {
        var cut = Render(p => p.Add(s => s.Navigation, "<nav aria-label=\"Main\">links</nav>"));

        Assert.Empty(cut.FindAll(".fl-app-shell__start, .fl-app-shell__center, .fl-app-shell__end"));
        Assert.NotNull(cut.Find(".fl-app-shell__menu"));
    }

    [Fact]
    public void TheSkipLinkKeepsThePathAndTheQueryOfThePageAndFollowsNavigation()
    {
        Location.NavigateTo("/server/app-shell?theme=dark&q=a%20b");
        var cut = Render();
        Assert.Equal("/server/app-shell?theme=dark&q=a%20b#shell-main", cut.Find("a.fl-app-shell__skip").GetAttribute("href"));
        Assert.Equal("Skip to content", cut.Find("a.fl-app-shell__skip").TextContent);

        Location.NavigateTo("/server/other");
        cut.WaitForAssertion(() => Assert.Equal("/server/other#shell-main", cut.Find("a.fl-app-shell__skip").GetAttribute("href")));
    }

    [Fact]
    public void ACollapsedShellDrawsTheRailAndTheHostCanAddClassesAndAttributes()
    {
        var cut = Render(p => p.Add(s => s.Collapsed, true).AddUnmatched("CLASS", "wide").AddUnmatched("data-x", "1"));

        var shell = cut.Find("#shell");
        Assert.Equal("fl-app-shell fl-app-shell--collapsed wide", shell.ClassName);
        Assert.Equal("1", shell.GetAttribute("data-x"));
    }

    [Fact]
    public void TheWordsOfTheShellComeFromTheTextProviderAndTheHostCanReplaceTheSkipText()
    {
        _context.Services.AddSingleton<IFlTextProvider>(new FrenchTexts());
        var cut = Render(p => p.Add(s => s.SkipLinkText, "Aller au contenu").Add(s => s.Navigation, "<nav aria-label=\"Main\">links</nav>"));

        Assert.Equal("Aller au contenu", cut.Find("a.fl-app-shell__skip").TextContent);
        Assert.Equal("Ouvrir la navigation", cut.Find(".fl-app-shell__menu").GetAttribute("aria-label"));
        Assert.Equal("Fermer la navigation", cut.Find(".fl-drawer__close").GetAttribute("aria-label"));
        Assert.Equal("Navigation principale", cut.Find("dialog .fl-drawer__title").TextContent);
    }

    [Fact]
    public void ARenderWithoutAnIdIsRejected()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Ready.Render<FlAppShell>());
        Assert.Contains("id", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheIdsOfThePartsFollowTheIdOfTheShell()
    {
        var cut = Ready.Render<FlAppShell>(p => p.AddUnmatched("id", "app").Add(s => s.Navigation, "<nav aria-label=\"Main\">links</nav>"));

        Assert.Equal("app-main", cut.Find("main").Id);
        Assert.Equal("app-drawer", cut.Find("dialog").Id);
        Assert.EndsWith("#app-main", cut.Find("a.fl-app-shell__skip").GetAttribute("href"), StringComparison.Ordinal);
    }

    [Fact]
    public void WithoutNavigationThereIsNoSidebarNoDrawerAndNoMenuButton()
    {
        var cut = Render(p => p.Add(s => s.HeaderStart, "<a class=\"fl-app-shell__brand\" href=\"/\"><span>Brand</span></a>")
            .Add(s => s.HeaderCenter, "<form role=\"search\"></form>").Add(s => s.HeaderEnd, "<span>end</span>")
            .AddChildContent("<h1>Title</h1>"));

        var shell = cut.Find("div.fl-app-shell#shell");
        Assert.Equal(["a", "header", "main"], shell.Children.Select(c => c.LocalName));
        Assert.Empty(cut.FindAll("aside"));
        Assert.Empty(cut.FindAll("dialog"));
        Assert.Empty(cut.FindAll("[commandfor]"));
        Assert.Empty(cut.FindAll(".fl-app-shell__menu, .fl-app-shell__sidebar, .fl-app-shell__drawer"));

        Assert.Equal("fl-app-shell__skip", shell.Children[0].ClassName);
        Assert.EndsWith("#shell-main", shell.Children[0].GetAttribute("href"), StringComparison.Ordinal);
        Assert.Equal("shell-main", cut.Find("main").Id);
        Assert.Equal("-1", cut.Find("main").GetAttribute("tabindex"));
        Assert.Equal("Title", cut.Find("main h1").TextContent);
        Assert.Equal(["fl-app-shell__start", "fl-app-shell__center", "fl-app-shell__end"],
            cut.FindAll("header > *").Select(d => d.ClassName));
        Assert.Equal("Brand", cut.Find(".fl-app-shell__start > a.fl-app-shell__brand > span").TextContent);
        Assert.NotNull(cut.Find(".fl-app-shell__center > form[role=search]"));
        Assert.Equal("end", cut.Find(".fl-app-shell__end > span").TextContent);
    }

    [Fact]
    public void ANavigationThatComesAndGoesBringsAndTakesTheSidebarAndTheMenuButton()
    {
        RenderFragment navigation = builder => builder.AddMarkupContent(0, "<nav aria-label=\"Main\">links</nav>");
        var cut = Render(p => p.Add(s => s.HeaderStart, "<span>start</span>").AddChildContent("<h1>Title</h1>"));
        string without = cut.Markup;
        Assert.Empty(cut.FindAll("aside"));

        cut.Render(p => p.Add(s => s.Navigation, navigation));
        var shell = cut.Find("div.fl-app-shell#shell");
        Assert.Equal(["a", "aside", "header", "main"], shell.Children.Select(c => c.LocalName));
        Assert.Equal("shell-drawer", cut.Find("aside > dialog.fl-app-shell__drawer").Id);
        Assert.Equal("Main", cut.Find("dialog .fl-drawer__body > nav").GetAttribute("aria-label"));
        Assert.Equal("shell-drawer", cut.Find("header > button.fl-app-shell__menu").GetAttribute("commandfor"));
        var header = cut.Find("header.fl-app-shell__header").Children;
        Assert.Equal(2, header.Length);
        Assert.True(header[0].ClassList.Contains("fl-app-shell__menu"));
        Assert.Equal("fl-app-shell__start", header[1].ClassName);

        cut.Render(p => p.Add(s => s.Navigation, (RenderFragment?)null));
        Assert.Empty(cut.FindAll("aside, dialog, [commandfor]"));
        cut.MarkupMatches(without);
    }

    public void Dispose() => _context.Dispose();

    private sealed class FrenchTexts : IFlTextProvider
    {
        public string? GetText(FlText text) => text switch
        {
            FlText.AppShellOpenNavigation => "Ouvrir la navigation",
            FlText.AppShellCloseNavigation => "Fermer la navigation",
            FlText.AppShellNavigation => "Navigation principale",
            _ => null,
        };
    }
}
