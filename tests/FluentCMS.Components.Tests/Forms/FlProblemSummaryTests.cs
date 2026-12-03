using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace FluentCMS.Components.Tests.Forms;

public sealed class FlProblemSummaryTests : IDisposable
{
    private const string Focus = "Blazor._internal.domWrapper.focus";
    private const string Title = "The person was not invited. Correct the problems and try again.";
    private readonly BunitContext _context = new();

    private static readonly FlProblem[] Three =
    [
        new("Give an email address or a phone number."),
        new("Enter a name.") { For = "invite-name" },
        new("Choose a role.") { For = "invite-role" },
    ];

    public FlProblemSummaryTests() => _context.JSInterop.Mode = JSRuntimeMode.Loose;

    private NavigationManager Location => _context.Services.GetRequiredService<NavigationManager>();

    [Fact]
    public void ItIsAFocusableDangerGroupNamedByItsTitleAndDescribedByItsList()
    {
        Static();
        var cut = Render(Three, ("id", "invite-problems"));

        var summary = cut.Find("div.fl-alert.fl-alert--danger.fl-problem-summary");
        Assert.Equal("invite-problems", summary.Id);
        Assert.Equal("group", summary.GetAttribute("role"));
        Assert.Equal("-1", summary.GetAttribute("tabindex"));
        Assert.Equal("invite-problems__title", summary.GetAttribute("aria-labelledby"));
        Assert.Equal("invite-problems__list", summary.GetAttribute("aria-describedby"));
        Assert.Equal(Title, cut.Find("#invite-problems__title.fl-alert__title").TextContent);
        Assert.Equal("true", summary.QuerySelector(":scope > svg.fl-icon")!.GetAttribute("aria-hidden"));
        Assert.Equal(["Give an email address or a phone number.", "Enter a name.", "Choose a role."],
            cut.FindAll("#invite-problems__list > li").Select(item => item.TextContent.Trim()));
        // No live region: the refusal is heard when focus moves to it.
        Assert.Empty(cut.FindAll("[role=alert], [role=status], [aria-live]"));
    }

    [Fact]
    public void AProblemOfAFieldLinksToItsControlOnThisPageAndOneOfNoFieldIsText()
    {
        Static();
        Location.NavigateTo("/static/problem-summary?theme=dark#refused");
        var cut = Render(Three);

        var items = cut.FindAll(".fl-problem-summary__list > li");
        Assert.Empty(items[0].QuerySelectorAll("a"));
        var links = cut.FindAll("a.fl-link.fl-problem-summary__link");
        Assert.Equal(["/static/problem-summary?theme=dark#invite-name", "/static/problem-summary?theme=dark#invite-role"],
            links.Select(link => link.GetAttribute("href")!));
        Assert.All(links, link => Assert.Equal("false", link.GetAttribute("data-enhance-nav")));
        Assert.Equal("Choose a role.", links[1].TextContent);
    }

    [Fact]
    public void TheIdOfAControlIsEscapedInTheFragment()
    {
        Static();
        var cut = Render([new FlProblem("Enter a city.") { For = "address city#1" }]);

        Assert.Equal("/#address%20city%231", cut.Find("a").GetAttribute("href"));
    }

    [Fact]
    public void AStaticSummaryTakesFocusAsThePageLoadsAndAnInteractiveOneDoesNot()
    {
        Static();
        Assert.True(Render(Three).Find(".fl-problem-summary").HasAttribute("autofocus"));

        Interactive();
        Assert.False(Render(Three).Find(".fl-problem-summary").HasAttribute("autofocus"));
    }

    [Fact]
    public void WithNoProblemsNothingIsRendered()
    {
        Static();
        var cut = Render([]);

        Assert.Empty(cut.Markup.Trim());
    }

