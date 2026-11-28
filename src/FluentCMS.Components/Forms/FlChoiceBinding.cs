using Microsoft.AspNetCore.Components.Forms;

namespace FluentCMS.Components;

// Shares the field seam among native choices, including the IDs needed for standalone labels.
internal sealed class FlChoiceBinding(IFlFieldControl control)
{
    private string? _stem;
    private string? _reserved;

    internal FlFieldContext? Field { get; private set; }
    internal string? Id { get; private set; }
    internal bool InSingleField => Field is { IsGroup: false };

    internal void Update(FlFieldContext? field, FieldIdentifier identifier, IReadOnlyDictionary<string, object>? attributes,
        IServiceProvider services, string? standaloneLabel)
    {
        if (!ReferenceEquals(Field, field))
        {
            Field?.Detach(control);
            Field = field;
        }

        string? explicitId = HostValue(attributes, "id")?.ToString() is { } id && !string.IsNullOrWhiteSpace(id) ? id : null;
        string? fieldFor = field is not null && field.Controls.All(item => ReferenceEquals(item, control)) ? field.For : null;
        string? label = field?.Label ?? standaloneLabel;
        string? chosen = explicitId ?? fieldFor;
        if (chosen is not null || label is null)
        {
            ReleaseId(services);
            Id = chosen;
        }
        else
        {
            string stem = FlIds.Stem(identifier, label);
            if (_stem != stem)
            {
                ReleaseId(services);
                _stem = stem;
                _reserved = FlIds.Reserve(services, stem);
            }
            Id = _reserved;
        }

        if (field is not null)
        {
            if (field.Controls.Contains(control))
            {
                field.Changed();
            }
            else
            {
                field.Attach(control);
            }
        }
    }

    internal void Dispose(IServiceProvider services)
    {
        Field?.Detach(control);
        ReleaseId(services);
    }

    private void ReleaseId(IServiceProvider services)
    {
        if (_reserved is not null)
        {
            FlIds.Release(services, _reserved);
            _reserved = null;
        }
        _stem = null;
    }

    internal bool IsRequired(IReadOnlyDictionary<string, object>? attributes) =>
        Field?.Required == true || HostValue(attributes, "required") is not (null or false);

    internal static bool IsInvalid(EditContext? editContext, FieldIdentifier field, IReadOnlyDictionary<string, object>? attributes) =>
        editContext?.GetValidationMessages(field).Any() == true ||
        string.Equals(HostValue(attributes, "aria-invalid")?.ToString(), "true", StringComparison.OrdinalIgnoreCase);

    internal string? AriaInvalid(EditContext? editContext, FieldIdentifier field, IReadOnlyDictionary<string, object>? attributes) =>
        IsInvalid(editContext, field, attributes) || Field?.HasExplicitError == true || (InSingleField && Field!.ErrorText is not null)
            ? "true" : null;

    internal string? DescribedBy(IReadOnlyDictionary<string, object>? attributes, string? ownDescription) =>
        FlIdRefs.Merge((InSingleField ? Field!.Descriptions : []).Concat(ownDescription is not null ? [ownDescription] : []),
            HostValue(attributes, "aria-describedby"));

    internal static object? HostValue(IReadOnlyDictionary<string, object>? attributes, string name) =>
        attributes?.FirstOrDefault(attribute => attribute.Key.Equals(name, StringComparison.OrdinalIgnoreCase)).Value;

    internal static string WithHostClass(string classes, IReadOnlyDictionary<string, object>? attributes) =>
        HostValue(attributes, "class")?.ToString() is { Length: > 0 } extra ? $"{classes} {extra}" : classes;

    internal static string WithValidationClass(string classes, EditContext? editContext, FieldIdentifier field) =>
        editContext?.FieldCssClass(field) is { Length: > 0 } validation ? $"{classes} {validation}" : classes;

    internal static IReadOnlyDictionary<string, object>? WithCanonicalName(IReadOnlyDictionary<string, object>? attributes)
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

    internal static readonly HashSet<string> BinaryOwnedAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "type", "role", "id", "name", "value", "checked", "disabled", "required", "aria-invalid", "aria-describedby",
        "aria-checked", "onchange", "data-fl-indeterminate",
    };

    internal static IEnumerable<KeyValuePair<string, object>>? Except(IReadOnlyDictionary<string, object>? attributes,
        HashSet<string> owned) => attributes?.Where(attribute => !owned.Contains(attribute.Key));
}
