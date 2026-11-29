using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components;

public sealed partial class FlProgress
{
    [Parameter] public double? Value { get; set; }
    [Parameter] public double Max { get; set; } = 100;
    [Parameter] public string? Label { get; set; }
    [Parameter] public string? ValueText { get; set; }
    [Parameter] public bool ShowValue { get; set; }
    [Parameter] public FlBadgeTone Tone { get; set; } = FlBadgeTone.Accent;
    [Parameter] public FlSize Size { get; set; } = FlSize.Medium;
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    [Inject] private IServiceProvider Services { get; set; } = default!;

    private static readonly HashSet<string> OwnedAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "value", "max", "aria-label", "aria-valuetext", "aria-valuenow", "aria-valuemin", "aria-valuemax",
    };

    private string? HostLabel => AdditionalAttributes?
        .FirstOrDefault(a => a.Key.Equals("aria-label", StringComparison.OrdinalIgnoreCase)).Value?.ToString() is { } label && !string.IsNullOrWhiteSpace(label) ? label : null;

    // The name is the Label, or the host's own aria-label when there is no Label; the two together are rejected.
    private string? Name => Label ?? HostLabel;

    private IEnumerable<KeyValuePair<string, object>>? HostAttributes =>
        AdditionalAttributes?.Where(a => !OwnedAttributes.Contains(a.Key));

    // The figure is library-owned text, so its percent convention is the UI culture's, as for every other library text. A host that
    // renders on a server and in a client gives both the same culture; otherwise the text changes when the page becomes interactive.
    // The figure is the content of the bar, for a browser that does not draw it, and the text beside it when ShowValue is set.
    // Without a value the task runs and its end is not known, so the figure says only that.
    [SuppressMessage("Globalization", "CA1305", Justification = "The figure is library text, so it follows the UI culture like every other library text.")]
    private string Figure => ValueText
        ?? (Value is double value ? (value / Max).ToString("P0", CultureInfo.CurrentUICulture) : Services.GetText(FlText.Loading));

    private string CssClass
    {
        get
        {
            string classes = "fl-progress";
            classes += Tone switch
            {
                FlBadgeTone.Neutral => " fl-progress--neutral",
                FlBadgeTone.Success => " fl-progress--success",
                FlBadgeTone.Warning => " fl-progress--warning",
                FlBadgeTone.Danger => " fl-progress--danger",
                FlBadgeTone.Info => " fl-progress--info",
                FlBadgeTone.Pending => " fl-progress--pending",
                _ => "",
            };
            return classes + (Size == FlSize.Small ? " fl-progress--s" : "") + FlBadge.HostClass(AdditionalAttributes);
        }
    }

    protected override void OnParametersSet()
    {
        if (!(Max > 0) || double.IsInfinity(Max))
        {
            throw new InvalidOperationException("Max must be a number greater than 0.");
        }
        if (Value is double value && (double.IsNaN(value) || value < 0 || value > Max))
        {
            throw new InvalidOperationException($"Value must be from 0 to Max ({Max}); omit it when the end of the task is not known.");
        }
        if (Size == FlSize.Large)
        {
            throw new InvalidOperationException("A progress bar is Medium or Small.");
        }
        if (Label is not null && HostLabel is not null)
        {
            throw new InvalidOperationException("Give the bar a Label or an aria-label, not both.");
        }
        if (Name is null && !AdditionalAttributes.HasName())
        {
            throw new InvalidOperationException("A progress bar needs a Label, an aria-label, aria-labelledby or an id that a <label for> points at, to have a name.");
        }
        if (Label is not null && string.IsNullOrWhiteSpace(Label))
        {
            throw new InvalidOperationException("Label must contain text, or be omitted.");
        }
    }
}

internal static class FlProgressExtensions
{
    // The component cannot see whether a <label for> points at the id, so an id counts as naming it.
    internal static bool HasName(this IReadOnlyDictionary<string, object>? attributes) =>
        attributes?.Any(a => (a.Key.Equals("aria-labelledby", StringComparison.OrdinalIgnoreCase) || a.Key.Equals("id", StringComparison.OrdinalIgnoreCase))
            && !string.IsNullOrWhiteSpace(a.Value?.ToString())) == true;
}