using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.JSInterop;

namespace FluentCMS.Components.Tests.Forms;

// FocusAsync on the inputs and the button: which element it asks for, and when it answers false.
public sealed class FlFocusTests : IDisposable
{
    private const string Focus = "Blazor._internal.domWrapper.focus";
    private readonly BunitContext _context = new();
    private readonly Model _model = new();

    public FlFocusTests() => _context.JSInterop.Mode = JSRuntimeMode.Loose;

    public static TheoryData<string, string> Controls => new()
    {
        { "text", "input.fl-input__control" },
        { "area", "textarea" },
        { "select", "select" },
        { "checkbox", "input[type=checkbox]" },
        { "switch", "input[role=switch]" },
        { "radio", "input[type=radio]" },
        { "segmented", "input[type=radio]" },
        { "drop", "input[type=file]" },
        { "date", "input[type=date]" },
        { "time", "input[type=time]" },
        { "number", "input[type=number]" },
        { "combo", "input[role=combobox]" },
        { "button", "button" },
        { "link", "a" },
    };

    [Theory]
    [MemberData(nameof(Controls))]
    public async Task InAnInteractiveModeItFocusesTheNativeElement(string kind, string selector)
    {
        Interactive();
        var cut = _context.Render(Control(kind, disabled: false));
        Assert.True(await FocusAsync(cut, kind, preventScroll: true));

        var call = Assert.Single(_context.JSInterop.Invocations, invocation => invocation.Identifier == Focus);
        var target = Assert.IsType<ElementReference>(call.Arguments[0]);
        Assert.Equal(cut.Find(selector).GetAttribute("blazor:elementReference"), target.Id);
        Assert.Equal(true, call.Arguments[1]);
    }

    [Theory]
    [MemberData(nameof(Controls))]
    public async Task WithoutAnInteractiveModeItAnswersFalseAndAsksNothing(string kind, string selector)
    {
        _context.Renderer.SetRendererInfo(new RendererInfo("Static", false));
        var cut = _context.Render(Control(kind, disabled: false));
        Assert.NotEmpty(cut.FindAll(kind == "combo" ? "select" : selector));
        Assert.False(await FocusAsync(cut, kind));
        Assert.DoesNotContain(_context.JSInterop.Invocations, invocation => invocation.Identifier == Focus);
    }

    [Theory]
    [MemberData(nameof(Controls))]
    public async Task ADisabledControlAnswersFalse(string kind, string selector)
    {
        Interactive();
        var cut = _context.Render(Control(kind, disabled: true));
        Assert.NotNull(cut.Find(selector));
        Assert.False(await FocusAsync(cut, kind));
        Assert.DoesNotContain(_context.JSInterop.Invocations, invocation => invocation.Identifier == Focus);
    }

    [Fact]
    public async Task AGroupFocusesTheCheckedOptionElseTheFirstEnabledOne()
    {
        Interactive();
        foreach (string kind in new[] { "radio", "segmented" })
        {
            _model.Text = "b";
            var cut = _context.Render(Control(kind, disabled: false));
            Assert.True(await FocusAsync(cut, kind));
            var target = Assert.IsType<ElementReference>(_context.JSInterop.Invocations.Last(i => i.Identifier == Focus).Arguments[0]);
            Assert.Equal(cut.Find("input[value=b]").GetAttribute("blazor:elementReference"), target.Id);
            _model.Text = null;
            cut = _context.Render(Control(kind, disabled: false));
            Assert.True(await FocusAsync(cut, kind));
            target = Assert.IsType<ElementReference>(_context.JSInterop.Invocations.Last(i => i.Identifier == Focus).Arguments[0]);
            Assert.Equal(cut.Find("input[value=a]").GetAttribute("blazor:elementReference"), target.Id);
        }
    }

    [Fact]
    public async Task ABusyButtonKeepsItsFocus()
    {
        Interactive();
        var cut = _context.Render<FlButton>(p => p.Add(b => b.Busy, true).AddChildContent("Save"));
        Assert.True(await cut.InvokeAsync(() => cut.Instance.FocusAsync().AsTask()));
    }

    [Fact]
    public async Task AnElementThatLeftTheDocumentAnswersFalse()
    {
        Interactive();
        _context.JSInterop.SetupVoid(Focus, _ => true).SetException(new JSException("Unable to focus an invalid element."));
        var cut = _context.Render<FlButton>(p => p.AddChildContent("Archive"));
        Assert.False(await cut.InvokeAsync(() => cut.Instance.FocusAsync().AsTask()));
    }

    [Fact]
    public void ARenderAsksForNoFocus()
    {
        Interactive();
        var cut = _context.Render<FlTextInput>(p => p.Add(i => i.Value, "a").Add(i => i.ValueExpression, () => _model.Text).AddUnmatched("aria-label", "Text"));
        cut.Render(p => p.Add(i => i.Value, "b").Add(i => i.Disabled, false));
        Assert.DoesNotContain(_context.JSInterop.Invocations, invocation => invocation.Identifier == Focus);
    }

    public void Dispose() => _context.Dispose();

    private void Interactive() => _context.Renderer.SetRendererInfo(new RendererInfo("Server", true));

