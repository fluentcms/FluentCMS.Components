using System.Text.Json;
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
    public async Task BridgeNotifiesOncePerRequestAndLeavesOpenToTheCaller()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        List<bool> notifications = [];
        var cut = _context.Render<FlDisclosure>(p => p.Add(c => c.Summary, "Access").Add(c => c.Open, true)
            .Add(c => c.OpenChanged, notifications.Add));
        var details = cut.Find("details");

        Assert.Empty(notifications);
        await details.TriggerEventAsync("onfldisclosuretoggle", Request(1, false));
        await details.TriggerEventAsync("onfldisclosuretoggle", Request(1, false));
        await details.TriggerEventAsync("onfldisclosuretoggle", Request(2, true));
        Assert.Equal([false, true], notifications);
        Assert.Equal("1:2", details.GetAttribute("data-fl-disclosure-open"));
        Assert.True(details.HasAttribute("open"));
        Assert.True(cut.Instance.Open);
    }

    [Fact]
    public async Task AFailedNotificationDoesNotStopTheTogglesAfterIt()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        List<bool> notifications = [];
        bool fail = true;
        var cut = _context.Render<FlDisclosure>(p => p.Add(c => c.Summary, "Access").Add(c => c.Open, true)
            .Add(c => c.OpenChanged, open =>
            {
                if (fail)
                {
                    throw new InvalidOperationException("The host failed.");
                }
                notifications.Add(open);
            }));
        var details = cut.Find("details");

        await Assert.ThrowsAsync<InvalidOperationException>(() => details.TriggerEventAsync("onfldisclosuretoggle", Request(1, false)));
        fail = false;
        await details.TriggerEventAsync("onfldisclosuretoggle", Request(2, true));
        await details.TriggerEventAsync("onfldisclosuretoggle", Request(3, false));

        Assert.Equal([true, false], notifications);
        Assert.Equal("1:3", details.GetAttribute("data-fl-disclosure-open"));
    }

    private static ChangeEventArgs Request(long sequence, bool open) => new()
    {
        Value = JsonSerializer.SerializeToElement(new { sequence, open }),
    };

    [Fact]
    public void RequiresSummaryContent()
    {
        var error = Assert.Throws<InvalidOperationException>(() => _context.Render<FlDisclosure>());
        Assert.Contains("Summary", error.Message, StringComparison.Ordinal);
    }

    public void Dispose() => _context.Dispose();
}
