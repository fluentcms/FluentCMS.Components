using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace FluentCMS.Components.Tests.Feedback;

public sealed class FlAlertTests : IDisposable
{
    private readonly BunitContext _context = new();


    [Fact]
    public void ARoutineAlertIsAStatusWithADecorativeToneIconAndOneTextBlock()
    {
        var cut = _context.Render<FlAlert>(p => p.Add(a => a.Tone, FlBadgeTone.Warning).AddChildContent("The workspace has 48 of its 50 members."));

        var alert = cut.Find("div.fl-alert.fl-alert--warning");
        Assert.Equal("status", alert.GetAttribute("role"));
        Assert.Equal("true", alert.QuerySelector(":scope > svg.fl-icon")!.GetAttribute("aria-hidden"));
        Assert.Equal("The workspace has 48 of its 50 members.", cut.Find(".fl-alert__content > .fl-alert__text").TextContent);
        Assert.Empty(cut.FindAll("button, .fl-alert__title, .fl-alert__actions"));
    }

    [Theory]
    [InlineData(FlBadgeTone.Neutral, "fl-alert")]
    [InlineData(FlBadgeTone.Info, "fl-alert fl-alert--info")]
    [InlineData(FlBadgeTone.Success, "fl-alert fl-alert--success")]
    [InlineData(FlBadgeTone.Warning, "fl-alert fl-alert--warning")]
    [InlineData(FlBadgeTone.Danger, "fl-alert fl-alert--danger")]
    [InlineData(FlBadgeTone.Pending, "fl-alert fl-alert--pending")]
    public void EveryToneSetsOnlyItsClass(FlBadgeTone tone, string classes)
    {
        var cut = _context.Render<FlAlert>(p => p.Add(a => a.Tone, tone).AddChildContent("Text"));

        Assert.Equal(classes, cut.Find(".fl-alert").ClassName);
    }

    [Fact]
    public void AnUrgentAlertIsAnAlertAndNeverBothRoles()
    {
        var cut = _context.Render<FlAlert>(p => p.Add(a => a.Tone, FlBadgeTone.Danger).Add(a => a.Assertive, true)
            .Add(a => a.Title, "The changes were not saved").AddChildContent("The connection was lost."));

        Assert.Equal("alert", cut.Find(".fl-alert").GetAttribute("role"));
        Assert.Single(cut.FindAll("[role]"));
    }

    [Fact]
    public void ContentThatTheHostPutsInsideIsNotWrappedInAnotherLiveRegion()
    {
        var cut = _context.Render<FlAlert>(p => p.Add(a => a.Tone, FlBadgeTone.Success)
            .AddChildContent("<p>Saved.</p><p>Two items changed.</p>"));

        Assert.Equal(["status"], cut.FindAll("[role]").Select(e => e.GetAttribute("role")!));
        Assert.Equal(2, cut.FindAll(".fl-alert__text > p").Count);
        Assert.Empty(cut.FindAll("[aria-live]"));
    }

    [Fact]
    public void ToneIconsFollowTheDesignAndCanBeReplacedOrOmitted()
    {
        string Drawn(FlIconDefinition icon) => _context.Render<FlIcon>(p => p.Add(i => i.Icon, icon)).Find("svg").InnerHtml;
        Assert.Equal(Drawn(FlIcons.CircleAlert), _context.Render<FlAlert>(p => p.Add(a => a.Tone, FlBadgeTone.Danger).AddChildContent("x")).Find("svg").InnerHtml);
        Assert.Equal(Drawn(FlIcons.Clock), _context.Render<FlAlert>(p => p.Add(a => a.Icon, FlIcons.Clock).AddChildContent("x")).Find("svg").InnerHtml);
        Assert.Equal(Drawn(FlIcons.Info), _context.Render<FlAlert>(p => p.AddChildContent("x")).Find("svg").InnerHtml);
        Assert.Empty(_context.Render<FlAlert>(p => p.Add(a => a.NoIcon, true).AddChildContent("x")).FindAll("svg"));
    }

