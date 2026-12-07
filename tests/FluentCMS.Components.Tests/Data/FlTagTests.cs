using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace FluentCMS.Components.Tests.Data;

public sealed class FlTagTests : IDisposable
{
    private readonly BunitContext _context = new();

    [Fact]
    public void PlainTagIsUsefulStaticTextWithNoButton()
    {
        var cut = _context.Render<FlTag>(p => p.Add(t => t.Text, "Design"));

        cut.MarkupMatches("""<span class="fl-tag"><span class="fl-tag__label" dir="auto">Design</span></span>""");
        Assert.Empty(cut.FindAll("button"));
    }

    [Fact]
    public void InAListTheTagIsAnLiAndKeepsItsHostAttributes()
    {
        var host = new Dictionary<string, object> { ["CLASS"] = "extra", ["id"] = "tag-design", ["data-x"] = "1" };
        var cut = _context.Render<FlTag>(p => p.Add(t => t.Text, "Design").Add(t => t.InList, true).Add(t => t.AdditionalAttributes, host));

        var tag = cut.Find("li#tag-design[data-x='1']");
        Assert.Equal("fl-tag extra", tag.ClassName);
        Assert.Equal(3, host.Count);
    }

    [Fact]
    public void IconComesFirstAsADecorativeDrawing()
    {
        var cut = _context.Render<FlTag>(p => p.Add(t => t.Text, "Finance").Add(t => t.Icon, FlIcons.Tag));

        var tag = cut.Find(".fl-tag");
        Assert.Equal("svg", tag.FirstElementChild!.LocalName);
        Assert.Equal("true", tag.FirstElementChild.GetAttribute("aria-hidden"));
    }

    [Fact]
    public void RemoveIsANativeTypedButtonNamedWithTheValue()
    {
        var calls = 0;
        var cut = _context.Render<FlTag>(p => p.Add(t => t.Text, "Design").Add(t => t.Removable, true)
            .Add(t => t.OnRemove, () => calls++));

        var button = cut.Find("span.fl-tag > button.fl-tag__remove[type='button']");
        Assert.Equal("Remove Design", button.GetAttribute("aria-label"));
        Assert.Equal("true", button.FirstElementChild!.GetAttribute("aria-hidden"));
        Assert.Contains("fl-icon--s", button.FirstElementChild.ClassName, StringComparison.Ordinal);
        Assert.Empty(button.TextContent);
        button.Click();
        Assert.Equal(1, calls);
    }

    [Fact]
    public void RemoveNameIsLocalizedByTheHostButTheValueIsNotTranslated()
    {
        _context.Services.AddSingleton<IFlTextProvider>(new FrenchProvider());
        var cut = _context.Render<FlTag>(p => p.Add(t => t.Text, "Design").Add(t => t.Removable, true).Add(t => t.OnRemove, () => { }));

        Assert.Equal("Supprimer Design", cut.Find("button").GetAttribute("aria-label"));
        Assert.Equal("Design", cut.Find(".fl-tag__label").TextContent);
    }

    [Fact]
    public void RemoveLabelOverridesTheLibraryName()
    {
        var cut = _context.Render<FlTag>(p => p.Add(t => t.Text, "Design").Add(t => t.Removable, true)
            .Add(t => t.OnRemove, () => { }).Add(t => t.RemoveLabel, "Quitar Design"));

        Assert.Equal("Quitar Design", cut.Find("button").GetAttribute("aria-label"));
    }

    [Fact]
    public void DisabledRemoveIsANativeDisabledButtonThatDoesNotRun()
    {
        var calls = 0;
        var cut = _context.Render<FlTag>(p => p.Add(t => t.Text, "Locked").Add(t => t.Removable, true)
            .Add(t => t.Disabled, true).Add(t => t.OnRemove, () => calls++));

        var button = cut.Find("button.fl-tag__remove");
        Assert.True(button.HasAttribute("disabled"));
        Assert.Equal("Remove Locked", button.GetAttribute("aria-label"));
        // No handler is attached at all, so even a click dispatched by script cannot remove it.
        Assert.Throws<MissingEventHandlerException>(() => button.Click());
        Assert.Equal(0, calls);
    }

    [Fact]
    public void StaticRemovalIsASubmitButtonThatCarriesTheHostsFormFields()
    {
        var fields = new Dictionary<string, object> { ["name"] = "remove", ["value"] = "design", ["TYPE"] = "button", ["aria-label"] = "x", ["form"] = "tags" };
        var cut = _context.Render<FlTag>(p => p.Add(t => t.Text, "Design").Add(t => t.Removable, true)
            .Add(t => t.RemoveSubmit, true).Add(t => t.RemoveAttributes, fields));

        var button = cut.Find("button.fl-tag__remove");
        Assert.Equal("submit", button.GetAttribute("type"));
        Assert.Equal("remove", button.GetAttribute("name"));
        Assert.Equal("design", button.GetAttribute("value"));
        Assert.Equal("tags", button.GetAttribute("form"));
        Assert.Equal("Remove Design", button.GetAttribute("aria-label"));
        Assert.Equal(5, fields.Count);
    }