    [Fact]
    public async Task InAnInteractiveModeFocusAsyncFocusesTheSummary()
    {
        Interactive();
        var cut = Render(Three);

        Assert.True(await cut.InvokeAsync(() => cut.Instance.FocusAsync().AsTask()));
        var call = Assert.Single(_context.JSInterop.Invocations, invocation => invocation.Identifier == Focus);
        Assert.Equal(cut.Find(".fl-problem-summary").GetAttribute("blazor:elementReference"), Assert.IsType<ElementReference>(call.Arguments[0]).Id);
        Assert.Equal(false, call.Arguments[1]);
    }

    [Fact]
    public async Task FocusAsyncAnswersFalseAndAsksNothingWhereStaticOrWithNoProblems()
    {
        Static();
        var cut = Render(Three);
        Assert.False(await cut.InvokeAsync(() => cut.Instance.FocusAsync().AsTask()));

        Interactive();
        var empty = Render([]);
        Assert.False(await empty.InvokeAsync(() => empty.Instance.FocusAsync().AsTask()));
        Assert.DoesNotContain(_context.JSInterop.Invocations, invocation => invocation.Identifier == Focus);
    }

    [Fact]
    public void TheHostsClassIsAddedAndTheRoleNameAndFocusStayTheComponents()
    {
        Static();
        var cut = Render(Three, ("class", "page-problems"), ("role", "alert"), ("aria-live", "assertive"), ("tabindex", "0"),
            ("aria-label", "Problems"), ("data-section", "invite"));

        var summary = cut.Find(".fl-problem-summary");
        Assert.Equal("fl-alert fl-alert--danger fl-problem-summary page-problems", summary.ClassName);
        Assert.Equal("group", summary.GetAttribute("role"));
        Assert.Equal("-1", summary.GetAttribute("tabindex"));
        Assert.False(summary.HasAttribute("aria-live"));
        Assert.False(summary.HasAttribute("aria-label"));
        Assert.Equal("invite", summary.GetAttribute("data-section"));
    }

    [Fact]
    public void GeneratedIdsDifferBetweenTwoSummariesWithOneTitle()
    {
        Static();
        var cut = _context.Render<Pair>();

        var summaries = cut.FindAll(".fl-problem-summary");
        Assert.Equal(2, summaries.Count);
        Assert.NotEqual(summaries[0].Id, summaries[1].Id);
        Assert.All(summaries, summary => Assert.Equal(summary.Id + "__title", summary.GetAttribute("aria-labelledby")));
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("")]
    public void ABlankTitleThrows(string title)
    {
        Static();
        var error = Assert.Throws<InvalidOperationException>(() => _context.Render<FlProblemSummary>(p => p
            .Add(s => s.Title, title).Add(s => s.Problems, Three)));
        Assert.Contains("Title", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AProblemWithABlankTextThrows()
    {
        Static();
        Assert.Throws<InvalidOperationException>(() => Render([new FlProblem(" ") { For = "invite-name" }]));
    }

    private IRenderedComponent<FlProblemSummary> Render(IReadOnlyList<FlProblem> problems, params (string Name, object Value)[] attributes) =>
        _context.Render<FlProblemSummary>(p =>
        {
            p.Add(s => s.Title, Title).Add(s => s.Problems, problems);
            foreach (var (name, value) in attributes)
            {
                p.AddUnmatched(name, value);
            }
        });

    private void Static() => _context.Renderer.SetRendererInfo(new RendererInfo("Static", false));

    private void Interactive() => _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));

    public void Dispose() => _context.Dispose();

    private sealed class Pair : ComponentBase
    {
        private static void Summary(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder, int sequence)
        {
            builder.OpenComponent<FlProblemSummary>(sequence);
            builder.AddComponentParameter(sequence + 1, nameof(FlProblemSummary.Title), Title);
            builder.AddComponentParameter(sequence + 2, nameof(FlProblemSummary.Problems), (IReadOnlyList<FlProblem>)Three);
            builder.CloseComponent();
        }

        protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
        {
            Summary(builder, 0);
            Summary(builder, 10);
        }
    }
}