    [Fact]
    public void TitleActionsAndTextKeepTheirOrder()
    {
        var cut = _context.Render<FlAlert>(p => p.Add(a => a.Title, "The plan reaches its limit").AddChildContent("A new member cannot be invited.")
            .Add(a => a.Actions, (RenderFragment)(b => b.AddMarkupContent(0, "<a class=\"fl-button fl-button--s\" href=\"/plans\">See the plans</a>"))));

        var parts = cut.Find(".fl-alert__content").Children.Select(c => c.ClassName).ToArray();
        Assert.Equal(["fl-alert__title", "fl-alert__text", "fl-alert__actions"], parts);
        Assert.Equal("/plans", cut.Find(".fl-alert__actions a").GetAttribute("href"));
    }

    [Fact]
    public void TheTitleNamesTheAlertOnlyThroughTheHostsIdAndNeverInventsOne()
    {
        var withId = _context.Render<FlAlert>(p => p.Add(a => a.Title, "Not saved").AddUnmatched("id", "save-error").AddChildContent("x"));
        Assert.Equal("save-error-title", withId.Find(".fl-alert__title").Id);
        Assert.Equal("save-error-title", withId.Find(".fl-alert").GetAttribute("aria-labelledby"));

        var without = _context.Render<FlAlert>(p => p.Add(a => a.Title, "Not saved").AddChildContent("x"));
        Assert.False(without.Find(".fl-alert__title").HasAttribute("id"));
        Assert.False(without.Find(".fl-alert").HasAttribute("aria-labelledby"));
    }

    [Fact]
    public void AHostNameStaysOnAnAlertWithoutATitleAndIsDroppedWhenTheTitleNamesIt()
    {
        var plain = _context.Render<FlAlert>(p => p.AddUnmatched("aria-label", "Save status").AddChildContent("Saved"));
        Assert.Equal("Save status", plain.Find(".fl-alert").GetAttribute("aria-label"));

        var titled = _context.Render<FlAlert>(p => p.AddUnmatched("id", "a").AddUnmatched("aria-label", "Other").Add(a => a.Title, "Name").AddChildContent("x"));
        Assert.False(titled.Find(".fl-alert").HasAttribute("aria-label"));
    }

    [Fact]
    public void HostClassesAndAttributesGoOnTheAlertWithoutReplacingTheOwnedOnes()
    {
        var host = new Dictionary<string, object> { ["CLASS"] = "docs-medium", ["ROLE"] = "none", ["data-x"] = "1" };
        var cut = _context.Render<FlAlert>(p => p.Add(a => a.AdditionalAttributes, host).AddChildContent("x"));

        var alert = cut.Find(".fl-alert");
        Assert.Equal("fl-alert docs-medium", alert.ClassName);
        Assert.Equal("status", alert.GetAttribute("role"));
        Assert.Equal("1", alert.GetAttribute("data-x"));
    }

    [Fact]
    public async Task AnInteractivePageDrawsTheCloseButtonAndItCallsTheHostOnce()
    {
        int dismissed = 0;
        var cut = _context.Render<FlAlert>(p => p.Add(a => a.Dismissible, true).Add(a => a.OnDismiss, () => dismissed++).AddChildContent("x"));

        var button = cut.WaitForElement(".fl-alert > button.fl-alert__close");
        Assert.Equal("button", button.GetAttribute("type"));
        Assert.Equal("Close", button.GetAttribute("aria-label"));
        Assert.Equal("true", button.QuerySelector("svg")!.GetAttribute("aria-hidden"));
        await button.ClickAsync(new());
        Assert.Equal(1, dismissed);
    }

