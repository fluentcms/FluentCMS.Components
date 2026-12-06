using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace FluentCMS.Components.Tests.Overlays;

public sealed class FlDialogTests : IDisposable
{
    private readonly BunitContext _context = new();

    private void Static() => _context.Renderer.SetRendererInfo(new RendererInfo("Static", false));

    private static Dictionary<string, object> Id(string id) => new Dictionary<string, object> { ["id"] = id };

    [Fact]
    public void AStatusClassInTheFooterRendersBeforeTheActions()
    {
        Static();
        var cut = _context.Render<FlDialog>(p => p.Add(c => c.Title, "Pick").Add(c => c.AdditionalAttributes, Id("pick"))
            .AddChildContent("<p>Body</p>").Add(c => c.Footer, "<span class=\"fl-dialog__status\">3 chosen</span><button>Done</button>"));

        Assert.Equal(["span", "button"], cut.Find("footer.fl-dialog__footer").Children.Select(c => c.LocalName));
        Assert.Equal("3 chosen", cut.Find("footer > span.fl-dialog__status").TextContent);
    }

    [Fact]
    public void RendersANativeDialogNamedByItsTitleWithACloseCommand()
    {
        Static();
        var cut = _context.Render<FlDialog>(p => p.Add(c => c.Title, "Invite a member").Add(c => c.AdditionalAttributes, Id("invite"))
            .AddChildContent("<form id=\"invite-form\" method=\"dialog\"></form>").Add(c => c.Footer, "<button form=\"invite-form\">Send</button>"));

        var dialog = cut.Find("dialog");
        Assert.Equal("fl-dialog", dialog.ClassName);
        Assert.Equal("invite", dialog.Id);
        Assert.Equal("invite-title", dialog.GetAttribute("aria-labelledby"));
        Assert.Equal("any", dialog.GetAttribute("closedby"));
        Assert.False(dialog.HasAttribute("data-fl-overlay-open"));
        Assert.False(dialog.HasAttribute("role"));
        Assert.False(dialog.HasAttribute("open"));
        Assert.False(dialog.HasAttribute("aria-describedby"));
        Assert.Equal(["header", "div", "footer"], dialog.Children.Select(c => c.LocalName));

        var title = cut.Find("dialog > header.fl-dialog__header > h2.fl-dialog__title");
        Assert.Equal("invite-title", title.Id);
        Assert.Equal("Invite a member", title.TextContent);
        var close = cut.Find("dialog > header > button.fl-dialog__close");
        Assert.Equal("button", close.GetAttribute("type"));
        Assert.Equal("Close", close.GetAttribute("aria-label"));
        Assert.Equal("close", close.GetAttribute("command"));
        Assert.Equal("invite", close.GetAttribute("commandfor"));
        Assert.NotNull(cut.Find("dialog > div.fl-dialog__body > form#invite-form"));
        Assert.NotNull(cut.Find("dialog > footer.fl-dialog__footer > button"));
    }

    [Fact]
    public void AnAlertDialogHasTheRoleItsDescriptionAndNoBackdropDismissal()
    {
        Static();
        var cut = _context.Render<FlDialog>(p => p.Add(c => c.Title, "Delete this project?").Add(c => c.Alert, true)
            .Add(c => c.Description, "Its 24 files are deleted.").Add(c => c.AdditionalAttributes, Id("delete")));

        var dialog = cut.Find("dialog");
        Assert.Equal("alertdialog", dialog.GetAttribute("role"));
        Assert.False(dialog.HasAttribute("closedby"));
        Assert.Equal("delete-description", dialog.GetAttribute("aria-describedby"));
        var text = cut.Find("dialog > .fl-dialog__body > p");
        Assert.Equal("delete-description", text.Id);
        Assert.Equal("Its 24 files are deleted.", text.TextContent);
        Assert.Equal(["header", "div"], dialog.Children.Select(c => c.LocalName));

        // The close action stays, and it is not the confirmation: it only closes.
        Assert.Equal("close", cut.Find(".fl-dialog__close").GetAttribute("command"));
    }

