using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace FluentCMS.Components;

public sealed partial class FlPagination
{
    [Parameter] public long Page { get; set; } = 1;
    [Parameter] public int PageSize { get; set; } = 10;
    [Parameter] public long TotalItems { get; set; }
    [Parameter] public Func<long, string>? PageHref { get; set; }
    [Parameter] public EventCallback<long> PageChanged { get; set; }
    [Parameter] public IReadOnlyList<int> PageSizes { get; set; } = [];
    [Parameter] public EventCallback<int> PageSizeChanged { get; set; }
    [Parameter] public string? PageSizeForm { get; set; }
    [Parameter] public string PageSizeName { get; set; } = "size";
    [Parameter] public string? Label { get; set; }
    [Parameter] public bool ShowRange { get; set; } = true;
    [Parameter] public bool ShowPages { get; set; } = true;
    [Parameter] public bool ShowPageCount { get; set; }
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    [Inject] private IServiceProvider Services { get; set; } = default!;

    private static readonly HashSet<string> Owned = new(StringComparer.OrdinalIgnoreCase) { "class", "role", "aria-label", "aria-labelledby" };
    private IReadOnlyList<long?> _window = [];
    private readonly List<int> _sizes = [];
    private long PageCount => TotalItems == 0 ? 0 : (TotalItems - 1) / PageSize + 1;
    private long CurrentPage => Math.Clamp(Page, 1, Math.Max(1, PageCount));
    private long? PreviousPage => CurrentPage > 1 ? CurrentPage - 1 : null;
    private long? NextPage => CurrentPage < PageCount ? CurrentPage + 1 : null;
    // The page before the current one is full, so its last item is below the total and the sum cannot overflow.
    private long FirstItem => (CurrentPage - 1) * PageSize + 1;
    private long LastItem => FirstItem - 1 + Math.Min(PageSize, TotalItems - (FirstItem - 1));
    private string SizeValue => Value(PageSize);
    private string NavigationLabel => Label ?? Services.GetText(FlText.PaginationNavigation);
    private string CssClass => "fl-pagination" + FlBadge.HostClass(AdditionalAttributes);
    private IEnumerable<KeyValuePair<string, object>>? HostAttributes => AdditionalAttributes?.Where(attribute => !Owned.Contains(attribute.Key));

    private string Range => TotalItems == 0 ? Services.GetText(FlText.PaginationEmpty)
        : Services.GetText(FlText.PaginationRange, FirstItem, LastItem, TotalItems);

    private string? PageOf => ShowPageCount && PageCount > 0 ? Services.GetText(FlText.PaginationPageOf, CurrentPage, PageCount) : null;

    protected override void OnParametersSet()
    {
        if (PageSize < 1 || TotalItems < 0)
        {
            throw new InvalidOperationException("Pagination needs a positive PageSize and a nonnegative TotalItems.");
        }
        if (PageHref is not null && PageChanged.HasDelegate || PageHref is null && !PageChanged.HasDelegate && PageCount > 1)
        {
            throw new InvalidOperationException("Provide PageHref for native page links or PageChanged for in-place controls, not both.");
        }
        if (Label is not null && string.IsNullOrWhiteSpace(Label))
        {
            throw new InvalidOperationException("A pagination Label must not be blank.");
        }

        _sizes.Clear();
        if (PageSizes.Count > 0)
        {
            bool hasForm = !string.IsNullOrWhiteSpace(PageSizeForm);
            if (hasForm == PageSizeChanged.HasDelegate || hasForm && string.IsNullOrWhiteSpace(PageSizeName))
            {
                throw new InvalidOperationException("PageSizes needs a named PageSizeForm or a PageSizeChanged callback, not both.");
            }
            var choices = new HashSet<int>();
            foreach (int size in PageSizes)
            {
                if (size < 1 || !choices.Add(size))
                {
                    throw new InvalidOperationException("PageSizes must contain unique positive values.");
                }
                _sizes.Add(size);
            }
            if (!choices.Contains(PageSize))
            {
                _sizes.Add(PageSize);
            }
        }
        _window = ShowPages ? VisiblePages(CurrentPage, PageCount) : [];
    }

    private static long?[] VisiblePages(long page, long count) => count switch
    {
        <= 7 => [.. Enumerable.Range(1, (int)count).Select(number => (long?)number)],
        _ when page <= 4 => [1, 2, 3, 4, 5, null, count],
        _ when page >= count - 3 => [1, null, count - 4, count - 3, count - 2, count - 1, count],
        _ => [1, null, page - 1, page, page + 1, null, count],
    };

    private string Destination(long page)
    {
        string destination = PageHref!(page);
        return !string.IsNullOrWhiteSpace(destination) ? destination
            : throw new InvalidOperationException("PageHref must return a real destination for each available page.");
    }

    private EventCallback<MouseEventArgs> PageHandler(long? page) => page is long target && target != CurrentPage && PageChanged.HasDelegate
        ? EventCallback.Factory.Create<MouseEventArgs>(this, () => PageChanged.InvokeAsync(target)) : default;

    private Task RequestSizeAsync(string? value) => int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int size)
        && size != PageSize && _sizes.Contains(size) ? PageSizeChanged.InvokeAsync(size) : Task.CompletedTask;

    private static string Value(int number) => number.ToString(CultureInfo.InvariantCulture);

    [SuppressMessage("Globalization", "CA1305", Justification = "Page and size labels follow the same UI culture as the range and accessible names.")]
    private static string Display(long number) => number.ToString("N0", CultureInfo.CurrentUICulture);
}
