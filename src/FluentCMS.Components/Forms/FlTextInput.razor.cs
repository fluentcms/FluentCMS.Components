using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace FluentCMS.Components;

public sealed partial class FlTextInput : IFlFieldControl
{
    [Parameter] public FlTextInputType Type { get; set; } = FlTextInputType.Text;
    [Parameter] public FlSize Size { get; set; } = FlSize.Medium;
    [Parameter] public FlIconDefinition? Icon { get; set; }
    [Parameter] public string? Prefix { get; set; }
    [Parameter] public string? Suffix { get; set; }
    [Parameter] public bool Clearable { get; set; }
    [Parameter] public bool Copyable { get; set; }
    [Parameter] public bool Secret { get; set; }
    [Parameter] public bool Mono { get; set; }
    [Parameter] public bool ReadOnly { get; set; }
    [Parameter] public bool Disabled { get; set; }
    [Parameter] public int? MaxLength { get; set; }
    [Parameter] public int? AdvisoryMaxLength { get; set; }
    [Parameter] public bool UpdateOnInput { get; set; }
    [Parameter] public RenderFragment? Actions { get; set; }

    [CascadingParameter] private FlFieldContext? Field { get; set; }
    [Inject] private IServiceProvider Services { get; set; } = default!;

    // class goes on the box; the rest of the host's attributes go on the native input.
    private static readonly HashSet<string> OwnedAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "id", "name", "type", "value", "readonly", "disabled", "required", "maxlength", "aria-invalid", "aria-describedby",
        "onchange", "oninput", "data-fl-live",
    };

    private readonly FlFieldBinding _binding;
    private int? _typed;
    private string? _lastValue;

    public FlTextInput() => _binding = new FlFieldBinding(this);

    string? IFlFieldControl.Id => _binding.Id;
    FieldIdentifier IFlFieldControl.FieldIdentifier => FieldIdentifier;
    int? IFlFieldControl.MaxLength => AdvisoryMaxLength ?? MaxLength;
    int IFlFieldControl.Length => _typed ?? CurrentValueAsString?.Length ?? 0;
    string? IFlFieldControl.GroupRole => null;
    void IFlFieldControl.FieldChanged() => _binding.Refresh(StateHasChanged);

    private string? NameAttribute => string.IsNullOrEmpty(NameAttributeValue) ? null : NameAttributeValue;

    private string NativeType => Type switch
    {
        FlTextInputType.Email => "email",
        FlTextInputType.Url => "url",
        FlTextInputType.Tel => "tel",
        FlTextInputType.Password => "password",
        FlTextInputType.Search => "search",
        _ => "text",
    };

    private string BoxClass
    {
        get
        {
            string classes = "fl-input" + Size switch { FlSize.Small => " fl-input--s", FlSize.Large => " fl-input--l", _ => "" };
            if (Mono)
            {
                classes += " fl-input--mono";
            }
            if (Type == FlTextInputType.Search)
            {
                classes += " fl-search-field";
            }
            return FlFieldBinding.WithHostClass(classes, AdditionalAttributes);
        }
    }

    private string ControlClass => FlFieldBinding.WithValidationClass(
        Type == FlTextInputType.Search ? "fl-input__control fl-search-field__control" : "fl-input__control", EditContext, FieldIdentifier);

    private string ClearClass => Type == FlTextInputType.Search ? "fl-input__action fl-search-field__clear" : "fl-input__action";

    private IEnumerable<KeyValuePair<string, object>>? ControlAttributes => FlFieldBinding.Except(AdditionalAttributes, OwnedAttributes);

    private bool IsRequired => _binding.IsRequired(AdditionalAttributes);

    private string? AriaInvalid => _binding.AriaInvalid(EditContext, FieldIdentifier, AdditionalAttributes);

    private string? DescribedBy => _binding.DescribedBy(AdditionalAttributes);

    // Typing updates the counter of an interactive field before the value is committed on change.
    private EventCallback<ChangeEventArgs> InputHandler => _binding.InSingleField && (AdvisoryMaxLength ?? MaxLength) is not null
        ? EventCallback.Factory.Create<ChangeEventArgs>(this, OnInput)
        : default;

    private ElementReference _element;
    public ValueTask<bool> FocusAsync(bool preventScroll = false) => FlFocus.FocusAsync(RendererInfo.IsInteractive, !Disabled, _element, preventScroll);

    protected override void OnParametersSet()
    {
        AdditionalAttributes = FlFieldBinding.WithCanonicalName(AdditionalAttributes);
        if (Icon is not null && Prefix is not null)
        {
            throw new InvalidOperationException("FlTextInput takes an Icon or a Prefix at its start, not both.");
        }

        if (Secret && (!ReadOnly || Type == FlTextInputType.Password))
        {
            throw new InvalidOperationException("FlTextInput hides a Secret that is ReadOnly and not of the Password type.");
        }

        if (AdvisoryMaxLength < 0 || (AdvisoryMaxLength is { } advisory && MaxLength is { } hard && advisory > hard))
        {
            throw new InvalidOperationException("FlTextInput needs an AdvisoryMaxLength of 0 or more, and no larger than MaxLength.");
        }

        if (!string.Equals(_lastValue, CurrentValueAsString, StringComparison.Ordinal))
        {
            _lastValue = CurrentValueAsString;
            _typed = null;
        }
        _binding.Update(Field, FieldIdentifier, AdditionalAttributes, Services);
    }

    // The value is already current, so only the field's counter needs to hear about it.
    private void AfterInput()
    {
        _typed = null;
        _binding.Changed();
    }

    private void OnInput(ChangeEventArgs args)
    {
        _typed = args.Value?.ToString()?.Length ?? 0;
        _binding.Changed();
    }

    private void OnCopy(ChangeEventArgs args) => FlCopyAction.Announce(Services, args);

    protected override bool TryParseValueFromString(string? value, out string? result, [NotNullWhen(false)] out string? validationErrorMessage)
    {
        result = value;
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
