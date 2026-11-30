using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace FluentCMS.Components;

// One bound value, as every input: the list of the files the zone holds. The control is a native file input.
// In an interactive mode it lies over a drop area and is the framework's InputFile, so the host reads a file
// through FlFile.BrowserFile; the zone lists the files and tells the host when one is added, retried or removed.
// Sending is the host's: it sets Status, Progress and Error on each file. With no interactive mode the zone is
// the plain file input, which posts with its form. The checks of Accept, MaxSize and MaxFiles are a courtesy
// to the user; a server checks again whatever it is sent.
public sealed partial class FlFileDropZone : IFlFieldControl
{
    [Parameter] public bool Multiple { get; set; }
    [Parameter] public string? Accept { get; set; }
    [Parameter] public long? MaxSize { get; set; }
    [Parameter] public int? MaxFiles { get; set; }
    [Parameter] public string? Title { get; set; }
    [Parameter] public string? Hint { get; set; }
    [Parameter] public bool Disabled { get; set; }
    [Parameter] public EventCallback<IReadOnlyList<FlFile>> OnFilesAdded { get; set; }
    [Parameter] public EventCallback<FlFile> OnRetry { get; set; }
    [Parameter] public EventCallback<FlFile> OnRemove { get; set; }

    [CascadingParameter] private FlFieldContext? Field { get; set; }
    [Inject] private IServiceProvider Services { get; set; } = default!;

