using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace FluentCMS.Components;

public sealed partial class FlSelect : IFlFieldControl
{
    [Parameter, EditorRequired] public IReadOnlyList<FlSelectOption> Options { get; set; } = [];
    [Parameter] public string? Placeholder { get; set; }
    [Parameter] public FlSize Size { get; set; } = FlSize.Medium;
    [Parameter] public bool Disabled { get; set; }

    [CascadingParameter] private FlFieldContext? Field { get; set; }
    [Inject] private IServiceProvider Services { get; set; } = default!;

    private static readonly HashSet<string> OwnedAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "id", "name", "value", "disabled", "required", "aria-invalid", "aria-describedby",
        "multiple", "size", "readonly", "onchange",
    };

    private readonly HashSet<string> _values = new(StringComparer.Ordinal);
    private readonly List<OptionRun> _runs = [];
    private FlFieldContext? _attached;
    private string? _id;
    private string? _reserved;
    private string? _stem;

    string? IFlFieldControl.Id => _id;
    FieldIdentifier IFlFieldControl.FieldIdentifier => FieldIdentifier;
    int? IFlFieldControl.MaxLength => null;
    int IFlFieldControl.Length => 0;
    string? IFlFieldControl.GroupRole => null;

    private bool InSingleField => Field is { IsGroup: false };
    private string? NameAttribute => string.IsNullOrEmpty(NameAttributeValue) ? null : NameAttributeValue;
    private string SelectedValue => Value is { } value && _values.Contains(value) ? value : "";

    // Static HTML rendering writes selected from a nonempty bound value; the empty option is marked
    // in the markup. On takeover we keep the same default selection without duplicating attributes.
    private bool IsSelected(string value) => RendererInfo.IsInteractive && SelectedValue == value;

    private void SetSelection(string? value) => CurrentValueAsString = value;

    private string BoxClass
    {
        get
        {
            string classes = Size switch
            {
                FlSize.Small => "fl-select fl-select--s",
                FlSize.Large => "fl-select fl-select--l",
                _ => "fl-select",
            };
            return HostValue("class")?.ToString() is { Length: > 0 } extra ? $"{classes} {extra}" : classes;
        }
    }

    private string ControlClass => EditContext?.FieldCssClass(FieldIdentifier) is { Length: > 0 } validation
        ? $"fl-select__control {validation}" : "fl-select__control";

    private IEnumerable<KeyValuePair<string, object>>? ControlAttributes =>
        AdditionalAttributes?.Where(attribute => !OwnedAttributes.Contains(attribute.Key));

    private bool IsRequired => Field?.Required == true || HostValue("required") is not (null or false);

    private string? AriaInvalid => EditContext?.GetValidationMessages(FieldIdentifier).Any() == true
        || Field?.HasExplicitError == true
        || (InSingleField && Field!.ErrorText is not null)
        || string.Equals(HostValue("aria-invalid")?.ToString(), "true", StringComparison.OrdinalIgnoreCase) ? "true" : null;

    private string? DescribedBy => FlIdRefs.Merge(InSingleField ? Field!.Descriptions : [], HostValue("aria-describedby"));

    private object? HostValue(string name)
    {
        if (AdditionalAttributes is not null)
        {
            foreach (var attribute in AdditionalAttributes)
            {
                if (attribute.Key.Equals(name, StringComparison.OrdinalIgnoreCase))
                {
                    return attribute.Value;
                }
            }
        }
        return null;
    }

    protected override void OnParametersSet()
    {
        AdditionalAttributes = WithCanonicalName(AdditionalAttributes);
        SetOptions();

        if (!ReferenceEquals(_attached, Field))
        {
            _attached?.Detach(this);
            _attached = Field;
        }
        _id = ResolveId();
        if (Field is not null)
        {
            if (Field.Controls.Contains(this))
            {
                Field.Changed();
            }
            else
            {
                Field.Attach(this);
            }
        }
    }

    private void SetOptions()
    {
        ArgumentNullException.ThrowIfNull(Options);
        _values.Clear();
        _runs.Clear();
        OptionRun? run = null;
        foreach (FlSelectOption option in Options)
        {
            if (string.IsNullOrEmpty(option.Value))
            {
                throw new InvalidOperationException("FlSelect reserves the empty value for its placeholder.");
            }
            if (!_values.Add(option.Value))
            {
                throw new InvalidOperationException("FlSelect option values must be unique.");
            }
            if (string.IsNullOrWhiteSpace(option.Label) || option.Group is { } label && string.IsNullOrWhiteSpace(label))
            {
                throw new InvalidOperationException("FlSelect option and group labels must not be blank.");
            }
            if (run is null || !string.Equals(run.Group, option.Group, StringComparison.Ordinal))
            {
                run = new OptionRun(option.Group, []);
                _runs.Add(run);
            }
            run.Options.Add(option);
        }
    }

    private string? ResolveId()
    {
        string? hostId = HostValue("id")?.ToString() is { } id && !string.IsNullOrWhiteSpace(id) ? id : null;
        string? forId = Field is { } field && field.Controls.All(control => ReferenceEquals(control, this)) ? field.For : null;
        if ((hostId ?? forId) is { } chosen)
        {
            ReleaseId();
            return chosen;
        }
        if (Field is null)
        {
            ReleaseId();
            return null;
        }

        string stem = FlIds.Stem(FieldIdentifier, Field.Label);
        if (_stem != stem)
        {
            ReleaseId();
            _stem = stem;
            _reserved = FlIds.Reserve(Services, stem);
        }
        return _reserved;
    }

    private static IReadOnlyDictionary<string, object>? WithCanonicalName(IReadOnlyDictionary<string, object>? attributes)
    {
        if (attributes is null || attributes.ContainsKey("name"))
        {
            return attributes;
        }
        string? variant = attributes.Keys.FirstOrDefault(key => key.Equals("name", StringComparison.OrdinalIgnoreCase));
        if (variant is null)
        {
            return attributes;
        }
        var copy = new Dictionary<string, object>(attributes.Count, StringComparer.Ordinal);
        foreach (var attribute in attributes)
        {
            copy[string.Equals(attribute.Key, variant, StringComparison.Ordinal) ? "name" : attribute.Key] = attribute.Value;
        }
        return copy;
    }

    private void ReleaseId()
    {
        if (_reserved is not null)
        {
            FlIds.Release(Services, _reserved);
            _reserved = null;
        }
        _stem = null;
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
            _attached?.Detach(this);
            ReleaseId();
        }
        base.Dispose(disposing);
    }

    private sealed record OptionRun(string? Group, List<FlSelectOption> Options);
}
