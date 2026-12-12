using System.Diagnostics.CodeAnalysis;
using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;

namespace FluentCMS.Components;

// One bound value, as every input: a string for one choice, or string[] or a list of strings for several.
// In an interactive mode the script of the package opens the list, moves the active option and keeps focus
// in the input; this component owns the options, the filter, the selection and the results of a search.
// With no interactive mode it renders a native select, or a named group of checkboxes for several choices.
// One choice with AllowNew takes typed text: the text is the value, and the options are suggestions.
public sealed partial class FlCombobox<TValue> : IFlFieldControl
{
    [Parameter] public IReadOnlyList<FlComboboxOption> Options { get; set; } = [];
    [Parameter] public Func<string, CancellationToken, ValueTask<IReadOnlyList<FlComboboxOption>>>? Search { get; set; }
    [Parameter] public EventCallback<Exception> OnSearchError { get; set; }
    [Parameter] public string? Placeholder { get; set; }
    [Parameter] public string? EmptyText { get; set; }
    [Parameter] public string? LoadingText { get; set; }
    [Parameter] public bool Clearable { get; set; }
    [Parameter] public bool AllowNew { get; set; }
    [Parameter] public FlSize Size { get; set; } = FlSize.Medium;
    [Parameter] public bool ReadOnly { get; set; }
    [Parameter] public bool Disabled { get; set; }

    [CascadingParameter] private FlFieldContext? Field { get; set; }
    [Inject] private IServiceProvider Services { get; set; } = default!;

    private static readonly bool Multiple = typeof(TValue) != typeof(string);
    private static readonly bool Supported = !Multiple || typeof(TValue) == typeof(string[])
        || (typeof(TValue) != typeof(object) && typeof(TValue).IsAssignableFrom(typeof(List<string>)));

