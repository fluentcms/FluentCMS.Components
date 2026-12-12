using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace FluentCMS.Components;

// One bound value, as every input: the list of the files the zone holds. The control is a native file input.
// In an interactive mode it lies over a drop area and is the framework's InputFile, so the host reads a file
// through FlFile.BrowserFile; the zone lists the files and tells the host when one is added, retried or removed.
// Sending is the host's: it sets Status, Progress and Error on each file. With no interactive mode the zone is
// the plain file input, which posts with its form. With ChildContent the zone draws that trigger in place of its area
// and no list: a click in the trigger opens the dialog, and the host places a FlFileList. The checks of Accept, MaxSize and MaxFiles are a courtesy
// to the user; a server checks again whatever it is sent. MaxBatch bounds the work of one choice, not what the zone holds.
public sealed partial class FlFileDropZone : IFlFieldControl
{
    [Parameter] public bool Multiple { get; set; }
    [Parameter] public string? Accept { get; set; }
    [Parameter] public long? MaxSize { get; set; }
    [Parameter] public int? MaxFiles { get; set; }
    [Parameter] public int MaxBatch { get; set; } = 100;
    [Parameter] public string? Title { get; set; }
    [Parameter] public string? Help { get; set; }
    [Parameter] public bool Disabled { get; set; }
    [Parameter] public EventCallback<IReadOnlyList<FlFile>> OnFilesAdded { get; set; }
    [Parameter] public EventCallback<FlFile> OnRetry { get; set; }
    [Parameter] public EventCallback<FlFile> OnRemove { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }
    [Parameter] public bool AreaOnDrag { get; set; }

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
    // How many times the host has passed parameters, so a choice can tell whether the host has rendered since it came.
    private int _passes;
    // The current generation renders last, so it is the one this keeps.
    private InputFile? _input;
    // How many files of the last choice were beyond MaxBatch.
    private int _leftOut;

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

    private IEnumerable<int> Generations => [.. _choices.Select(choice => choice.Generation).Distinct(), _generation];

    private string RootClass => FlFieldBinding.WithHostClass("fl-file-drop-zone", AdditionalAttributes);
    private string? NameAttribute => string.IsNullOrEmpty(NameAttributeValue) ? null : NameAttributeValue;
    private string? LeftOutText => _leftOut switch
    {
        0 => null,
        1 => Services.GetText(FlText.FileOneMoreNotAdded),
        _ => Services.GetText(FlText.FileMoreNotAdded, _leftOut),
    };
    private string? HelpId => string.IsNullOrWhiteSpace(Help) || _binding.Id is null ? null : $"{_binding.Id}__hint";

    public ValueTask<bool> FocusAsync(bool preventScroll = false) => FlFocus.FocusAsync(RendererInfo.IsInteractive, !Disabled && ChildContent is null, _input?.Element, preventScroll);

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
        Set("aria-describedby", _binding.DescribedBy(AdditionalAttributes, HelpId));
        if (ChildContent is not null && !IsStatic)
        {
            // The host's button is the control for the keyboard and for assistive technology.
            attributes["tabindex"] = "-1";
            attributes["aria-hidden"] = "true";
        }
        return attributes;

