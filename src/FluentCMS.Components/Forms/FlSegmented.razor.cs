using System.Diagnostics.CodeAnalysis;
using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;

namespace FluentCMS.Components;

// A radio group drawn as one bordered box. The radios are native and share one name, so the browser owns
// Tab into the chosen item, the arrow keys, skipping disabled items, and posting exactly one value.
public sealed partial class FlSegmented : IFlFieldControl
{
    [Parameter, EditorRequired] public IReadOnlyList<FlSegmentedOption> Options { get; set; } = [];
    [Parameter] public FlSize Size { get; set; } = FlSize.Medium;
    [Parameter] public bool IconOnly { get; set; }
    [Parameter] public bool Block { get; set; }
    [Parameter] public bool Disabled { get; set; }

    [CascadingParameter] private FlFieldContext? Field { get; set; }
    [Inject] private IServiceProvider Services { get; set; } = default!;

    // The group's role, name and state are the component's; in a field they move to the field.
    private static readonly HashSet<string> OwnedAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "id", "name", "role", "required", "aria-label", "aria-labelledby", "aria-describedby", "aria-required", "aria-invalid",
    };

    private readonly FlFieldBinding _binding;
    private FlSegmentedOption? _firstEnabled;
    private bool _checkedMarker;
    private readonly Dictionary<string, ElementReference> _elements = [];

    public FlSegmented() => _binding = new FlFieldBinding(this);

    string? IFlFieldControl.Id => _binding.Id;
    FieldIdentifier IFlFieldControl.FieldIdentifier => FieldIdentifier;
    int? IFlFieldControl.MaxLength => null;
    int IFlFieldControl.Length => 0;
    string? IFlFieldControl.GroupRole => "radiogroup";
    void IFlFieldControl.FieldChanged() => _binding.Refresh(StateHasChanged);
    // In a field the field is the group: it carries the host's description and the required state of the radios.
    string? IFlFieldControl.GroupDescription => FlFieldBinding.HostValue(AdditionalAttributes, "aria-describedby")?.ToString();
    bool? IFlFieldControl.GroupRequired => Required;

    private bool Standalone => Field is null;

    // The framework's name, or the host's; where the framework gives none (WebAssembly outside a form that
    // asks for field names), one derived from the group id keeps the radios exclusive.
    private string RadioName => string.IsNullOrEmpty(NameAttributeValue) ? $"__fl_radio_{_binding.Id}" : NameAttributeValue;

    private bool Required => _firstEnabled is not null && _binding.IsRequired(AdditionalAttributes);

    private string GroupClass
    {
        get
        {
            string classes = "fl-segmented" + Size switch { FlSize.Small => " fl-segmented--s", FlSize.Large => " fl-segmented--l", _ => "" };
            if (IconOnly)
            {
                classes += " fl-segmented--icon";
            }
            if (Block)
            {
                classes += " fl-segmented--block";
            }
            return FlFieldBinding.WithHostClass(classes, AdditionalAttributes);
        }
    }

    private IEnumerable<KeyValuePair<string, object>>? GroupAttributes => FlFieldBinding.Except(AdditionalAttributes, OwnedAttributes);

    private object? StandaloneAttribute(string name) => Standalone ? FlFieldBinding.HostValue(AdditionalAttributes, name) : null;

    private string? StandaloneDescribedBy => Standalone ? FlIdRefs.Merge([], FlFieldBinding.HostValue(AdditionalAttributes, "aria-describedby")) : null;

    private string? StandaloneInvalid => Standalone ? _binding.AriaInvalid(EditContext, FieldIdentifier, AdditionalAttributes) : null;

    // Ids come from the value, not the position, so a reordered list keeps them.
    private string OptionId(FlSegmentedOption option) => $"{_binding.Id}__choice-{Convert.ToHexStringLower(Encoding.UTF8.GetBytes(option.Value))}";

    private static string IconOnlyName(FlSegmentedOption option)
    {
        string name = string.IsNullOrWhiteSpace(option.HiddenText) ? option.Label : $"{option.Label} {option.HiddenText}";
        return option.Count is { } count ? $"{name} {count}" : name;
    }

    public ValueTask<bool> FocusAsync(bool preventScroll = false)
    {
        FlSegmentedOption? target = Options.FirstOrDefault(option => option.Value == Value && !Disabled && !option.Disabled) ?? _firstEnabled;
        ElementReference? element = target is not null && _elements.TryGetValue(target.Value, out ElementReference found) ? found : null;
        return FlFocus.FocusAsync(RendererInfo.IsInteractive, element is not null, element, preventScroll);
    }

    protected override void OnParametersSet()
    {
        AdditionalAttributes = FlFieldBinding.WithCanonicalName(AdditionalAttributes);
        ArgumentNullException.ThrowIfNull(Options);
        var values = new HashSet<string>(StringComparer.Ordinal);
        foreach (FlSegmentedOption option in Options)
        {
            if (string.IsNullOrEmpty(option.Value) || !values.Add(option.Value) || string.IsNullOrWhiteSpace(option.Label))
            {
                throw new InvalidOperationException("FlSegmented requires unique, nonempty option values and nonblank labels.");
            }
            if (IconOnly && option.Icon is null)
            {
                throw new InvalidOperationException("FlSegmented with IconOnly requires an Icon on every option.");
            }
        }
        _firstEnabled = Disabled ? null : Options.FirstOrDefault(option => !option.Disabled);

        string? ariaLabel = FlFieldBinding.HostValue(AdditionalAttributes, "aria-label")?.ToString();
        string? labelledBy = FlFieldBinding.HostValue(AdditionalAttributes, "aria-labelledby")?.ToString();
        string? groupName = !string.IsNullOrWhiteSpace(ariaLabel) ? ariaLabel : !string.IsNullOrWhiteSpace(labelledBy) ? labelledBy : null;
        if (Field is null && groupName is null)
        {
            throw new InvalidOperationException("A FlSegmented outside a FlField needs a nonblank aria-label or aria-labelledby.");
        }
        _binding.Update(Field, FieldIdentifier, AdditionalAttributes, Services, groupName);
    }

    private RenderFragment Radio(FlSegmentedOption option) => builder =>
    {
        builder.OpenElement(0, "input");
        builder.AddAttribute(1, "class", FlFieldBinding.WithValidationClass("fl-segmented__control", EditContext, FieldIdentifier));
        builder.AddAttribute(2, "type", "radio");
        builder.AddAttribute(3, "id", OptionId(option));
        builder.AddAttribute(4, "name", RadioName);
        builder.AddAttribute(5, "value", option.Value);
        builder.AddAttribute(6, "form", FlFieldBinding.FormOwner(AdditionalAttributes));
        builder.AddAttribute(7, "aria-label", IconOnly ? IconOnlyName(option) : null);
        builder.AddAttribute(8, "disabled", Disabled || option.Disabled);
        builder.AddAttribute(9, "required", Required && ReferenceEquals(option, _firstEnabled));
        // The browser unchecks a sibling without telling .NET. As InputRadio does, give the checked radio a
        // changing value so a host that keeps or changes the selection is written back to the page.
        builder.AddAttribute(10, "checked", Value == option.Value ? MarkChecked() : null);
        builder.AddAttribute(11, "onchange", EventCallback.Factory.CreateBinder<string?>(this, value => CurrentValueAsString = value, CurrentValueAsString));
        builder.SetUpdatesAttributeName("checked");
        builder.AddElementReferenceCapture(12, element => _elements[option.Value] = element);
        builder.CloseElement();
    };

    private string MarkChecked()
    {
        _checkedMarker = !_checkedMarker;
        return _checkedMarker ? "checked" : "";
    }

    protected override bool TryParseValueFromString(string? value, out string? result, [NotNullWhen(false)] out string? validationErrorMessage)
    {
        result = string.IsNullOrEmpty(value) ? null : value;
        validationErrorMessage = null;
        return true;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _binding.Dispose(Services);
        }
        base.Dispose(disposing);
    }
}
