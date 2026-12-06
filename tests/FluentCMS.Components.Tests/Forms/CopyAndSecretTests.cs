using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace FluentCMS.Components.Tests.Forms;

public sealed class CopyAndSecretTests : IDisposable
{
    private const string Key = "cs-2b7e-91d4";
    private readonly BunitContext _context = new();
    private readonly Announcements _toasts = new();
    private string? Sample { get; set; }

    private bool _interactive;

    public CopyAndSecretTests() => _context.Services.AddSingleton<IFlToastService>(_toasts);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SecretAndCopyAreNamedButtonsAfterTheValueWithAMaskThatSaysTheValueIsHidden(bool multiline)
    {
        _context.Services.AddSingleton<IFlTextProvider>(new FrenchTexts());
        var cut = multiline ? (IRenderedComponent<IComponent>)RenderArea(secret: true) : (IRenderedComponent<IComponent>)RenderInput(secret: true);

        string box = multiline ? "div.fl-textarea-box" : "span.fl-input";
        string actions = multiline ? $"{box} > span.fl-textarea-box__actions >" : $"{box} >";
        Assert.Equal(Key, cut.Find($"{box} > {(multiline ? "textarea" : "input")}").GetAttribute("value") ?? cut.Find("textarea").TextContent);

        var mask = cut.Find($"{box} > span.{(multiline ? "fl-textarea-box__mask" : "fl-input__mask")}");
        Assert.Equal("true", mask.Children[0].GetAttribute("aria-hidden"));
        Assert.DoesNotContain(Key, mask.TextContent, StringComparison.Ordinal);
        Assert.Equal("fl-visually-hidden", mask.Children[1].ClassName);
        Assert.Equal("La valeur est masquée.", mask.Children[1].TextContent);

        Assert.Collection(cut.FindAll($"{actions} button"),
            show =>
            {
                Assert.Equal("button", show.GetAttribute("type"));
                Assert.Equal("Afficher la valeur", show.GetAttribute("aria-label"));
                Assert.Equal("false", show.GetAttribute("aria-pressed"));
                Assert.True(show.HasAttribute("data-fl-secret"));
            },
            copy =>
            {
                Assert.Equal("button", copy.GetAttribute("type"));
                Assert.Equal("Copier", copy.GetAttribute("aria-label"));
                Assert.Equal("Copié", copy.GetAttribute("data-fl-copied-text"));
                Assert.Equal("", copy.GetAttribute("data-fl-copy"));
                Assert.False(copy.HasAttribute("aria-pressed"));
                Assert.NotNull(copy.QuerySelector("svg.fl-copy__icon[aria-hidden='true']"));
                Assert.NotNull(copy.QuerySelector("svg.fl-copy__done[aria-hidden='true']"));
            });
    }

    [Fact]
    public void WithoutCopyOrSecretTheTextAreaHasNoBoxAndTheInputNoButtons()
    {
        Assert.Empty(RenderArea(secret: false, copyable: false).FindAll(".fl-textarea-box"));
        Assert.Empty(RenderInput(secret: false, copyable: false).FindAll("button"));
        Assert.Empty(RenderArea(secret: false).FindAll(".fl-textarea-box__mask, [data-fl-secret]"));
    }

    [Fact]
    public void DisabledDisablesBothButtons()
    {
        var cut = Render<FlTextInput>(p => p.Add(i => i.Value, Key).Add(i => i.ValueExpression, () => Sample).Add(i => i.ReadOnly, true).Add(i => i.Secret, true)
            .Add(i => i.Copyable, true).Add(i => i.Disabled, true).AddUnmatched("aria-label", "Key"));
        Assert.All(cut.FindAll("button"), button => Assert.True(button.HasAttribute("disabled")));
    }

    [Theory]
    [InlineData(true, "copied", "Copied")]
    [InlineData(false, "refused", "Could not copy. Select the value and copy it by hand.")]
    public async Task AnInteractiveCopyAnnouncesItsResultThroughTheToastRegion(bool multiline, string result, string words)
    {
        _interactive = true;
        var cut = multiline ? (IRenderedComponent<IComponent>)RenderArea(secret: false) : (IRenderedComponent<IComponent>)RenderInput(secret: false);

        var copy = cut.Find("button[data-fl-copy]");
        Assert.Equal("announce", copy.GetAttribute("data-fl-copy"));
        await copy.TriggerEventAsync("onflcopy", new ChangeEventArgs { Value = result });

        Assert.Equal([(words, false)], _toasts.Said);
    }

    [Fact]
    public void ASecretMustBeReadOnlyAndNotAPassword()
    {
        Assert.Contains("ReadOnly", Assert.Throws<InvalidOperationException>(() => Render<FlTextInput>(p => p.Add(i => i.Value, Key).Add(i => i.ValueExpression, () => Sample)
            .Add(i => i.Secret, true).AddUnmatched("aria-label", "Key"))).Message, StringComparison.Ordinal);
        Assert.Contains("Password", Assert.Throws<InvalidOperationException>(() => Render<FlTextInput>(p => p.Add(i => i.Value, Key).Add(i => i.ValueExpression, () => Sample)
            .Add(i => i.Secret, true).Add(i => i.ReadOnly, true).Add(i => i.Type, FlTextInputType.Password).AddUnmatched("aria-label", "Key"))).Message,
            StringComparison.Ordinal);
        Assert.Contains("ReadOnly", Assert.Throws<InvalidOperationException>(() => Render<FlTextArea>(p => p.Add(t => t.Value, Key).Add(t => t.ValueExpression, () => Sample)
            .Add(t => t.Secret, true).AddUnmatched("aria-label", "Codes"))).Message, StringComparison.Ordinal);
    }

    public void Dispose() => _context.Dispose();

    private IRenderedComponent<T> Render<T>(Action<ComponentParameterCollectionBuilder<T>> parameters) where T : IComponent
    {
        _context.Renderer.SetRendererInfo(_interactive ? new RendererInfo("Server", true) : new RendererInfo("Static", false));
        return _context.Render(parameters);
    }

    private IRenderedComponent<FlTextInput> RenderInput(bool secret, bool copyable = true) =>
        Render<FlTextInput>(p => p.Add(i => i.Value, Key).Add(i => i.ValueExpression, () => Sample).Add(i => i.ReadOnly, true).Add(i => i.Mono, true)
            .Add(i => i.Secret, secret).Add(i => i.Copyable, copyable).AddUnmatched("aria-label", "Key"));

    private IRenderedComponent<FlTextArea> RenderArea(bool secret, bool copyable = true) =>
        Render<FlTextArea>(p => p.Add(t => t.Value, Key).Add(t => t.ValueExpression, () => Sample).Add(t => t.ReadOnly, true)
            .Add(t => t.Secret, secret).Add(t => t.Copyable, copyable).AddUnmatched("aria-label", "Key"));

    private sealed class Announcements : IFlToastService
    {
        public List<(string, bool)> Said { get; } = [];
        public long Show(FlToastMessage message) => throw new InvalidOperationException();
        public bool Dismiss(long id) => throw new InvalidOperationException();

        public bool Announce(string message, bool assertive = false)
        {
            Said.Add((message, assertive));
            return true;
        }
    }

    private sealed class FrenchTexts : IFlTextProvider
    {
        public string? GetText(FlText text) => text switch
        {
            FlText.Copy => "Copier",
            FlText.Copied => "Copié",
            FlText.ShowValue => "Afficher la valeur",
            FlText.ValueHidden => "La valeur est masquée.",
            _ => null,
        };
    }
}
