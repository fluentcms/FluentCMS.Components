using Bunit;
using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components.Tests.Layout;

public sealed class FlDisclosureTests : IDisposable
{
    private readonly BunitContext _context = new();

    [Fact]
    public void SummaryComesFirstAndItsActionsAreSeparateFromTheToggle()
    {
        var cut = _context.Render<FlDisclosure>(p => p.Add(c => c.Summary, "Project <strong>access</strong>")
            .Add(c => c.Actions, "<button type=\"button\">Invite</button>").AddChildContent("Body"));

        var details = cut.Find("details");
        Assert.Equal(["summary", "div", "div"], details.Children.Select(c => c.LocalName));
        Assert.Equal("Project access", cut.Find("summary .fl-disclosure__label").TextContent);
        Assert.Equal("true", cut.Find("summary .fl-disclosure__chevron").GetAttribute("aria-hidden"));
        Assert.Empty(cut.FindAll("[role], [aria-expanded], [tabindex], summary button"));
        Assert.Equal("Invite", cut.Find("details > .fl-disclosure__actions > button").TextContent);
        Assert.Equal("Body", cut.Find("details > .fl-disclosure__content").TextContent);
        Assert.False(details.HasAttribute("id"));
        Assert.False(details.HasAttribute("name"));
        Assert.False(details.HasAttribute("open"));
        Assert.False(details.HasAttribute("data-fl-disclosure-open"));
    }

    [Fact]
    public void OwnsNativeAttributesAndKeepsCallerIdAndClasses()
    {
        var host = new Dictionary<string, object>
        {
            ["CLASS"] = "extra", ["id"] = "access", ["data-x"] = "1", ["OPEN"] = "false",
            ["NAME"] = "other", ["DATA-FL-DISCLOSURE-OPEN"] = "0:9",
        };
        var cut = _context.Render<FlDisclosure>(p => p.Add(c => c.Summary, "Access").Add(c => c.Name, "settings")
            .Add(c => c.Bordered, true).Add(c => c.Open, true).Add(c => c.AdditionalAttributes, host));

        var details = cut.Find("details#access[data-x='1']");
        Assert.Equal("fl-disclosure fl-disclosure--bordered extra", details.ClassName);
        Assert.Equal("settings", details.GetAttribute("name"));
        Assert.True(details.HasAttribute("open"));
        Assert.False(details.HasAttribute("data-fl-disclosure-open"));
        Assert.Equal(6, host.Count);

        cut.Render(p => p.Add(c => c.Name, " ").Add(c => c.Open, false));
        Assert.False(details.HasAttribute("name"));
        Assert.False(details.HasAttribute("open"));
    }

    [Fact]
    public async Task BridgeNotifiesOnlyOnAChangeAndLeavesOpenToTheCaller()
    {
        List<bool> notifications = [];
        var cut = _context.Render<FlDisclosure>(p => p.Add(c => c.Summary, "Access").Add(c => c.Open, true)
            .Add(c => c.OpenChanged, notifications.Add));
        var details = cut.Find("details");

        Assert.Empty(notifications);
        await details.TriggerEventAsync("onfldisclosuretoggle", new ChangeEventArgs { Value = true });
        Assert.Empty(notifications);
        await details.TriggerEventAsync("onfldisclosuretoggle", new ChangeEventArgs { Value = false });
        Assert.Equal([false], notifications);
        Assert.True(details.HasAttribute("open"));
        Assert.True(cut.Instance.Open);
    }

    [Fact]
    public void RequiresSummaryContent()
    {
        var error = Assert.Throws<InvalidOperationException>(() => _context.Render<FlDisclosure>());
        Assert.Contains("Summary", error.Message, StringComparison.Ordinal);
    }

    public void Dispose() => _context.Dispose();
}
