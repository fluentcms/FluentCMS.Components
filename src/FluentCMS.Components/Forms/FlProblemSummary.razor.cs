using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components;

// No live region: the refusal is heard once, when focus moves to it. A static page is the answer to the refused post,
// so there the summary takes focus as the page loads; in an interactive mode the host calls FocusAsync.
public sealed partial class FlProblemSummary : IDisposable
{
    [Parameter, EditorRequired] public string Title { get; set; } = "";
    [Parameter, EditorRequired] public IReadOnlyList<FlProblem> Problems { get; set; } = [];
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    [Inject] private IServiceProvider Services { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;

    private static readonly HashSet<string> OwnedAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "id", "role", "tabindex", "autofocus", "aria-labelledby", "aria-describedby", "aria-label",
        "aria-live", "aria-atomic", "aria-relevant",
    };

    private ElementReference _element;
    private string _id = "";
    private string? _reserved;
    private string? _stem;

    private IEnumerable<KeyValuePair<string, object>>? HostAttributes => FlFieldBinding.Except(AdditionalAttributes, OwnedAttributes);

    private string CssClass => FlFieldBinding.WithHostClass("fl-alert fl-alert--danger fl-problem-summary", AdditionalAttributes);

    private string TitleId => _id + "__title";

    private string ListId => _id + "__list";

    public ValueTask<bool> FocusAsync(bool preventScroll = false) =>
        FlFocus.FocusAsync(RendererInfo.IsInteractive, Problems.Count > 0, _element, preventScroll);

    protected override void OnParametersSet()
    {
        if (string.IsNullOrWhiteSpace(Title))
        {
            throw new InvalidOperationException("FlProblemSummary needs a nonblank Title that says what was refused.");
        }
        ArgumentNullException.ThrowIfNull(Problems);
        if (Problems.Any(problem => problem is null || string.IsNullOrWhiteSpace(problem.Text)))
        {
            throw new InvalidOperationException("Every FlProblem needs a nonblank Text.");
        }

        if (FlFieldBinding.HostValue(AdditionalAttributes, "id")?.ToString() is { } hostId && !string.IsNullOrWhiteSpace(hostId))
        {
            Release();
            _id = hostId;
            return;
        }
        string stem = FlIds.Stem("problems", Title);
        if (_stem != stem)
        {
            Release();
            _stem = stem;
            _reserved = FlIds.Reserve(Services, stem);
        }
        _id = _reserved!;
    }

    // The path and query of the page, not a bare fragment: a fragment alone resolves against <base href>, another page.
    private string Href(string controlId) => new Uri(Navigation.Uri).PathAndQuery + "#" + Uri.EscapeDataString(controlId);

    private void Release()
    {
        if (_reserved is not null)
        {
            FlIds.Release(Services, _reserved);
            _reserved = null;
        }
        _stem = null;
    }

    void IDisposable.Dispose() => Release();
}