        void Set(string name, object? value)
        {
            if (value is not null)
            {
                attributes[name] = value;
            }
        }
    }

    internal static string SizeText(IServiceProvider services, long size) => size < 1048576
        ? services.GetText(FlText.FileSizeKilobytes, Math.Ceiling(size / 1024d))
        : services.GetText(FlText.FileSizeMegabytes, size / 1048576d);

    protected override void OnParametersSet()
    {
        AdditionalAttributes = FlFieldBinding.WithCanonicalName(AdditionalAttributes);
        if (MaxSize <= 0 || MaxFiles <= 0)
        {
            throw new InvalidOperationException("MaxSize and MaxFiles must be greater than 0, or omitted.");
        }
        if (MaxBatch <= 0)
        {
            throw new InvalidOperationException("MaxBatch must be greater than 0.");
        }
        if (MaxFiles > 1 && !Multiple)
        {
            throw new InvalidOperationException("A FlFileDropZone takes one file unless Multiple is set, so MaxFiles needs Multiple.");
        }
        if (AreaOnDrag && ChildContent is null)
        {
            throw new InvalidOperationException("AreaOnDrag shows the area of a FlFileDropZone that has a trigger in its place, so it needs ChildContent.");
        }
        if (Files.Any(file => file is null) || Files.DistinctBy(file => file.Id, StringComparer.Ordinal).Count() != Files.Count)
        {
            throw new InvalidOperationException("The files of a FlFileDropZone must have unique ids.");
        }
        // A choice leaves once the host has held one of its files and holds none any more. Until the host has passed the
        // list that came of a choice, an older list says nothing about it: a host may store the new one after an await.
        _passes++;
        _choices.RemoveAll(choice =>
        {
            bool held = Holds(choice);
            choice.Seen |= held;
            return choice.Seen && !held;
        });

        string? ariaLabel = FlFieldBinding.HostValue(AdditionalAttributes, "aria-label")?.ToString();
        string? labelledBy = FlFieldBinding.HostValue(AdditionalAttributes, "aria-labelledby")?.ToString();
        _binding.Update(Field, FieldIdentifier, AdditionalAttributes, Services, !string.IsNullOrWhiteSpace(ariaLabel) ? ariaLabel : labelledBy);
    }

    // The generation is that of the input that raised the change, which holds the files: a retired input may raise one
    // that the server hears after it rendered the new input.
    private async Task OnChosenAsync(InputFileChangeEventArgs args, int generation)
    {
        if (args.FileCount == 0)
        {
            return;
        }
        // The script treats an input that took files as busy, so it gives way also when the zone takes none of them.
        if (generation == _generation)
        {
            _generation++;
        }
        if (Disabled)
        {
            return;
        }
        IReadOnlyList<IBrowserFile> chosen = args.GetMultipleFiles(args.FileCount);
        // A drop can bring several files to an input that takes one; the dialog of the browser would have given one.
        // A large choice is cut at MaxBatch, which bounds the rows; the files beyond it are only counted.
        _leftOut = Multiple ? Math.Max(0, chosen.Count - MaxBatch) : 0;
        chosen = [.. chosen.Take(Multiple ? MaxBatch : 1)];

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

        var choice = new Choice(generation, chosen, _passes);
        _choices.Add(choice);
        // What CurrentValue does, keeping the task of the host, which may store the list after an await.
        Value = files;
        Task stored = ValueChanged.InvokeAsync(files);
        EditContext?.NotifyFieldChanged(FieldIdentifier);
        foreach (FlFile file in replaced.Where(file => file.Status != FlFileStatus.Rejected))
        {
            await OnRemove.InvokeAsync(file);
        }
        if (added.Count > 0)
        {
            await OnFilesAdded.InvokeAsync(added);
        }
        await stored;
        // The host has answered once its handlers are done. If it rendered since and holds none of the files, it refused
        // them, filtered them out or stored them as data of its own, and no later list brings them back.
        if (_passes != choice.Passes && !Holds(choice))
        {
            _choices.Remove(choice);
        }
    }

    private bool Holds(Choice choice) => Files.Any(file => file.BrowserFile is { } inBrowser && choice.Files.Contains(inBrowser));

    private string? Rejection(IBrowserFile file, int held)
    {
        if (!Accepts(file))
        {
            return Services.GetText(FlText.FileTypeRejected);
        }
        if (file.Size > MaxSize)
        {
            return Services.GetText(FlText.FileTooLarge, SizeText(Services, MaxSize.Value));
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

    private sealed class Choice(int generation, IReadOnlyList<IBrowserFile> files, int passes)
    {
        public int Generation { get; } = generation;
        public IReadOnlyList<IBrowserFile> Files { get; } = files;
        public int Passes { get; } = passes;
        public bool Seen { get; set; }
    }
}
