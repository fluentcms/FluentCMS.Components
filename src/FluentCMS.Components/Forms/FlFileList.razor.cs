using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components;

// The list of the files of a FlFileDropZone, which the zone draws under its area, and which a host places where it
// wants for a zone that has a trigger in place of its area. It takes a file out of Files when it is removed, as the
// zone does, and then tells the host; a refused file leaves without OnRemove.
public sealed partial class FlFileList
{
    [Parameter] public IReadOnlyList<FlFile>? Files { get; set; }
    [Parameter] public EventCallback<IReadOnlyList<FlFile>> FilesChanged { get; set; }
    [Parameter] public bool Disabled { get; set; }
    [Parameter] public EventCallback<FlFile> OnRetry { get; set; }
    [Parameter] public EventCallback<FlFile> OnRemove { get; set; }
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    [Inject] private IServiceProvider Services { get; set; } = default!;

    private static readonly HashSet<string> OwnedAttributes = new(StringComparer.OrdinalIgnoreCase) { "class", "aria-label", "aria-live" };

    // Without an interactive mode the buttons would do nothing, so the files are listed alone, and only when there are any.
    private bool IsStatic => !RendererInfo.IsInteractive && AssignedRenderMode is null;
    private IReadOnlyList<FlFile> Shown => Files ?? [];
    private string RootClass => FlFieldBinding.WithHostClass("fl-file-drop-zone__list", AdditionalAttributes);
    private IEnumerable<KeyValuePair<string, object>>? HostAttributes => FlFieldBinding.Except(AdditionalAttributes, OwnedAttributes);
    private string? AriaLabel => FlFieldBinding.HostValue(AdditionalAttributes, "aria-label")?.ToString() is { Length: > 0 } label ? label : null;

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

    private string SizeText(long size) => FlFileDropZone.SizeText(Services, size);

    protected override void OnParametersSet()
    {
        if (Shown.Any(file => file is null) || Shown.DistinctBy(file => file.Id, StringComparer.Ordinal).Count() != Shown.Count)
        {
            throw new InvalidOperationException("The files of a FlFileList must have unique ids.");
        }
    }

    private async Task RemoveAsync(FlFile file)
    {
        if (Disabled || !Shown.Contains(file))
        {
            return;
        }
        IReadOnlyList<FlFile> rest = [.. Shown.Where(other => !ReferenceEquals(other, file))];
        Files = rest;
        await FilesChanged.InvokeAsync(rest);
        if (file.Status != FlFileStatus.Rejected)
        {
            await OnRemove.InvokeAsync(file);
        }
    }

    private Task RetryAsync(FlFile file) => Disabled || !Shown.Contains(file) ? Task.CompletedTask : OnRetry.InvokeAsync(file);
}
