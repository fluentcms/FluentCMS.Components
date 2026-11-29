using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace FluentCMS.Components;

public sealed partial class FlPagination
{
    [Parameter] public int Page { get; set; } = 1;
    [Parameter] public int PageSize { get; set; } = 10;
    [Parameter] public int TotalItems { get; set; }
    [Parameter] public Func<int, string>? Href { get; set; }
    [Parameter] public EventCallback<int> PageChanged { get; set; }
    [Parameter] public IReadOnlyList<int> PageSizes { get; set; } = [];
    [Parameter] public EventCallback<int> PageSizeChanged { get; set; }
    [Parameter] public string? PageSizeForm { get; set; }
    [Parameter] public string PageSizeName { get; set; } = "size";
    [Parameter] public string? Label { get; set; }
    [Parameter] public bool ShowRange { get; set; } = true;
    [Parameter] public bool ShowPages { get; set; } = true;
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    [Inject] private IServiceProvider Services { get; set; } = default!;

    private static readonly HashSet<string> Owned = new(StringComparer.OrdinalIgnoreCase) { "class", "role", "aria-label", "aria-labelledby" };
    private IReadOnlyList<int?> _window = [];
    private readonly List<int> _sizes = [];
    private int PageCount => TotalItems == 0 ? 0 : (TotalItems - 1) / PageSize + 1;
    private int CurrentPage => Math.Clamp(Page, 1, Math.Max(1, PageCount));
    private int? PreviousPage => CurrentPage > 1 ? CurrentPage - 1 : null;
    private int? NextPage => CurrentPage < PageCount ? CurrentPage + 1 : null;
    private string SizeValue => Value(PageSize);
    private string NavigationLabel => Label ?? Services.GetText(FlText.PaginationNavigation);
    private string CssClass => "fl-pagination" + FlBadge.HostClass(AdditionalAttributes);
    private IEnumerable<KeyValuePair<string, object>>? HostAttributes => AdditionalAttributes?.Where(attribute => !Owned.Contains(attribute.Key));

    private string Range => TotalItems == 0 ? Services.GetText(FlText.PaginationEmpty)
        : Services.GetText(FlText.PaginationRange, (CurrentPage - 1L) * PageSize + 1, Math.Min((long)CurrentPage * PageSize, TotalItems), TotalItems);

    protected override void OnParametersSet()
    {
        if (PageSize < 1 || TotalItems < 0)
        {
            throw new InvalidOperationException("Pagination needs a positive PageSize and a nonnegative TotalItems.");
        }
        if (Href is not null && PageChanged.HasDelegate || Href is null && !PageChanged.HasDelegate && PageCount > 1)
        {
            throw new InvalidOperationException("Provide Href for native page links or PageChanged for in-place controls, not both.");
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

    private static int?[] VisiblePages(int page, int count) => count switch
    {
        <= 7 => [.. Enumerable.Range(1, count).Select(number => (int?)number)],
        _ when page <= 4 => [1, 2, 3, 4, 5, null, count],
        _ when page >= count - 3 => [1, null, count - 4, count - 3, count - 2, count - 1, count],
        _ => [1, null, page - 1, page, page + 1, null, count],
    };

    private string Destination(int page)
    {
        string destination = Href!(page);
        return !string.IsNullOrWhiteSpace(destination) ? destination
            : throw new InvalidOperationException("Href must return a real destination for each available page.");
    }

    private EventCallback<MouseEventArgs> PageHandler(int? page) => page is int target && target != CurrentPage && PageChanged.HasDelegate
        ? EventCallback.Factory.Create<MouseEventArgs>(this, () => PageChanged.InvokeAsync(target)) : default;

    private Task RequestSizeAsync(string? value) => int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int size)
        && size != PageSize && _sizes.Contains(size) ? PageSizeChanged.InvokeAsync(size) : Task.CompletedTask;

    private static string Value(int number) => number.ToString(CultureInfo.InvariantCulture);

    [SuppressMessage("Globalization", "CA1305", Justification = "Page and size labels follow the same UI culture as the range and accessible names.")]
    private static string Display(int number) => number.ToString("N0", CultureInfo.CurrentUICulture);
}