    private static readonly HashSet<string> OwnedAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "id", "name", "type", "role", "value", "checked", "placeholder", "disabled", "readonly", "required", "multiple", "size",
        "list", "autocomplete", "aria-invalid", "aria-describedby", "aria-required", "aria-expanded", "aria-controls", "aria-autocomplete",
        "aria-activedescendant", "aria-haspopup", "aria-owns", "aria-multiselectable", "oninput", "onchange", "onblur",
    };

    private static readonly HashSet<string> OwnedGroupAttributes = new(OwnedAttributes, StringComparer.OrdinalIgnoreCase)
    {
        "aria-label", "aria-labelledby",
    };

    private readonly Dictionary<string, FlComboboxOption> _options = new(StringComparer.Ordinal);
    // The options of the chosen values that Options no longer holds, so that a tag keeps its label.
    private readonly Dictionary<string, FlComboboxOption> _chosen = new(StringComparer.Ordinal);
    private readonly FlFieldBinding _binding;
    private List<string> _values = [];
    private IReadOnlyList<FlComboboxOption> _results = [];
    private CancellationTokenSource? _cancel;
    private string _text = "";
    private string _query = "";
    private string _answered = "";
    private int _ticket;
    private int _typed;
    private bool _editing;
    private bool _loading;
    private bool _failed;

    public FlCombobox()
    {
        if (!Supported)
        {
            throw new InvalidOperationException("FlCombobox binds a string for one choice, or string[] or a list of strings for several.");
        }
        _binding = new FlFieldBinding(this);
    }

    string? IFlFieldControl.Id => _binding.Id;
    FieldIdentifier IFlFieldControl.FieldIdentifier => FieldIdentifier;
    int? IFlFieldControl.MaxLength => null;
    int IFlFieldControl.Length => 0;
    string? IFlFieldControl.GroupRole => IsCheckboxGroup ? "group" : null;
    string? IFlFieldControl.GroupDescription => IsCheckboxGroup ? HostDescription : null;
    void IFlFieldControl.FieldChanged() => _binding.Refresh(StateHasChanged);

    // While prerendering for an interactive mode the combobox is rendered, so the first interactive render changes nothing.
    private bool IsStatic => !RendererInfo.IsInteractive && AssignedRenderMode is null;
    private bool IsCheckboxGroup => Multiple && IsStatic;
    private bool TakesText => AllowNew && !Multiple;
    private bool CanChange => !Disabled && !ReadOnly;
    private bool ShowClear => Clearable && CanChange && _values.Count > 0;

    private string? NameAttribute => string.IsNullOrEmpty(NameAttributeValue) ? null : NameAttributeValue;
    private string? PostedName => Disabled ? null : NameAttribute;
    private string ListId => $"{_binding.Id}__list";
    private string? HostDescription => FlFieldBinding.HostValue(AdditionalAttributes, "aria-describedby")?.ToString();
    private object? StandaloneAttribute(string name) => Field is null ? FlFieldBinding.HostValue(AdditionalAttributes, name) : null;

    private IEnumerable<KeyValuePair<string, object>>? ControlAttributes => FlFieldBinding.Except(AdditionalAttributes, OwnedAttributes);
    private string? FormOwner => FlFieldBinding.FormOwner(AdditionalAttributes);
    private IEnumerable<KeyValuePair<string, object>>? GroupAttributes => FlFieldBinding.Except(AdditionalAttributes, OwnedGroupAttributes);
    private bool IsRequired => _binding.IsRequired(AdditionalAttributes);
    private string? AriaInvalid => _binding.AriaInvalid(EditContext, FieldIdentifier, AdditionalAttributes);
    private string? DescribedBy => _binding.DescribedBy(AdditionalAttributes);

    private string RootClass => FlFieldBinding.WithHostClass(SizeClass("fl-combobox"), AdditionalAttributes);
    private string SelectClass => FlFieldBinding.WithHostClass(SizeClass("fl-select"), AdditionalAttributes);
    private string InputClass => FlFieldBinding.WithHostClass(SizeClass("fl-input"), AdditionalAttributes);
    private string ControlClass(string part) => FlFieldBinding.WithValidationClass(part, EditContext, FieldIdentifier);

    private string SizeClass(string block) => Size switch
    {
        FlSize.Small => $"{block} {block}--s",
        FlSize.Large => $"{block} {block}--l",
        _ => block,
    };

    private IEnumerable<FlComboboxOption> Selected => _values.Select(OptionOf);

    private FlComboboxOption OptionOf(string value) =>
        _options.TryGetValue(value, out FlComboboxOption? option) || _chosen.TryGetValue(value, out option) ? option : new(value, value);

    // The list of an interactive combobox: the options that the typed text matches, or what the search returned for it.
    private IReadOnlyList<FlComboboxOption> Listed
    {
        get
        {
            string query = _query.Trim();
            if (query.Length == 0)
            {
                return Options;
            }
            if (Search is not null)
            {
                return _loading ? [] : _results;
            }
            return [.. Options.Where(option => option.Label.Contains(query, StringComparison.CurrentCultureIgnoreCase))];
        }
    }

    // What the static forms offer: every option, and a chosen value the options do not hold, so that a post keeps it.
    private IReadOnlyList<FlComboboxOption> Offered =>
        [.. Options, .. _values.Where(value => !_options.ContainsKey(value)).Select(OptionOf)];

    // The trimmed text that the list offers as a new value: only once the answer for that text is in, and only when no
    // option in the list (of Options, or of the answer of Search), no value or label of Options and no chosen value
    // already is that text. A chosen value also counts by the label of its tag, which may be all that is left of an option that
    // neither Options nor the search holds any more.
    private string? NewValue(IReadOnlyList<FlComboboxOption> listed)
    {
        string text = _query.Trim();
        if (!AllowNew || !Multiple || !CanChange || _loading || _failed || _answered != _query || text.Length == 0 || _options.ContainsKey(text)
            || Options.Any(option => option.Label == text) || _values.Any(value => value == text || OptionOf(value).Label == text))
        {
            return null;
        }
        return listed.Any(option => option.Value == text || option.Label == text) ? null : text;
    }

    private string? StatusText(int listed) => _loading
        ? LoadingText ?? Services.GetText(FlText.ComboboxSearching)
        : _failed ? Services.GetText(FlText.ComboboxSearchFailed)
        : listed == 0 ? EmptyText ?? Services.GetText(FlText.ComboboxEmpty) : null;

    private string OptionId(FlComboboxOption option) => $"{_binding.Id}__option-{Hex(option.Value)}";
    private string ChoiceId(FlComboboxOption option) => $"{_binding.Id}__choice-{Hex(option.Value)}";
    private string NewOptionId => $"{_binding.Id}__new";
    private string GroupId(OptionRun run) => $"{_binding.Id}__group-{Hex(run.Group!)}{(run.Repeat == 0 ? "" : $"-{run.Repeat}")}";
    private static string Hex(string text) => Convert.ToHexStringLower(Encoding.UTF8.GetBytes(text));

    private ElementReference _element;
    public ValueTask<bool> FocusAsync(bool preventScroll = false) => FlFocus.FocusAsync(RendererInfo.IsInteractive, !Disabled, _element, preventScroll);

    protected override void OnParametersSet()
    {
        AdditionalAttributes = FlFieldBinding.WithCanonicalName(AdditionalAttributes);
        ArgumentNullException.ThrowIfNull(Options);
        if (Clearable && Multiple)
        {
            throw new InvalidOperationException("Clearable is for one choice; several choices are removed by their tags.");
        }
        _values = ReadValues();
        // Before the options are replaced: a chosen value that leaves them keeps the option it had.
        foreach (string value in _values)
        {
            if (_options.TryGetValue(value, out FlComboboxOption? known))
            {
                _chosen[value] = known;
            }
        }
        Index(Options, _options);
        foreach (string gone in _chosen.Keys.Where(value => !_values.Contains(value) || _options.ContainsKey(value)).ToArray())
        {
            _chosen.Remove(gone);
        }
        if (!_editing)
        {
            _text = SelectedText;
        }

        string? ariaLabel = FlFieldBinding.HostValue(AdditionalAttributes, "aria-label")?.ToString();
        string? labelledBy = FlFieldBinding.HostValue(AdditionalAttributes, "aria-labelledby")?.ToString();
        string? ownName = !string.IsNullOrWhiteSpace(ariaLabel) ? ariaLabel : labelledBy;
        // The list and its options are named after the control's id, so a combobox outside a field needs one too.
        if (Field is null && string.IsNullOrWhiteSpace(ownName) && FlFieldBinding.HostValue(AdditionalAttributes, "id") is null)
        {
            throw new InvalidOperationException("A FlCombobox outside a FlField needs an id, or a nonblank aria-label or aria-labelledby.");
        }
        _binding.Update(Field, FieldIdentifier, AdditionalAttributes, Services, ownName);
    }

    private string SelectedText => Multiple || _values.Count == 0 ? "" : OptionOf(_values[0]).Label;

    private List<string> ReadValues() => (object?)Value switch
    {
        string one when one.Length > 0 => [one],
        IEnumerable<string> many => [.. many.Where(value => !string.IsNullOrEmpty(value)).Distinct(StringComparer.Ordinal)],
        _ => [],
    };

    private void WriteValues(List<string> values)
    {
        _values = values;
        object? boxed = !Multiple ? values.FirstOrDefault() : typeof(TValue) == typeof(string[]) ? values.ToArray() : values.ToList();
        CurrentValue = (TValue?)boxed;
    }

    private static void Index(IReadOnlyList<FlComboboxOption> options, Dictionary<string, FlComboboxOption> index)
    {
        index.Clear();
        foreach (FlComboboxOption option in options)
        {
            if (string.IsNullOrEmpty(option.Value) || !index.TryAdd(option.Value, option))
            {
                throw new InvalidOperationException("FlCombobox option values must be unique and not empty.");
            }
            if (string.IsNullOrWhiteSpace(option.Label) || option.Group is { } group && string.IsNullOrWhiteSpace(group))
            {
                throw new InvalidOperationException("FlCombobox option and group labels must not be blank.");
            }
        }
    }

    private static List<OptionRun> Runs(IReadOnlyList<FlComboboxOption> options)
    {
        List<OptionRun> runs = [];
        foreach (FlComboboxOption option in options)
        {
            if (runs.Count == 0 || !string.Equals(runs[^1].Group, option.Group, StringComparison.Ordinal))
            {
                runs.Add(new OptionRun(option.Group, runs.Count(run => string.Equals(run.Group, option.Group, StringComparison.Ordinal)), []));
            }
            runs[^1].Options.Add(option);
        }
        return runs;
    }

    private Task OnTextAsync(string? text)
    {
        _text = text ?? "";
        _typed++;
        _editing = true;
        if (TakesText && CanChange)
        {
            Commit(_text.Trim());
        }
        return SetQueryAsync(_text);
    }

    private Task SetQueryAsync(string query)
    {
        _query = query;
        _ticket++;
        _failed = false;
        CancelSearch();
        if (Search is null || query.Trim().Length == 0)
        {
            _loading = false;
            _results = [];
            _answered = query;
            return Task.CompletedTask;
        }
        return SearchAsync(query);
    }

    // A result is shown only while its ticket is the newest one, so a slow answer to an older text never replaces
    // the answer to the latest one, whether or not the host's search observes the cancellation. A search of the latest
    // text that fails shows that it failed, and the next text searches again.
    [SuppressMessage("Design", "CA1031", Justification = "Whatever the host's search throws is a failed search, which the list shows and the host hears of.")]
    private async Task SearchAsync(string query)
    {
        int ticket = _ticket;
        CancellationTokenSource cancel = _cancel = new();
        _loading = true;
        Exception? error = null;
        try
        {
            IReadOnlyList<FlComboboxOption> results = await Search!(query.Trim(), cancel.Token);
            if (ticket != _ticket)
            {
                return;
            }
            ArgumentNullException.ThrowIfNull(results);
            Index(results, new(StringComparer.Ordinal));
            _results = results;
            _answered = query;
        }
        catch (Exception exception)
        {
            // A search that a newer text replaced may end in a cancellation or in whatever its client makes of one.
            if (ticket == _ticket)
            {
                error = exception;
                _results = [];
                _answered = query;
                _failed = true;
            }
        }
        finally
        {
            if (ticket == _ticket)
            {
                _loading = false;
            }
        }
        if (error is not null)
        {
            StateHasChanged();
            await OnSearchError.InvokeAsync(error);
        }
    }

    private void CancelSearch()
    {
        _cancel?.Cancel();
        _cancel?.Dispose();
        _cancel = null;
    }

    // Leaving the input ends the edit: the text is the chosen option again, and the list is whole.
    private void ResetText()
    {
        _editing = false;
        _text = SelectedText;
        _ = SetQueryAsync("");
    }

    private void OnBlur()
    {
        if (!_editing)
        {
            return;
        }
        if (TakesText && CanChange)
        {
            Commit(_text.Trim());
        }
        ResetText();
    }

    // The text is the value as it is typed, and again when the input is left, once a search has answered for it. Text that
    // is the value or the label of an option chooses that option.
    private void Commit(string text)
    {
        FlComboboxOption? option = _options.GetValueOrDefault(text) ?? _results.FirstOrDefault(found => found.Value == text)
            ?? Options.FirstOrDefault(found => found.Label == text) ?? _results.FirstOrDefault(found => found.Label == text);
        if (option is { Disabled: true })
        {
            return;
        }
        if (option is not null)
        {
            _chosen[option.Value] = option;
        }
        string value = option?.Value ?? text;
        if (_values.FirstOrDefault() != value)
        {
            WriteValues(value.Length == 0 ? [] : [value]);
        }
    }

    private void Choose(FlComboboxOption option, int typed)
    {
        if (!CanChange || option.Disabled || typed != _typed)
        {
            return;
        }
        List<string> values = Multiple ? [.. _values] : [];
        if (!values.Remove(option.Value))
        {
            values.Add(option.Value);
        }
        _chosen[option.Value] = option;
        WriteValues(values);
        ResetText();
    }

    private void Add(string text)
    {
        if (!CanChange)
        {
            return;
        }
        if (!_values.Contains(text))
        {
            WriteValues([.. _values, text]);
        }
        ResetText();
    }

    private void Remove(string value)
    {
        if (CanChange && _values.Contains(value))
        {
            WriteValues([.. _values.Where(other => other != value)]);
        }
    }

    private void Clear()
    {
        if (CanChange)
        {
            WriteValues([]);
            ResetText();
        }
    }

    // An option that cannot be chosen has no handler at all, so a click dispatched by script cannot choose it. A click
    // on an option rendered before the latest text was typed chooses nothing: the list it came from answered an older text.
    private EventCallback<MouseEventArgs> ChooseHandler(FlComboboxOption option)
    {
        int typed = _typed;
        return CanChange && !option.Disabled ? EventCallback.Factory.Create<MouseEventArgs>(this, () => Choose(option, typed)) : default;
    }

    protected override bool TryParseValueFromString(string? value, [MaybeNullWhen(false)] out TValue result, [NotNullWhen(false)] out string? validationErrorMessage) =>
        throw new NotSupportedException("FlCombobox sets its value from its options, not from text.");

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _ticket++;
            CancelSearch();
            _binding.Dispose(Services);
        }
        base.Dispose(disposing);
    }

    private static readonly object NewOptionKey = new();

    private sealed record OptionRun(string? Group, int Repeat, List<FlComboboxOption> Options);
}