    // class goes on the block; the rest of the host's attributes go on the native input. OnChange and
    // AdditionalAttributes are parameters of InputFile, which a host attribute must not reach.
    private static readonly HashSet<string> OwnedAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "id", "name", "type", "value", "required", "hidden", "aria-invalid", "aria-describedby", "onchange", "oninput", "AdditionalAttributes",
    };

    private static readonly Dictionary<string, object> Retired = new() { ["hidden"] = true, ["disabled"] = true };

    private readonly FlFieldBinding _binding;
    // A browser forgets the files of an input when the input takes new ones. So each choice retires its input and a new
    // one takes its place; a retired input stays in the page, unseen, for as long as the zone holds a file it brought.
    private readonly List<Choice> _choices = [];
    private int _generation;

    public FlFileDropZone() => _binding = new FlFieldBinding(this);

    string? IFlFieldControl.Id => _binding.Id;
    FieldIdentifier IFlFieldControl.FieldIdentifier => FieldIdentifier;
    int? IFlFieldControl.MaxLength => null;
    int IFlFieldControl.Length => 0;
    string? IFlFieldControl.GroupRole => null;
    void IFlFieldControl.FieldChanged() => _binding.Refresh(StateHasChanged);

    // While prerendering for an interactive mode the drop area is rendered, so the first interactive render changes nothing.
    private bool IsStatic => !RendererInfo.IsInteractive && AssignedRenderMode is null;
    private IReadOnlyList<FlFile> Files => Value ?? [];
    private int Held => Files.Count(file => file.Status != FlFileStatus.Rejected);

    private IEnumerable<int> Generations => [.. _choices.Select(choice => choice.Generation), _generation];

    private string RootClass => FlFieldBinding.WithHostClass("fl-file-drop-zone", AdditionalAttributes);
    private string? NameAttribute => string.IsNullOrEmpty(NameAttributeValue) ? null : NameAttributeValue;
    private string? HintId => string.IsNullOrWhiteSpace(Hint) || _binding.Id is null ? null : $"{_binding.Id}__hint";

    private (string Before, string After) TitleParts
    {
        get
        {
            string template = Services.GetText(Multiple ? FlText.FileDrop : FlText.FileDropOne);
            int at = template.IndexOf("{0}", StringComparison.Ordinal);
            return at < 0 ? (template, "") : (template[..at], template[(at + 3)..]);
        }
    }

    private Dictionary<string, object> InputAttributes()
    {
        var attributes = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        foreach (var attribute in FlFieldBinding.Except(AdditionalAttributes, OwnedAttributes) ?? [])
        {
            attributes[attribute.Key] = attribute.Value;
        }
        attributes["class"] = FlFieldBinding.WithValidationClass("fl-file-drop-zone__input", EditContext, FieldIdentifier);
        Set("id", _binding.Id);
        Set("name", NameAttribute);
        Set("accept", string.IsNullOrWhiteSpace(Accept) ? null : Accept);
        Set("multiple", Multiple ? true : null);
        Set("disabled", Disabled ? true : null);
        // The input of an interactive zone is empty again after each choice, so it is required only while the zone holds nothing.
        Set("required", _binding.IsRequired(AdditionalAttributes) && (IsStatic || Held == 0) ? true : null);
        Set("aria-invalid", _binding.AriaInvalid(EditContext, FieldIdentifier, AdditionalAttributes));
        Set("aria-describedby", _binding.DescribedBy(AdditionalAttributes, HintId));
        return attributes;

        void Set(string name, object? value)
        {
            if (value is not null)
            {
                attributes[name] = value;
            }
        }
    }

    private static string FileClass(FlFile file) => file.Status switch
    {
        FlFileStatus.Done => "fl-file-drop-zone__file fl-file-drop-zone__file--done",
        FlFileStatus.Failed or FlFileStatus.Rejected => "fl-file-drop-zone__file fl-file-drop-zone__file--failed",
        _ => "fl-file-drop-zone__file",
    };

    private static FlIconDefinition Mark(FlFile file) => file.Status switch
    {
        FlFileStatus.Done => FlIcons.CircleCheck,
        FlFileStatus.Failed or FlFileStatus.Rejected => FlIcons.CircleAlert,
        _ => FlIcons.FileText,
    };

    private static double? Fraction(FlFile file) =>
        file.Progress is double progress && !double.IsNaN(progress) ? Math.Clamp(progress, 0, 1) : null;

    [SuppressMessage("Globalization", "CA1305", Justification = "The figure is library text, so it follows the UI culture like every other library text.")]
    private static string Percent(double fraction) => fraction.ToString("P0", CultureInfo.CurrentUICulture);

    private string SizeText(long size) => size < 1048576
        ? Services.GetText(FlText.FileSizeKilobytes, Math.Ceiling(size / 1024d))
        : Services.GetText(FlText.FileSizeMegabytes, size / 1048576d);

    protected override void OnParametersSet()
    {
        AdditionalAttributes = FlFieldBinding.WithCanonicalName(AdditionalAttributes);
        if (MaxSize <= 0 || MaxFiles <= 0)
        {
            throw new InvalidOperationException("MaxSize and MaxFiles must be greater than 0, or omitted.");
        }
        if (MaxFiles > 1 && !Multiple)
        {
            throw new InvalidOperationException("A FlFileDropZone takes one file unless Multiple is set, so MaxFiles needs Multiple.");
        }
        if (Files.Any(file => file is null) || Files.DistinctBy(file => file.Id, StringComparer.Ordinal).Count() != Files.Count)
        {
            throw new InvalidOperationException("The files of a FlFileDropZone must have unique ids.");
        }
        // A choice leaves once the host has held one of its files and holds none any more. Until the host has passed the
        // list that came of a choice, an older list says nothing about it: a host may store the new one after an await.
        _choices.RemoveAll(choice =>
        {
            bool held = Files.Any(file => file.BrowserFile is { } inBrowser && choice.Files.Contains(inBrowser));
            choice.Seen |= held;
            return choice.Seen && !held;
        });

        string? ariaLabel = FlFieldBinding.HostValue(AdditionalAttributes, "aria-label")?.ToString();
        string? labelledBy = FlFieldBinding.HostValue(AdditionalAttributes, "aria-labelledby")?.ToString();
        _binding.Update(Field, FieldIdentifier, AdditionalAttributes, Services, !string.IsNullOrWhiteSpace(ariaLabel) ? ariaLabel : labelledBy);
    }

    private async Task OnChosenAsync(InputFileChangeEventArgs args)
    {
        if (Disabled || args.FileCount == 0)
        {
            return;
        }
        IReadOnlyList<IBrowserFile> chosen = args.GetMultipleFiles(args.FileCount);
        // A drop can bring several files to an input that takes one; the dialog of the browser would have given one.
        if (!Multiple)
        {
            chosen = [chosen[0]];
        }

        List<FlFile> files = [.. Files];
        List<FlFile> added = [];
        List<FlFile> replaced = [];
        int held = Multiple ? Held : 0;
        foreach (IBrowserFile browserFile in chosen)
        {
            string? reason = Rejection(browserFile, held);
            var file = new FlFile(Guid.NewGuid().ToString("n"), browserFile.Name, browserFile.Size)
            {
                ContentType = browserFile.ContentType,
                BrowserFile = browserFile,
                Status = reason is null ? FlFileStatus.Added : FlFileStatus.Rejected,
                Error = reason,
            };
            if (!Multiple)
            {
                // One file: a new one takes the place of the one held, and a refused one leaves it where it is.
                replaced = [.. files.Where(other => reason is null || other.Status == FlFileStatus.Rejected)];
                files = [.. files.Except(replaced)];
            }
            if (reason is null)
            {
                held++;
                added.Add(file);
            }
            files.Add(file);
        }

        _choices.Add(new Choice(_generation++, chosen));
        CurrentValue = files;
        foreach (FlFile file in replaced.Where(file => file.Status != FlFileStatus.Rejected))
        {
            await OnRemove.InvokeAsync(file);
        }
        if (added.Count > 0)
        {
            await OnFilesAdded.InvokeAsync(added);
        }
    }

    private string? Rejection(IBrowserFile file, int held)
    {
        if (!Accepts(file))
        {
            return Services.GetText(FlText.FileTypeRejected);
        }
        if (file.Size > MaxSize)
        {
            return Services.GetText(FlText.FileTooLarge, SizeText(MaxSize.Value));
        }
        return held >= MaxFiles ? Services.GetText(FlText.FileTooMany, MaxFiles) : null;
    }

    // The same reading of accept as the dialog of the browser: an extension, a media type, or a family such as image/*.
    private bool Accepts(IBrowserFile file)
    {
        string[] tokens = Accept?.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) ?? [];
        return tokens.Length == 0 || tokens.Any(token =>
            token.StartsWith('.') ? file.Name.EndsWith(token, StringComparison.OrdinalIgnoreCase)
            : token.EndsWith("/*", StringComparison.Ordinal) ? file.ContentType.StartsWith(token[..^1], StringComparison.OrdinalIgnoreCase)
            : string.Equals(file.ContentType, token, StringComparison.OrdinalIgnoreCase));
    }

    private async Task RemoveAsync(FlFile file)
    {
        if (Disabled || !Files.Contains(file))
        {
            return;
        }
        CurrentValue = [.. Files.Where(other => !ReferenceEquals(other, file))];
        if (file.Status != FlFileStatus.Rejected)
        {
            await OnRemove.InvokeAsync(file);
        }
    }

    private Task RetryAsync(FlFile file) => Disabled || !Files.Contains(file) ? Task.CompletedTask : OnRetry.InvokeAsync(file);

    protected override bool TryParseValueFromString(string? value, [MaybeNullWhen(false)] out IReadOnlyList<FlFile> result, [NotNullWhen(false)] out string? validationErrorMessage) =>
        throw new NotSupportedException("FlFileDropZone takes its files from the browser, not from text.");

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _binding.Dispose(Services);
        }
        base.Dispose(disposing);
    }

    private sealed class Choice(int generation, IReadOnlyList<IBrowserFile> files)
    {
        public int Generation { get; } = generation;
        public IReadOnlyList<IBrowserFile> Files { get; } = files;
        public bool Seen { get; set; }
    }
}
