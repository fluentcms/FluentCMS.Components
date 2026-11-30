namespace FluentCMS.Components;

internal sealed class EnglishTextProvider : IFlTextProvider
{
    internal static EnglishTextProvider Instance { get; } = new();

    public string GetText(FlText text) => text switch
    {
        FlText.Close => "Close",
        FlText.Loading => "Loading",
        FlText.Clear => "Clear",
        FlText.ShowPassword => "Show password",
        FlText.Decrease => "Decrease",
        FlText.Increase => "Increase",
        FlText.InvalidDate => "Enter a date for {0}.",
        FlText.InvalidDateTime => "Enter a date and time for {0}.",
        FlText.InvalidTime => "Enter a time for {0}.",
        FlText.Remove => "Remove {0}",
        FlText.TableEmpty => "No records to show.",
        FlText.TableSelectPage => "Select all rows on this page",
        FlText.TableSelectRow => "Select {0}",
        FlText.TableSortAscending => "Sort key {0}, ascending",
        FlText.TableSortDescending => "Sort key {0}, descending",
        FlText.Breadcrumb => "Breadcrumb",
        FlText.ShowOneMoreLevel => "Show 1 more level",
        FlText.ShowMoreLevels => "Show {0} more levels",
        FlText.SkipToContent => "Skip to content",
        FlText.OpenNavigation => "Open navigation",
        FlText.CloseNavigation => "Close navigation",
        FlText.Navigation => "Navigation",
        FlText.PaginationEmpty => "No items",
        FlText.PaginationNavigation => "Pagination",
        FlText.PaginationNext => "Next page",
        FlText.PaginationPage => "Page {0:N0}",
        FlText.PaginationPageSize => "Rows per page",
        FlText.PaginationPrevious => "Previous page",
        FlText.PaginationRange => "{0:N0} to {1:N0} of {2:N0}",
        FlText.InvalidNumber => "Enter a number for {0}.",
        FlText.ComboboxEmpty => "No option matches.",
        FlText.ComboboxOptions => "Options",
        FlText.ComboboxSearching => "Searching…",
        FlText.ComboboxShowOptions => "Show options",
        FlText.TreeItems => "{0:N0} items",
        FlText.TreeOneItem => "1 item",
        FlText.TreeEmpty => "No items",
        FlText.TreeRetry => "Could not load. Try again",
        FlText.TreeLoadFailed => "{0} could not be loaded",
        FlText.Notifications => "Notifications",
        _ => throw new ArgumentOutOfRangeException(nameof(text), text, "No English text is defined."),
    };
}
