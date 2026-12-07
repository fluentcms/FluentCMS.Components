using Microsoft.AspNetCore.Components.Forms;

namespace FluentCMS.Components;

// What an input reports to the field around it. A control that is a group of its own, such as
// a radio group, names its role; a field holding several single controls becomes a "group".
internal interface IFlFieldControl
{
    string? Id { get; }
    FieldIdentifier FieldIdentifier { get; }
    int? MaxLength { get; }
    int Length { get; }
    string? GroupRole { get; }
    string? GroupDescription => null;
    bool? GroupRequired => null;
    void FieldChanged();
}

// The seam between FlField and the inputs inside it: the field renders the label, error, help
// and meta parts from this state, and each input reads its id, its description and its state.
internal sealed class FlFieldContext(FlField owner)
{
    private readonly List<IFlFieldControl> _controls = [];
    private string? _state;

    internal IReadOnlyList<IFlFieldControl> Controls => _controls;

    // Advances when anything the controls read from the field changes.
    internal int Version { get; private set; }

    internal string? For => string.IsNullOrWhiteSpace(owner.For) ? null : owner.For;

    internal string Label => owner.Label;

    internal bool Required => owner.Required;

    internal bool IsGroup => owner.Group || _controls.Count > 1 || _controls.Any(control => control.GroupRole is not null);

    internal string? GroupRole => IsGroup ? _controls.Select(control => control.GroupRole).FirstOrDefault(role => role is not null) ?? "group" : null;

    internal bool RadioGroupRequired => _controls.FirstOrDefault(control => control.GroupRole == "radiogroup")?.GroupRequired ?? Required;

    internal string? GroupDescribedBy(object? host) => FlIdRefs.Merge(Descriptions,
        string.Join(" ", new[] { host?.ToString() }.Concat(_controls.Select(control => control.GroupDescription))));

    // The id the parts are named after: the registered control's actual id (the first in a group), or For
    // when no library control registered, as around a native control of the host's own.
    internal string? BaseId => _controls.FirstOrDefault()?.Id ?? For;

    internal string? LabelId => IsGroup ? Suffix("label") : null;

    internal string? ErrorText
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(owner.Error))
            {
                return owner.Error;
            }
            EditContext? edit = owner.EditContext;
            if (edit is null)
            {
                return null;
            }
            string joined = string.Join(" ", _controls.SelectMany(control => edit.GetValidationMessages(control.FieldIdentifier)).Distinct());
            return joined.Length == 0 ? null : joined;
        }
    }

    internal bool HasExplicitError => !string.IsNullOrWhiteSpace(owner.Error);

    internal string? ErrorId => ErrorText is null ? null : Suffix("error");

    internal string? HelpId => string.IsNullOrWhiteSpace(owner.Help) ? null : Suffix("help");

    internal IFlFieldControl? Counted => IsGroup ? null : _controls.FirstOrDefault(control => control.MaxLength is not null);

    internal string? MetaText => Counted is { } counted
        ? $"{counted.Length} / {counted.MaxLength}"
        : string.IsNullOrWhiteSpace(owner.Hint) ? null : owner.Hint;

    internal bool MetaOver => Counted is { } counted && counted.Length > counted.MaxLength;

    internal int? MetaExcess => MetaOver ? Counted!.Length - Counted.MaxLength : null;

    internal string? MetaId => MetaText is null ? null : Suffix("meta");

    // The error first, then the help and the meta, as the design orders them.
    internal IEnumerable<string> Descriptions => new[] { ErrorId, HelpId, MetaId }.OfType<string>();

    internal void Attach(IFlFieldControl control)
    {
        if (!_controls.Contains(control))
        {
            _controls.Add(control);
        }
        owner.Refresh();
    }

    internal void Detach(IFlFieldControl control)
    {
        if (_controls.Remove(control))
        {
            owner.Refresh();
        }
    }

    internal void Changed() => owner.Refresh();

    internal void Track()
    {
        string state = $"{For}|{Label}|{Required}|{IsGroup}|{_controls.Count}|{BaseId}|{ErrorId}|{HasExplicitError}|{HelpId}|{MetaId}";
        if (state != _state)
        {
            _state = state;
            Version++;
        }
    }

    // A control whose parameters the field's render does not set, such as one inside a component of the host's,
    // renders again here. The others receive their parameters next in the same batch, so they render once.
    internal void RefreshStale()
    {
        foreach (IFlFieldControl control in _controls.ToArray())
        {
            control.FieldChanged();
        }
    }

    // "__" never occurs in a generated control id, so a part cannot be spelled by another field's control.
    private string? Suffix(string part) => BaseId is { } id ? $"{id}__{part}" : null;
}
