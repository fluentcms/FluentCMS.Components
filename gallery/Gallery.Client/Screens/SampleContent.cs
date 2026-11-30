using System.Globalization;
using System.Text;

namespace Gallery.Client.Screens;

public enum LocaleState
{
    Published,
    Modified,
    Draft,
    Unpublished,
    Missing,
}

public sealed record SampleAuthor(string Key, string Name, string? Initials, int Category);

public sealed record SampleSchedule(bool Unpublishes, DateTime At, bool HasTime = true);

public sealed record Article(string Id, string Title, LocaleState En, LocaleState Fr, LocaleState De, SampleAuthor Author, string Category, DateTime Updated)
{
    public SampleSchedule? Schedule { get; init; }

    public bool NeedsTranslation => Fr == LocaleState.Missing || De == LocaleState.Missing;
}

// Author and Category hold the keys that are chosen, separated by commas: an article matches when it has one of them.
public sealed record ArticleQuery(string? Search, string? View, string? Status, string? Author, string? Category,
    IReadOnlyList<(string Key, bool Descending)> Sort, int Page, int PageSize)
{
    // The filters of the Add filter menu: SampleContent.FilterScheduled and FilterAgent.
    public IReadOnlyList<string> More { get; init; } = [];
}

public sealed record ArticlePage(IReadOnlyList<Article> Rows, int Total, int Page);

// The sample data of the reference screens: 128 articles of one site, the same on every run and in every render mode.
// The first ten are the rows of design/system/screens/content-list.html; the rest follow from their index.
public static class SampleContent
{
    public const string ViewDrafts = "drafts";
    public const string ViewScheduled = "scheduled";
    public const string ViewTranslation = "translation";
    public const string FilterScheduled = "scheduled";
    public const string FilterAgent = "mcp";

    // The moment the screens are drawn at, so that "12 min ago" is the same text in every run.
    public static readonly DateTime Now = new(2026, 11, 26, 9, 0, 0);

    public static readonly SampleAuthor Jonas = new("jonas", "Jonas Weber", "JW", 1);
    public static readonly SampleAuthor Ada = new("ada", "Ada Lindqvist", "AL", 2);
    public static readonly SampleAuthor Priya = new("priya", "Priya Nair", "PN", 3);
    public static readonly SampleAuthor Elena = new("elena", "Elena Marsh", "EM", 4);
    public static readonly SampleAuthor Agent = new("agent", "Content Agent", null, 5);

    public static readonly IReadOnlyList<SampleAuthor> Authors = [Ada, Elena, Jonas, Priya, Agent];
    public static readonly IReadOnlyList<string> Categories = ["Engineering", "Guide", "News", "Video"];
    public static readonly IReadOnlyList<string> SortKeys = ["title", "author", "category", "updated"];
    public static readonly IReadOnlyList<int> PageSizes = [10, 25, 50, 100];

    private static readonly string[] Openings =
        ["Notes on", "A guide to", "Inside", "Rethinking", "Lessons from", "Getting started with", "The case for"];

    private static readonly string[] Topics =
    [
        "content modeling", "localization workflows", "image delivery", "API versioning", "editorial calendars", "webhooks",
        "search indexing", "preview environments", "role-based access", "scheduled publishing", "structured rich text",
        "migration planning", "release management", "accessibility reviews", "performance budgets", "design tokens", "agent drafting",
    ];

    public static readonly IReadOnlyList<Article> Articles = Create();

    public static IReadOnlyList<Article> InView(IEnumerable<Article> articles, string? view) => [.. view switch
    {
        ViewDrafts => articles.Where(article => article.Author == Elena && article.En == LocaleState.Draft),
        ViewScheduled => articles.Where(article => article.Schedule is not null),
        ViewTranslation => articles.Where(article => article.NeedsTranslation),
        _ => articles,
    }];

    public static ArticlePage Query(IReadOnlyList<Article> articles, ArticleQuery query)
    {
        IEnumerable<Article> rows = InView(articles, query.View);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            string term = query.Search.Trim();
            rows = rows.Where(article => article.Title.Contains(term, StringComparison.OrdinalIgnoreCase)
                || article.Id.Contains(term, StringComparison.OrdinalIgnoreCase));
        }
        if (Enum.TryParse(query.Status, ignoreCase: true, out LocaleState status) && status != LocaleState.Missing)
        {
            rows = rows.Where(article => article.En == status);
        }
        if (Keys(query.Author) is { Length: > 0 } authors)
        {
            rows = rows.Where(article => authors.Contains(article.Author.Key));
        }
        if (Keys(query.Category) is { Length: > 0 } categories)
        {
            rows = rows.Where(article => categories.Contains(article.Category, StringComparer.OrdinalIgnoreCase));
        }
        if (query.More.Contains(FilterScheduled))
        {
            rows = rows.Where(article => article.Schedule is not null);
        }
        if (query.More.Contains(FilterAgent))
        {
            rows = rows.Where(article => article.Author == Agent);
        }
        if (query.Sort.Count > 0)
        {
            rows = rows.Order(Comparer<Article>.Create((first, second) => Compare(first, second, query.Sort)));
        }