    [Fact]
    public void ARemovableTagWithNoWayToRemoveWouldBeAnInertButtonAndIsRejected()
    {
        var error = Assert.Throws<InvalidOperationException>(() => _context.Render<FlTag>(p => p
            .Add(t => t.Text, "Design").Add(t => t.Removable, true)));
        Assert.Contains("OnRemove", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void OnRemoveAndRemoveSubmitAreAlternatives()
    {
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlTag>(p => p.Add(t => t.Text, "Design").Add(t => t.Removable, true)
            .Add(t => t.RemoveSubmit, true).Add(t => t.OnRemove, () => { })));
    }

    [Theory]
    [InlineData("OnRemove")]
    [InlineData("RemoveSubmit")]
    [InlineData("RemoveLabel")]
    [InlineData("Disabled")]
    [InlineData("RemoveAttributes")]
    public void RemovalParametersWithoutRemovableAreRejected(string parameter)
    {
        var error = Assert.Throws<InvalidOperationException>(() => _context.Render<FlTag>(p =>
        {
            p.Add(t => t.Text, "Design");
            switch (parameter)
            {
                case "OnRemove": p.Add(t => t.OnRemove, () => { }); break;
                case "RemoveSubmit": p.Add(t => t.RemoveSubmit, true); break;
                case "RemoveLabel": p.Add(t => t.RemoveLabel, "x"); break;
                case "Disabled": p.Add(t => t.Disabled, true); break;
                default: p.Add(t => t.RemoveAttributes, new Dictionary<string, object> { ["name"] = "x" }); break;
            }
        }));
        Assert.Contains(parameter, error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ATagNeedsText(string text)
    {
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlTag>(p => p.Add(t => t.Text, text)));
    }

    [Fact]
    public void ABlankRemoveLabelIsRejected()
    {
        Assert.Throws<InvalidOperationException>(() => _context.Render<FlTag>(p => p.Add(t => t.Text, "Design").Add(t => t.Removable, true)
            .Add(t => t.OnRemove, () => { }).Add(t => t.RemoveLabel, "  ")));
    }

    [Fact]
    public void TheRemoveButtonCarriesNoAttributeBeyondItsOwnAndTheFrameworksElementReferenceMarker()
    {
        var cut = _context.Render<FlTag>(p => p.Add(t => t.Text, "Design").Add(t => t.Removable, true).Add(t => t.OnRemove, () => { }));

        string[] names = [.. cut.Find("button").Attributes.Select(attribute => attribute.Name)];
        // The marker is the only attribute that Blazor adds in an interactive render for a captured reference.
        Assert.Single(names, name => name.Equals("blazor:elementreference", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(["aria-label", "class", "type"], names.Where(name => !name.StartsWith("blazor:", StringComparison.Ordinal)).Order());
    }
    [Fact]
    public void ADisabledTagIsMarkedDisabledAndAnEnabledOneIsNot()
    {
        var disabled = _context.Render<FlTag>(p => p.Add(t => t.Text, "Locked").Add(t => t.Removable, true).Add(t => t.Disabled, true).Add(t => t.OnRemove, () => { }));
        Assert.Equal("true", disabled.Find(".fl-tag").GetAttribute("aria-disabled"));
        var enabled = _context.Render<FlTag>(p => p.Add(t => t.Text, "Design").Add(t => t.Removable, true).Add(t => t.OnRemove, () => { }));
        Assert.False(enabled.Find(".fl-tag").HasAttribute("aria-disabled"));
    }

    [Fact]
    public async Task FocusRemoveFocusesItsOwnButtonAndReportsFalseWhenThereIsNone()
    {
        _context.JSInterop.Mode = JSRuntimeMode.Loose;
        _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        var removable = _context.Render<FlTag>(p => p.Add(t => t.Text, "Design").Add(t => t.Removable, true).Add(t => t.OnRemove, () => { }));
        Assert.True(await removable.Instance.FocusRemoveAsync());
        Assert.Contains(_context.JSInterop.Invocations, i => i.Identifier == "Blazor._internal.domWrapper.focus");

        var plain = _context.Render<FlTag>(p => p.Add(t => t.Text, "Design"));
        Assert.False(await plain.Instance.FocusRemoveAsync());
    }

    public void Dispose() => _context.Dispose();

    private sealed class FrenchProvider : IFlTextProvider
    {
        public string? GetText(FlText text) => text == FlText.Remove ? "Supprimer {0}" : null;
    }
}