    private static Task<bool> FocusAsync(IRenderedComponent<IComponent> cut, string kind, bool preventScroll = false) => cut.InvokeAsync(() => kind switch
    {
        "text" => cut.FindComponent<FlTextInput>().Instance.FocusAsync(preventScroll).AsTask(),
        "area" => cut.FindComponent<FlTextArea>().Instance.FocusAsync(preventScroll).AsTask(),
        "select" => cut.FindComponent<FlSelect>().Instance.FocusAsync(preventScroll).AsTask(),
        "checkbox" => cut.FindComponent<FlCheckbox>().Instance.FocusAsync(preventScroll).AsTask(),
        "switch" => cut.FindComponent<FlSwitch>().Instance.FocusAsync(preventScroll).AsTask(),
        "radio" => cut.FindComponent<FlRadioGroup>().Instance.FocusAsync(preventScroll).AsTask(),
        "segmented" => cut.FindComponent<FlSegmented>().Instance.FocusAsync(preventScroll).AsTask(),
        "drop" => cut.FindComponent<FlFileDropZone>().Instance.FocusAsync(preventScroll).AsTask(),
        "date" => cut.FindComponent<FlDateInput<DateOnly?>>().Instance.FocusAsync(preventScroll).AsTask(),
        "time" => cut.FindComponent<FlTimeInput<TimeOnly?>>().Instance.FocusAsync(preventScroll).AsTask(),
        "number" => cut.FindComponent<FlNumberInput<int>>().Instance.FocusAsync(preventScroll).AsTask(),
        "combo" => cut.FindComponent<FlCombobox<string>>().Instance.FocusAsync(preventScroll).AsTask(),
        _ => cut.FindComponent<FlButton>().Instance.FocusAsync(preventScroll).AsTask(),
    });

    private RenderFragment Control(string kind, bool disabled) => builder =>
    {
        switch (kind)
        {
            case "text": Input<FlTextInput, string?>(builder, () => _model.Text, disabled); break;
            case "area": Input<FlTextArea, string?>(builder, () => _model.Text, disabled); break;
            case "select":
                Input<FlSelect, string?>(builder, () => _model.Text, disabled,
                    ("Options", new FlSelectOption[] { new("a", "A"), new("b", "B") }));
                break;
            case "checkbox": Input<FlCheckbox, bool>(builder, () => _model.Flag, disabled, ("Label", "Flag")); break;
            case "switch": Input<FlSwitch, bool>(builder, () => _model.Flag, disabled, ("Label", "Flag")); break;
            case "radio":
                Input<FlRadioGroup, string?>(builder, () => _model.Text, disabled,
                    ("Options", new FlRadioOption[] { new("a", "A"), new("b", "B") }));
                break;
            case "segmented":
                Input<FlSegmented, string?>(builder, () => _model.Text, disabled,
                    ("Options", new FlSegmentedOption[] { new("a", "A"), new("b", "B") }));
                break;
            case "drop": Input<FlFileDropZone, IReadOnlyList<FlFile>>(builder, () => _model.Files, disabled); break;
            case "date": Input<FlDateInput<DateOnly?>, DateOnly?>(builder, () => _model.Date, disabled); break;
            case "time": Input<FlTimeInput<TimeOnly?>, TimeOnly?>(builder, () => _model.Time, disabled); break;
            case "number": Input<FlNumberInput<int>, int>(builder, () => _model.Number, disabled); break;
            case "combo":
                Input<FlCombobox<string>, string>(builder, () => _model.Choice, disabled,
                    ("Options", new FlComboboxOption[] { new("a", "A"), new("b", "B") }));
                break;
            default:
                builder.OpenComponent<FlButton>(0);
                builder.AddComponentParameter(1, nameof(FlButton.Disabled), disabled);
                if (kind == "link")
                {
                    builder.AddComponentParameter(2, nameof(FlButton.Href), "help");
                }
                builder.AddComponentParameter(3, nameof(FlButton.ChildContent), (RenderFragment)(b => b.AddContent(0, "Help")));
                builder.CloseComponent();
                break;
        }
    };

    private static void Input<TComponent, TValue>(RenderTreeBuilder builder, Expression<Func<TValue>> expression, bool disabled,
        params (string Name, object Value)[] extra) where TComponent : IComponent
    {
        builder.OpenComponent<TComponent>(0);
        builder.AddComponentParameter(1, "Value", expression.Compile()());
        builder.AddComponentParameter(2, "ValueExpression", expression);
        builder.AddComponentParameter(3, "Disabled", disabled);
        foreach ((string name, object value) in extra)
        {
            builder.AddComponentParameter(4, name, value);
        }
        builder.AddAttribute(5, "aria-label", "Control");
        builder.CloseComponent();
    }

    internal sealed class Model
    {
        public string? Text { get; set; }
        public bool Flag { get; set; }
        public DateOnly? Date { get; set; }
        public TimeOnly? Time { get; set; }
        public int Number { get; set; }
        public string Choice { get; set; } = "";
        public IReadOnlyList<FlFile> Files { get; set; } = [];
    }
}
