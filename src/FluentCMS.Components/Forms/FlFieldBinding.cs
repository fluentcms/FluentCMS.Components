using Microsoft.AspNetCore.Components.Forms;

namespace FluentCMS.Components;

// The mechanics every input inside FlField shares: which id it takes, how it reports to the field, and the
// state attributes it renders from the field and the EditContext. An input owns one instance and calls
// Update from OnParametersSet and Dispose from Dispose(bool). Composition, not a base class, so that each
// input keeps the framework base it binds with (InputBase<TValue> or a framework input such as InputNumber).
internal sealed class FlFieldBinding(IFlFieldControl owner)
{
    private FlFieldContext? _field;
    private string? _reserved;
    private string? _stem;

    internal string? Id { get; private set; }

    internal FlFieldContext? Field => _field;

    internal bool InSingleField => _field is { IsGroup: false };

    // A control that needs an id outside a field too, such as a group whose radios share a name, passes its
    // own accessible name as the label the generated id is made from.
    internal void Update(FlFieldContext? field, FieldIdentifier identifier, IReadOnlyDictionary<string, object>? attributes, IServiceProvider services,
        string? standaloneLabel = null)
    {
        if (!ReferenceEquals(_field, field))
        {
            _field?.Detach(owner);
            _field = field;
        }
        Id = ResolveId(identifier, attributes, services, standaloneLabel);

        if (field is null)
        {
            return;
        }
        if (field.Controls.Contains(owner))
        {
            field.Changed();
        }
        else
        {
            field.Attach(owner);
        }
    }

    internal void Changed() => _field?.Changed();

    internal void Dispose(IServiceProvider services)
    {
        _field?.Detach(owner);
        Release(services);
    }

    internal bool IsRequired(IReadOnlyDictionary<string, object>? attributes) =>
        _field?.Required == true || HostValue(attributes, "required") is not (null or false);

    internal string? AriaInvalid(EditContext? edit, FieldIdentifier identifier, IReadOnlyDictionary<string, object>? attributes)
    {
        bool invalid = edit?.GetValidationMessages(identifier).Any() == true
            || _field?.HasExplicitError == true
            || (InSingleField && _field!.ErrorText is not null)
            || string.Equals(HostValue(attributes, "aria-invalid")?.ToString(), "true", StringComparison.OrdinalIgnoreCase);
        return invalid ? "true" : null;
    }

    // The field's parts first, then references the input owns (such as its unit), then the host's.
    internal string? DescribedBy(IReadOnlyDictionary<string, object>? attributes, params string?[] own) =>
        FlIdRefs.Merge([.. InSingleField ? _field!.Descriptions : [], .. own.OfType<string>()], HostValue(attributes, "aria-describedby"));

    // The framework's validation classes stay for hosts that use them; the stylesheet reads aria-invalid.
    internal static string WithValidationClass(string classes, EditContext? edit, FieldIdentifier identifier) =>
        edit?.FieldCssClass(identifier) is { Length: > 0 } validation ? classes + " " + validation : classes;

    internal static string WithHostClass(string classes, IReadOnlyDictionary<string, object>? attributes) =>
        HostValue(attributes, "class")?.ToString() is { Length: > 0 } extra ? classes + " " + extra : classes;

    internal static IEnumerable<KeyValuePair<string, object>>? Except(IReadOnlyDictionary<string, object>? attributes, HashSet<string> owned) =>
        attributes?.Where(attribute => !owned.Contains(attribute.Key));

    internal static object? HostValue(IReadOnlyDictionary<string, object>? attributes, string name)
    {
        if (attributes is not null)
        {
            foreach (var attribute in attributes)
            {
                if (attribute.Key.Equals(name, StringComparison.OrdinalIgnoreCase))
                {
                    return attribute.Value;
                }
            }
        }
        return null;
    }

    // InputBase reads only the key "name". A host key in another case is copied under it, leaving the
    // caller's dictionary alone, so render, post and the framework's own name lookups use the same value.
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

    // Recomputed on every update, so the label, the parts and the input change together. The label always
    // names the id the control actually has. The control's own id wins over For, and For names the control
    // only while it is the one control of its field. Neither rule throws: within one update the field and its
    // control receive their new values at different moments, so a check here would reject a consistent change.
    private string? ResolveId(FieldIdentifier identifier, IReadOnlyDictionary<string, object>? attributes, IServiceProvider services, string? standaloneLabel)
    {
        string? hostId = HostValue(attributes, "id")?.ToString() is { } id && !string.IsNullOrWhiteSpace(id) ? id : null;
        string? forId = _field is { } field && field.Controls.All(control => ReferenceEquals(control, owner)) ? field.For : null;
        if ((hostId ?? forId) is { } chosen)
        {
            Release(services);
            return chosen;
        }
        string? label = _field?.Label ?? (string.IsNullOrWhiteSpace(standaloneLabel) ? null : standaloneLabel);
        if (label is null)
        {
            Release(services);
            return null;
        }

        string stem = FlIds.Stem(identifier, label);
        if (_stem != stem)
        {
            Release(services);
            _stem = stem;
            _reserved = FlIds.Reserve(services, stem);
        }
        return _reserved;
    }

    private void Release(IServiceProvider services)
    {
        if (_reserved is not null)
        {
            FlIds.Release(services, _reserved);
            _reserved = null;
        }
        _stem = null;
    }
}