    [Fact]
    public void ADescriptionWithContentIsAStackAndStillDescribesTheDialog()
    {
        Static();
        var cut = _context.Render<FlDialog>(p => p.Add(c => c.Title, "Delete the site?").Add(c => c.Description, "Everything is lost.")
            .Add(c => c.AdditionalAttributes, new Dictionary<string, object> { ["id"] = "site", ["aria-describedby"] = "more site-description more" })
            .AddChildContent("<form></form>"));

        Assert.Equal("site-description more", cut.Find("dialog").GetAttribute("aria-describedby"));
        Assert.Equal(["p", "form"], cut.Find("dialog > .fl-dialog__body > .fl-stack").Children.Select(c => c.LocalName));
        Assert.Equal("site-description", cut.Find(".fl-stack > p").Id);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheDescriptionHasItsClassWithAndWithoutContent(bool content)
    {
        Static();
        var cut = _context.Render<FlDialog>(p =>
        {
            p.Add(c => c.Title, "Order the columns").Add(c => c.Description, "Drag a column to move it.")
                .Add(c => c.AdditionalAttributes, Id("columns"));
            if (content)
            {
                p.AddChildContent("<ul></ul>");
            }
        });

        var text = Assert.Single(cut.FindAll("dialog .fl-dialog__description"));
        Assert.Equal("p", text.LocalName);
        Assert.Equal("columns-description", text.Id);
        Assert.Equal("Drag a column to move it.", text.TextContent);
        Assert.Equal("columns-description", cut.Find("dialog").GetAttribute("aria-describedby"));
        Assert.NotNull(cut.Find(content ? ".fl-dialog__body > .fl-stack > p.fl-dialog__description" : ".fl-dialog__body > p.fl-dialog__description"));
    }

    [Theory]
    [InlineData(FlSize.Small, "fl-dialog fl-dialog--s")]
    [InlineData(FlSize.Medium, "fl-dialog")]
    [InlineData(FlSize.Large, "fl-dialog fl-dialog--l")]
    public void SizesMapToTheDesignedClasses(FlSize size, string classes)
    {
        Static();
        var cut = _context.Render<FlDialog>(p => p.Add(c => c.Title, "Files").Add(c => c.Size, size)
            .Add(c => c.AdditionalAttributes, Id("files")).AddChildContent("Body"));

        Assert.Equal(classes, cut.Find("dialog").ClassName);
    }

    [Fact]
    public void OwnsItsSemanticsAndKeepsTheHostsOtherAttributes()
    {
        Static();
        var host = new Dictionary<string, object>
        {
            ["ID"] = "files", ["CLASS"] = "extra", ["data-x"] = "1", ["ROLE"] = "presentation", ["open"] = true, ["CLOSEDBY"] = "any",
            ["aria-label"] = "Other", ["ARIA-LABELLEDBY"] = "other", ["aria-modal"] = "false", ["DATA-FL-OVERLAY-OPEN"] = "1:9",
        };
        var cut = _context.Render<FlDialog>(p => p.Add(c => c.Title, "Delete?").Add(c => c.Alert, true).Add(c => c.Description, "Gone.")
            .Add(c => c.AdditionalAttributes, host));

        var dialog = cut.Find("dialog[data-x='1']");
        Assert.Equal("files", dialog.Id);
        Assert.Equal("fl-dialog extra", dialog.ClassName);
        Assert.Equal("alertdialog", dialog.GetAttribute("role"));
        Assert.Equal("files-title", dialog.GetAttribute("aria-labelledby"));
        Assert.False(dialog.HasAttribute("data-fl-overlay-open"));
        Assert.False(dialog.HasAttribute("open"));
        Assert.False(dialog.HasAttribute("closedby"));
        Assert.False(dialog.HasAttribute("aria-label"));
        Assert.False(dialog.HasAttribute("aria-modal"));
        Assert.Equal("files", cut.Find(".fl-dialog__close").GetAttribute("commandfor"));
        Assert.Equal(10, host.Count);
    }

    [Fact]
    public void TheCloseNameIsLocalizedAndCanBeReplaced()
    {
        _context.Services.AddSingleton<IFlTextProvider>(new FrenchClose());
        Static();
        var cut = _context.Render<FlDialog>(p => p.Add(c => c.Title, "Files").Add(c => c.AdditionalAttributes, Id("files")).AddChildContent("Body"));
        Assert.Equal("Fermer", cut.Find(".fl-dialog__close").GetAttribute("aria-label"));

        cut.Render(p => p.Add(c => c.CloseLabel, "Close the file chooser"));
        Assert.Equal("Close the file chooser", cut.Find(".fl-dialog__close").GetAttribute("aria-label"));

        cut.Render(p => p.Add(c => c.CloseLabel, " "));
        Assert.Equal("Fermer", cut.Find(".fl-dialog__close").GetAttribute("aria-label"));
    }

    [Fact]
    public void RefusesADialogThatCannotBeNamedOpenedOrDescribed()
    {
        Static();
        Assert.Contains("Title", Assert.Throws<InvalidOperationException>(() => _context.Render<FlDialog>(p => p
            .Add(c => c.Title, " ").Add(c => c.AdditionalAttributes, Id("x")).AddChildContent("Body"))).Message, StringComparison.Ordinal);
        Assert.Contains("id", Assert.Throws<InvalidOperationException>(() => _context.Render<FlDialog>(p => p
            .Add(c => c.Title, "Files").AddChildContent("Body"))).Message, StringComparison.Ordinal);
        Assert.Contains("id", Assert.Throws<InvalidOperationException>(() => _context.Render<FlDialog>(p => p
            .Add(c => c.Title, "Files").Add(c => c.AdditionalAttributes, Id(" ")).AddChildContent("Body"))).Message, StringComparison.Ordinal);
        Assert.Contains("ChildContent", Assert.Throws<InvalidOperationException>(() => _context.Render<FlDialog>(p => p
            .Add(c => c.Title, "Files").Add(c => c.AdditionalAttributes, Id("x")))).Message, StringComparison.Ordinal);
        Assert.Contains("Description", Assert.Throws<InvalidOperationException>(() => _context.Render<FlDialog>(p => p
            .Add(c => c.Title, "Files").Add(c => c.Description, " ").Add(c => c.AdditionalAttributes, Id("x")))).Message, StringComparison.Ordinal);
        Assert.Contains("alert dialog", Assert.Throws<InvalidOperationException>(() => _context.Render<FlDialog>(p => p
            .Add(c => c.Title, "Delete?").Add(c => c.Alert, true).Add(c => c.AdditionalAttributes, Id("x")).AddChildContent("Body"))).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ADialogThatRequiresAnActionHasNoCloseButtonAndNoNativeDismissal()
    {
        Static();
        var cut = _context.Render<FlDialog>(p => p.Add(c => c.Title, "Copy your new API key").Add(c => c.RequireAction, true)
            .Add(c => c.Description, "It is shown once.").Add(c => c.AdditionalAttributes, Id("key"))
            .Add(c => c.Footer, "<button command=\"close\" commandfor=\"key\">Done</button>"));

        var dialog = cut.Find("dialog");
        Assert.Equal("none", dialog.GetAttribute("closedby"));
        Assert.False(dialog.HasAttribute("role"));
        Assert.Empty(cut.FindAll(".fl-dialog__close"));
        Assert.Equal(["h2"], cut.Find(".fl-dialog__header").Children.Select(c => c.LocalName));
        Assert.Equal("Done", cut.Find("footer.fl-dialog__footer > button").TextContent);

        // The same dialog without the requirement is an ordinary one again.
        cut.Render(p => p.Add(c => c.RequireAction, false));
        Assert.Equal("any", cut.Find("dialog").GetAttribute("closedby"));
        Assert.Single(cut.FindAll(".fl-dialog__close"));
    }

    [Fact]
    public void AnAlertDialogThatRequiresAnActionKeepsItsRoleAndLosesEscape()
    {
        Static();
        var cut = _context.Render<FlDialog>(p => p.Add(c => c.Title, "Stop publishing?").Add(c => c.Alert, true).Add(c => c.RequireAction, true)
            .Add(c => c.Description, "Entries already published stay published.").Add(c => c.AdditionalAttributes, Id("stop"))
            .Add(c => c.Footer, "<button command=\"close\" commandfor=\"stop\">Keep publishing</button>"));

        var dialog = cut.Find("dialog");
        Assert.Equal("alertdialog", dialog.GetAttribute("role"));
        Assert.Equal("none", dialog.GetAttribute("closedby"));
        Assert.Empty(cut.FindAll(".fl-dialog__close"));
    }

    [Fact]
    public void ADialogThatRequiresAnActionAndHasNoFooterIsADeadEndAndIsRefused()
    {
        Static();
        var error = Assert.Throws<InvalidOperationException>(() => _context.Render<FlDialog>(p => p.Add(c => c.Title, "Copy your new API key")
            .Add(c => c.RequireAction, true).Add(c => c.AdditionalAttributes, Id("key")).AddChildContent("<p>Key</p>")));
        Assert.Contains("Footer", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AHostCannotGiveADialogThatRequiresAnActionAnotherDismissal()
    {
        Static();
        var cut = _context.Render<FlDialog>(p => p.Add(c => c.Title, "Key").Add(c => c.RequireAction, true).AddChildContent("Body")
            .Add(c => c.AdditionalAttributes, new Dictionary<string, object> { ["id"] = "key", ["closedby"] = "any" })
            .Add(c => c.Footer, "<button>Done</button>"));

        Assert.Equal("none", cut.Find("dialog").GetAttribute("closedby"));
    }

    [Fact]
    public void AnAlertDialogMayBeDescribedByTheHostsOwnText()
    {
        Static();
        var cut = _context.Render<FlDialog>(p => p.Add(c => c.Title, "Delete?").Add(c => c.Alert, true)
            .Add(c => c.AdditionalAttributes, new Dictionary<string, object> { ["id"] = "x", ["aria-describedby"] = "x-text" })
            .AddChildContent("<p id=\"x-text\">Gone for good.</p>"));

        Assert.Equal("x-text", cut.Find("dialog").GetAttribute("aria-describedby"));
    }

    [Fact]
    public void TheModelOfTheServerIsRenderedForTheScriptToCarryOut()
    {
        Static();
        var cut = _context.Render<FlDialog>(p => p.Add(c => c.Title, "Files").Add(c => c.Open, true)
            .Add(c => c.AdditionalAttributes, Id("files")).AddChildContent("Body"));

        var dialog = cut.Find("dialog");
        Assert.Equal("1:0", dialog.GetAttribute("data-fl-overlay-open"));
        Assert.False(dialog.HasAttribute("open"));
    }

    // A prerender for an interactive mode is the markup that the first interactive render repeats.
    [Fact]
    public void AClosedDialogCarriesAStateOnlyWhereDotNetCanHearIt()
    {
        Static();
        var prerendered = _context.Render<FlDialog>(p => p.Add(c => c.Title, "Files").Add(c => c.AdditionalAttributes, Id("files"))
            .AddChildContent("Body").SetAssignedRenderMode(RenderMode.InteractiveServer));

        Assert.Equal("0:0", prerendered.Find("dialog").GetAttribute("data-fl-overlay-open"));
    }

    [Fact]
    public async Task ABoundHostThatKeepsItsValueRefusesAnOpening()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        int closed = 0;
        var cut = _context.Render<FlDialog>(p => p.Add(c => c.Title, "Files").Add(c => c.OpenChanged, _ => { })
            .Add(c => c.OnClose, () => closed++).Add(c => c.AdditionalAttributes, Id("files")).AddChildContent("Body"));
        var dialog = cut.Find("dialog");

        Assert.Equal("0:0", dialog.GetAttribute("data-fl-overlay-open"));
        await dialog.TriggerEventAsync("onfloverlaytoggle", Request(1, true));

        Assert.Equal("0:1", dialog.GetAttribute("data-fl-overlay-open"));
        Assert.Equal(0, closed);
    }

    [Fact]
    public async Task ABoundDialogNotifiesOncePerToggleAndLeavesOpenToTheHost()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        List<bool> changes = [];
        int closed = 0;
        var cut = _context.Render<FlDialog>(p => p.Add(c => c.Title, "Files").Add(c => c.Open, true)
            .Add(c => c.OpenChanged, changes.Add).Add(c => c.OnClose, () => closed++)
            .Add(c => c.AdditionalAttributes, Id("files")).AddChildContent("Body"));
        var dialog = cut.Find("dialog");

        Assert.Empty(changes);
        await dialog.TriggerEventAsync("onfloverlaytoggle", Request(1, false));
        await dialog.TriggerEventAsync("onfloverlaytoggle", Request(1, false));
        // The host kept its value, so the model still says open and the script shows the dialog again.
        Assert.Equal("1:1", dialog.GetAttribute("data-fl-overlay-open"));
        await dialog.TriggerEventAsync("onfloverlaytoggle", Request(2, true));

        Assert.Equal([false, true], changes);
        Assert.Equal(1, closed);
        Assert.Equal("1:2", dialog.GetAttribute("data-fl-overlay-open"));

        cut.Render(p => p.Add(c => c.Open, false));
        Assert.Equal("0:2", dialog.GetAttribute("data-fl-overlay-open"));
        Assert.Equal(1, closed);
    }

    [Fact]
    public async Task WithNoBindingTheModelFollowsThePageUntilTheHostChangesOpen()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        int closed = 0;
        var cut = _context.Render<FlDialog>(p => p.Add(c => c.Title, "Files").Add(c => c.OnClose, () => closed++)
            .Add(c => c.AdditionalAttributes, Id("files")).AddChildContent("Body"));
        var dialog = cut.Find("dialog");

        await dialog.TriggerEventAsync("onfloverlaytoggle", Request(1, true));
        Assert.Equal("1:1", dialog.GetAttribute("data-fl-overlay-open"));
        Assert.Equal(0, closed);
        // A render of the host that does not change Open leaves the state of the page alone.
        cut.Render(p => p.Add(c => c.Title, "Choose files"));
        Assert.Equal("1:1", dialog.GetAttribute("data-fl-overlay-open"));

        await dialog.TriggerEventAsync("onfloverlaytoggle", Request(2, false));
        Assert.Equal("0:2", dialog.GetAttribute("data-fl-overlay-open"));
        Assert.Equal(1, closed);

        cut.Render(p => p.Add(c => c.Open, true));
        Assert.Equal("1:2", dialog.GetAttribute("data-fl-overlay-open"));
        cut.Render(p => p.Add(c => c.Open, false));
        Assert.Equal("0:2", dialog.GetAttribute("data-fl-overlay-open"));
        Assert.Equal(1, closed);
    }

    [Fact]
    public async Task AHostThatAwaitsAnswersItsTogglesInTheOrderOfThePage()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        List<bool> changes = [];
        var first = new TaskCompletionSource();
        var cut = _context.Render<FlDialog>(p => p.Add(c => c.Title, "Files").Add(c => c.Open, true)
            .Add(c => c.OpenChanged, async open =>
            {
                changes.Add(open);
                if (changes.Count == 1)
                {
                    await first.Task;
                }
            })
            .Add(c => c.AdditionalAttributes, Id("files")).AddChildContent("Body"));
        var dialog = cut.Find("dialog");

        Task closing = dialog.TriggerEventAsync("onfloverlaytoggle", Request(1, false));
        Task opening = dialog.TriggerEventAsync("onfloverlaytoggle", Request(2, true));
        Assert.Equal([false], changes);
        Assert.Equal("1:0", dialog.GetAttribute("data-fl-overlay-open"));

        first.SetResult();
        await Task.WhenAll(closing, opening);
        Assert.Equal([false, true], changes);
        Assert.Equal("1:2", dialog.GetAttribute("data-fl-overlay-open"));
    }

    [Fact]
    public async Task AToggleThatCannotBeReadIsIgnored()
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        List<bool> changes = [];
        var cut = _context.Render<FlDialog>(p => p.Add(c => c.Title, "Files").Add(c => c.OpenChanged, changes.Add)
            .Add(c => c.AdditionalAttributes, Id("files")).AddChildContent("Body"));
        var dialog = cut.Find("dialog");

        await dialog.TriggerEventAsync("onfloverlaytoggle", new ChangeEventArgs { Value = "open" });
        await dialog.TriggerEventAsync("onfloverlaytoggle", new ChangeEventArgs { Value = JsonSerializer.SerializeToElement(new { sequence = "1", open = true }) });

        Assert.Empty(changes);
        Assert.Equal("0:0", dialog.GetAttribute("data-fl-overlay-open"));
    }

    private static ChangeEventArgs Request(long sequence, bool open) => new()
    {
        Value = JsonSerializer.SerializeToElement(new { sequence, open }),
    };

    public void Dispose() => _context.Dispose();

    private sealed class FrenchClose : IFlTextProvider
    {
        public string? GetText(FlText text) => text == FlText.Close ? "Fermer" : null;
    }
}
