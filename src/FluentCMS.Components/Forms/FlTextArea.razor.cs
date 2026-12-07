using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace FluentCMS.Components;

public sealed partial class FlTextArea : IFlFieldControl
{
    [Parameter] public int Rows { get; set; } = 3;
    [Parameter] public FlSize Size { get; set; } = FlSize.Medium;
    [Parameter] public bool AutoGrow { get; set; }
    [Parameter] public bool Mono { get; set; }
    [Parameter] public bool Copyable { get; set; }
    [Parameter] public bool Secret { get; set; }
    [Parameter] public bool ReadOnly { get; set; }
    [Parameter] public bool Disabled { get; set; }
    [Parameter] public int? MaxLength { get; set; }
    [Parameter] public int? AdvisoryMaxLength { get; set; }
    [Parameter] public bool UpdateOnInput { get; set; }

    [CascadingParameter] private FlFieldContext? Field { get; set; }
    [Inject] private IServiceProvider Services { get; set; } = default!;

    // The class is on the textarea itself, which has no box around it; the host's class joins it.
    private static readonly HashSet<string> OwnedAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "id", "name", "rows", "value", "readonly", "disabled", "required", "maxlength", "aria-invalid", "aria-describedby",
        "onchange", "oninput", "data-fl-live",
    };

    private readonly FlFieldBinding _binding;
    private int? _typed;
    private string? _lastValue;

    public FlTextArea() => _binding = new FlFieldBinding(this);

    string? IFlFieldControl.Id => _binding.Id;
    FieldIdentifier IFlFieldControl.FieldIdentifier => FieldIdentifier;
    int? IFlFieldControl.MaxLength => AdvisoryMaxLength ?? MaxLength;
    int IFlFieldControl.Length => _typed ?? CurrentValueAsString?.Length ?? 0;
    string? IFlFieldControl.GroupRole => null;
    void IFlFieldControl.FieldChanged() => _binding.Refresh(StateHasChanged);

    private string? NameAttribute => string.IsNullOrEmpty(NameAttributeValue) ? null : NameAttributeValue;

    private string CssClasses
    {
        get
        {
            string classes = "fl-textarea" + Size switch { FlSize.Small => " fl-textarea--s", FlSize.Large => " fl-textarea--l", _ => "" };
            if (Mono)
            {
                classes += " fl-textarea--mono";
            }
            if (AutoGrow)
            {
                classes += " fl-textarea--auto";
            }
            return FlFieldBinding.WithValidationClass(FlFieldBinding.WithHostClass(classes, AdditionalAttributes), EditContext, FieldIdentifier);
        }
    }

    // The mask stands over the hidden value in its place, so it takes the size of the text area.
    private string MaskClass => "fl-textarea fl-textarea-box__mask" + Size switch { FlSize.Small => " fl-textarea--s", FlSize.Large => " fl-textarea--l", _ => "" };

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
        if (Rows < 1)
        {
            throw new InvalidOperationException("FlTextArea needs Rows of 1 or more.");
        }

        if (Secret && !ReadOnly)
        {
            throw new InvalidOperationException("FlTextArea hides a Secret that is ReadOnly.");
        }

        if (AdvisoryMaxLength < 0 || (AdvisoryMaxLength is { } advisory && MaxLength is { } hard && advisory > hard))
        {
            throw new InvalidOperationException("FlTextArea needs an AdvisoryMaxLength of 0 or more, and no larger than MaxLength.");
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