    [Fact]
    public void ASubmitCloseWorksWithoutScriptSoItIsDrawnWhereverTheAlertIsRendered()
    {
        var attributes = new Dictionary<string, object> { ["name"] = "dismiss", ["value"] = "save-error", ["TYPE"] = "button", ["class"] = "x" };
        var cut = _context.Render<FlAlert>(p => p.Add(a => a.Dismissible, true).Add(a => a.DismissSubmit, true)
            .Add(a => a.DismissAttributes, attributes).AddChildContent("x"));

        var button = cut.Find("button.fl-alert__close");
        Assert.Equal("submit", button.GetAttribute("type"));
        Assert.Equal("dismiss", button.GetAttribute("name"));
        Assert.Equal("save-error", button.GetAttribute("value"));
        Assert.Equal("fl-alert__close", button.ClassName);
    }

    [Fact]
    public void TheCloseNameIsLocalized()
    {
        _context.Services.AddSingleton<IFlTextProvider>(new FrenchClose());
        var cut = _context.Render<FlAlert>(p => p.Add(a => a.Dismissible, true).Add(a => a.DismissSubmit, true).AddChildContent("x"));

        Assert.Equal("Fermer", cut.Find("button").GetAttribute("aria-label"));
    }

    [Fact]
    public void TheAlertCanLeaveAndComeBackWithTheHostsState()
    {
        bool open = true;
        var cut = _context.Render<FlAlert>(p => p.Add(a => a.Dismissible, true).Add(a => a.OnDismiss, () => open = false).AddChildContent("x"));
        Assert.True(open);
        cut.WaitForElement("button").Click();
        Assert.False(open);
    }