        Article[] matches = [.. rows];
        int pages = matches.Length == 0 ? 1 : (matches.Length - 1) / query.PageSize + 1;
        int page = Math.Clamp(query.Page, 1, pages);
        return new ArticlePage([.. matches.Skip((page - 1) * query.PageSize).Take(query.PageSize)], matches.Length, page);
    }

    // The values of a query key that holds several, in the order they were chosen.
    public static string[] Keys(string? text) => (text ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public static string UpdatedText(DateTime updated)
    {
        TimeSpan age = Now - updated;
        return age.TotalMinutes < 60 ? $"{(int)age.TotalMinutes} min ago"
            : updated.Date == Now.Date ? $"{(int)age.TotalHours} h ago"
            : updated.Date == Now.Date.AddDays(-1) ? "Yesterday"
            : updated.ToString("d MMM", CultureInfo.InvariantCulture);
    }

    public static string ScheduleText(SampleSchedule schedule) =>
        (schedule.Unpublishes ? "Unpublishes " : "Publishes ") + ScheduleTime(schedule);

    public static string ScheduleTime(SampleSchedule schedule) =>
        schedule.At.ToString(schedule.HasTime ? "d MMM, HH:mm" : "d MMM", CultureInfo.InvariantCulture);

    private static int Compare(Article first, Article second, IReadOnlyList<(string Key, bool Descending)> sort)
    {
        foreach ((string key, bool descending) in sort)
        {
            (Article left, Article right) = descending ? (second, first) : (first, second);
            int order = key switch
            {
                "title" => StringComparer.OrdinalIgnoreCase.Compare(left.Title, right.Title),
                "author" => StringComparer.OrdinalIgnoreCase.Compare(left.Author.Name, right.Author.Name),
                "category" => StringComparer.OrdinalIgnoreCase.Compare(left.Category, right.Category),
                _ => left.Updated.CompareTo(right.Updated),
            };
            if (order != 0)
            {
                return order;
            }
        }
        return 0;
    }

    private static Article[] Create()
    {
        const LocaleState published = LocaleState.Published, modified = LocaleState.Modified, draft = LocaleState.Draft,
            unpublished = LocaleState.Unpublished, missing = LocaleState.Missing;

        List<Article> articles =
        [
            new("whats-new-spring-release", "What's new in the spring release", modified, draft, published, Jonas, "News", Now.AddMinutes(-12)),
            new("designing-a-content-model", "Designing a content model that lasts", published, published, missing, Ada, "Guide", Now.AddHours(-2)),
            new("release-notes-1-0", "Release notes 1.0", draft, draft, missing, Jonas, "News", Now.AddHours(-3))
            {
                Schedule = new(false, new DateTime(2026, 12, 1, 9, 0, 0)),
            },
            new("how-we-localize-at-scale", "How we localize at scale", draft, missing, missing, Agent, "Engineering", Now.AddHours(-5)),
            new("typed-content-no-magic", "Typed content, no magic", published, published, published, Ada, "Engineering", new DateTime(2026, 11, 25, 15, 0, 0)),
            new("field-guide-rich-text", "A field guide to structured rich text", draft, missing, missing, Priya, "Guide", new DateTime(2026, 11, 25, 11, 0, 0)),
            new("fabrikam-goes-headless", "Customer story: Fabrikam goes headless", published, modified, published, Ada, "Video", new DateTime(2026, 11, 24, 14, 0, 0)),
            new("migrating-from-a-page-builder", "Migrating from a page builder", published, published, draft, Jonas, "Guide", new DateTime(2026, 11, 23, 10, 0, 0))
            {
                Schedule = new(true, new DateTime(2026, 12, 31), HasTime: false),
            },
            new("image-presets-focal-points", "Image presets and focal points explained", modified, published, published, Priya, "Guide", new DateTime(2026, 11, 21, 16, 0, 0)),
            new("editors-handbook-publishing", "Editor's handbook: the publishing workflow", unpublished, unpublished, missing, Elena, "Guide", new DateTime(2026, 11, 18, 9, 30, 0)),
        ];

        SampleAuthor[] people = [Jonas, Ada, Priya, Elena];
        var start = new DateTime(2026, 11, 17, 16, 0, 0);
        // Seven openings and seventeen topics share no factor, so 118 titles are all different.
        for (int i = 0; i < 118; i++)
        {
            string title = $"{Openings[i % Openings.Length]} {Topics[i % Topics.Length]}";
            SampleAuthor author = i % 16 == 5 ? Agent : people[i % people.Length];
            LocaleState en = published, fr = published, de = published;
            if (i % 11 == 0)
            {
                en = modified;
            }
            if (i % 29 == 7)
            {
                en = fr = unpublished;
            }
            if (author == Elena && i % 16 == 3 && i < 115)
            {
                en = fr = de = draft;
            }
            if (i % 18 == 4)
            {
                de = missing;
            }
            if (i % 18 == 13)
            {
                fr = missing;
            }

            var article = new Article(Slug(title), title, en, fr, de, author, Categories[(i * 3 + i / 5) % Categories.Count], start.AddHours(-9 * i));
            articles.Add(i == 2
                ? article with { En = draft, Schedule = new(false, new DateTime(2026, 12, 3, 8, 0, 0)) }
                : article);
        }
        return [.. articles];
    }

    private static string Slug(string title)
    {
        var slug = new StringBuilder(title.Length);
        foreach (char letter in title.ToLowerInvariant())
        {
            slug.Append(char.IsAsciiLetterOrDigit(letter) ? letter : '-');
        }
        return slug.ToString();
    }
}