    [Theory]
    [InlineData("accent")]
    [InlineData("empty")]
    [InlineData("blank-title")]
    [InlineData("icon-and-no-icon")]
    [InlineData("stray-on-dismiss")]
    [InlineData("stray-submit")]
    [InlineData("neither")]
    [InlineData("both")]
    public void ContradictoryParametersAreRejected(string scenario)
    {
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlAlert>(p =>
        {
            switch (scenario)
            {
                case "accent": p.Add(a => a.Tone, FlBadgeTone.Accent).AddChildContent("x"); break;
                case "empty": break;
                case "blank-title": p.Add(a => a.Title, " ").AddChildContent("x"); break;
                case "icon-and-no-icon": p.Add(a => a.Icon, FlIcons.Info).Add(a => a.NoIcon, true).AddChildContent("x"); break;
                case "stray-on-dismiss": p.Add(a => a.OnDismiss, () => { }).AddChildContent("x"); break;
                case "stray-submit": p.Add(a => a.DismissSubmit, true).AddChildContent("x"); break;
                case "neither": p.Add(a => a.Dismissible, true).AddChildContent("x"); break;
                case "both": p.Add(a => a.Dismissible, true).Add(a => a.DismissSubmit, true).Add(a => a.OnDismiss, () => { }).AddChildContent("x"); break;
            }
        }));
    }

    [Fact]
    public void AnUntitledAlertKeepsTheHostsAriaLabelledbyAndATitleOwnsTheRelationOtherwise()
    {
        var untitled = _context.Render<FlAlert>(p => p.AddUnmatched("aria-labelledby", "page-heading").AddChildContent("x"));
        Assert.Equal("page-heading", untitled.Find(".fl-alert").GetAttribute("aria-labelledby"));

        var titled = _context.Render<FlAlert>(p => p.AddUnmatched("id", "a").AddUnmatched("aria-labelledby", "other").Add(a => a.Title, "Name").AddChildContent("x"));
        Assert.Equal("a-title", titled.Find(".fl-alert").GetAttribute("aria-labelledby"));

        var titledWithoutId = _context.Render<FlAlert>(p => p.AddUnmatched("aria-labelledby", "other").Add(a => a.Title, "Name").AddChildContent("x"));
        Assert.Equal("other", titledWithoutId.Find(".fl-alert").GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void TheCloseButtonKeepsItsLocalizedNameWhateverTheHostSendsAndKeepsTheOtherFormAttributes()
    {
        var attributes = new Dictionary<string, object>
        {
            ["aria-labelledby"] = "somewhere", ["ARIA-LABEL"] = "Dismiss", ["title"] = "Dismiss this", ["form"] = "notices", ["formaction"] = "/dismiss", ["name"] = "n", ["value"] = "v",
        };
        var cut = _context.Render<FlAlert>(p => p.Add(a => a.Dismissible, true).Add(a => a.DismissSubmit, true).Add(a => a.DismissAttributes, attributes).AddChildContent("x"));

        var button = cut.Find("button.fl-alert__close");
        Assert.Equal("Close", button.GetAttribute("aria-label"));
        Assert.False(button.HasAttribute("aria-labelledby"));
        Assert.Equal("notices", button.GetAttribute("form"));
        Assert.Equal("/dismiss", button.GetAttribute("formaction"));
        Assert.Equal("n", button.GetAttribute("name"));
        Assert.Equal("v", button.GetAttribute("value"));
    }

    [Fact]
    public void AnAlertThatDoesNotAnnounceIsPlainContentForAHostsLiveRegionAndHasNoRoleOfItsOwn()
    {
        var cut = _context.Render<FlAlert>(p => p.Add(a => a.Announce, false).Add(a => a.Tone, FlBadgeTone.Success).Add(a => a.Title, "Saved").AddChildContent("x"));

        Assert.False(cut.Find(".fl-alert").HasAttribute("role"));
        Assert.Empty(cut.FindAll("[role], [aria-live]"));
        Assert.Contains("fl-alert--success", cut.Find(".fl-alert").ClassName);
    }

    [Fact]
    public void AnUrgentAlertCannotAlsoBeSilent() =>
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlAlert>(p => p.Add(a => a.Announce, false).Add(a => a.Assertive, true).AddChildContent("x")));
    [Fact]
    public void ALiveSemanticFromTheHostCannotMakeASecondOwnerOfAnnouncements()
    {
        var host = new Dictionary<string, object> { ["aria-live"] = "assertive", ["ARIA-ATOMIC"] = "true", ["aria-relevant"] = "all", ["role"] = "alert", ["aria-label"] = "Name", ["data-x"] = "1" };

        var silent = _context.Render<FlAlert>(p => p.Add(a => a.Announce, false).Add(a => a.AdditionalAttributes, host).AddChildContent("x"));
        var plain = silent.Find(".fl-alert");
        Assert.False(plain.HasAttribute("role"));
        Assert.False(plain.HasAttribute("aria-live"));
        Assert.False(plain.HasAttribute("aria-atomic"));
        Assert.False(plain.HasAttribute("aria-relevant"));
        Assert.Empty(silent.FindAll("[role], [aria-live], [aria-atomic], [aria-relevant]"));
        Assert.Equal("1", plain.GetAttribute("data-x"));

        var announcing = _context.Render<FlAlert>(p => p.Add(a => a.AdditionalAttributes, host).AddChildContent("x"));
        var alert = announcing.Find(".fl-alert");
        Assert.Equal("status", alert.GetAttribute("role"));
        Assert.False(alert.HasAttribute("aria-live"));
        Assert.False(alert.HasAttribute("aria-atomic"));
        Assert.False(alert.HasAttribute("aria-relevant"));
        Assert.Equal("Name", alert.GetAttribute("aria-label"));
    }

    [Fact]
    public void ASilentAlertNamesNoGenericDivButKeepsTheTitleIdForTheHostsRegion()
    {
        var cut = _context.Render<FlAlert>(p => p.Add(a => a.Announce, false).Add(a => a.Title, "Not saved").AddUnmatched("id", "err").AddUnmatched("aria-labelledby", "elsewhere").AddChildContent("x"));

        Assert.Equal("err-title", cut.Find(".fl-alert__title").Id);
        Assert.Equal("elsewhere", cut.Find(".fl-alert").GetAttribute("aria-labelledby"));
        Assert.False(cut.Find(".fl-alert").HasAttribute("role"));
    }
    public void Dispose() => _context.Dispose();

    private sealed class FrenchClose : IFlTextProvider
    {
        public string? GetText(FlText text) => text == FlText.Close ? "Fermer" : null;
    }
}