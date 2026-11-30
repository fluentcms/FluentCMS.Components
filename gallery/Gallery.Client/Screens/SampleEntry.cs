using System.ComponentModel.DataAnnotations;
using System.Globalization;
using FluentCMS.Components;

namespace Gallery.Client.Screens;

public sealed record SampleLocale(string Code, string Name, string NativeName);

public sealed record EntryVersion(int Number, string Actor, string? Initials, FlIconDefinition? Icon, int Category, string Verb, DateTime At, string Origin,
    FlBadgeTone Tone = FlBadgeTone.Neutral, bool Live = false);

// What the form of the entry editor edits: the values of one entry in one locale. The properties can be set, since a
// native submission binds them by name.
public sealed record SampleBlock(string Key, string Name);

public sealed class EntryDraft
{
    [Required(ErrorMessage = "Enter a title.")]
    [StringLength(200, ErrorMessage = "Use no more than 200 characters for the title.")]
    public string? Title { get; set; }

    public string? Slug { get; set; }
    public string? Body { get; set; }
    public string? HeroHeading { get; set; }
    public string? HeroSubheading { get; set; }
    public string? QuoteText { get; set; }
    public string? QuoteBy { get; set; }
    public string? GalleryTitle { get; set; }

    [Range(1, 6, ErrorMessage = "Enter a number of columns from 1 to 6.")]
    public int? GalleryColumns { get; set; }

    [StringLength(70, ErrorMessage = "Use no more than 70 characters for the meta title.")]
    public string? MetaTitle { get; set; }

    [StringLength(160, ErrorMessage = "Use no more than 160 characters for the meta description.")]
    public string? MetaDescription { get; set; }

    public string? Author { get; set; }
    public string[] Tags { get; set; } = [];
    public string? Category { get; set; }
    public DateTime? PublishedOn { get; set; }
    public string? AltText { get; set; }

    // The keys of the blocks in their order, separated by commas.
    public string? Blocks { get; set; } = SampleEntry.DefaultBlocks;

    // The two fields of the schedule popover. They are part of the form so that a native submission carries them.
    public string? ScheduleAction { get; set; }
    public DateTime? ScheduleAt { get; set; }

    public EntryDraft Copy() => (EntryDraft)MemberwiseClone();

    // The schedule fields are an answer to a question, not a part of the entry, so they do not count as a change of it.
    public bool SameEntryAs(EntryDraft other) =>
        (Title, Slug, Body, HeroHeading, HeroSubheading, QuoteText, QuoteBy, GalleryTitle, GalleryColumns, MetaTitle, MetaDescription, Author, Category, PublishedOn, AltText)
        == (other.Title, other.Slug, other.Body, other.HeroHeading, other.HeroSubheading, other.QuoteText, other.QuoteBy, other.GalleryTitle, other.GalleryColumns,
            other.MetaTitle, other.MetaDescription, other.Author, other.Category, other.PublishedOn, other.AltText)
        && Tags.SequenceEqual(other.Tags) && SampleEntry.BlockOrder(Blocks).SequenceEqual(SampleEntry.BlockOrder(other.Blocks));
}

// What the editor knows of an entry beside the values of its form: the article of the sample it stands for, its
// version and what happened to it. A sample action replaces it; nothing is stored.
public sealed record SampleEntryState(Article Article, string Type, int Version, IReadOnlyList<EntryVersion> History, bool IsNew = false)
{
    public IReadOnlyDictionary<string, SampleSchedule> Schedules { get; init; } = new Dictionary<string, SampleSchedule>();
    public string Saved { get; init; } = "";
    public bool Trashed { get; init; }

    public LocaleState State(string locale) => locale switch
    {
        "fr" => Article.Fr,
        "de" => Article.De,
        _ => Article.En,
    };

    public SampleEntryState With(string locale, LocaleState state) => this with
    {
        Article = locale switch
        {
            "fr" => Article with { Fr = state },
            "de" => Article with { De = state },
            _ => Article with { En = state },
        },
    };

    public SampleEntryState WithSchedule(string locale, SampleSchedule? schedule)
    {
        Dictionary<string, SampleSchedule> schedules = new(Schedules);
        if (schedule is null)
        {
            schedules.Remove(locale);
        }
        else
        {
            schedules[locale] = schedule;
        }
        return this with { Schedules = schedules };
    }
}

// The sample data of the entry editor. An entry is an article of SampleContent with the texts an editor needs; the
// first article is the entry of design/system/screens/entry-editor.html, and the others follow from their record.
public static class SampleEntry
{
    public const string DefaultBlocks = "hero,quote,gallery";

    public static readonly IReadOnlyList<SampleBlock> Blocks = [new("hero", "Hero"), new("quote", "Quote"), new("gallery", "Gallery")];

    // The blocks in the order a draft names, as far as it names blocks; one it leaves out keeps its place after them.
    public static IReadOnlyList<SampleBlock> BlockOrder(string? keys)
    {
        string[] named = [.. SampleContent.Keys(keys).Where(key => Blocks.Any(block => block.Key == key)).Distinct()];
        return [.. named.Select(key => Blocks.First(block => block.Key == key)), .. Blocks.Where(block => !named.Contains(block.Key))];
    }

    public const string DefaultType = "article";
    public const string TimeZone = "Europe/Berlin";

    public static readonly IReadOnlyList<SampleLocale> Locales = [new("en", "English", "English"), new("fr", "French", "Français"), new("de", "German", "Deutsch")];

    // The content types a new entry can have. Only articles are in the sample; a new entry of another type is the same form.
    public static readonly IReadOnlyList<(string Key, string Name, FlIconDefinition Icon)> Types =
    [
        ("article", "Article", FlIcons.FileText), ("author", "Author", FlIcons.User), ("page", "Page", FlIcons.Layers),
        ("event", "Event", FlIcons.Calendar), ("tag", "Tag", FlIcons.Tag),
    ];

    public static readonly IReadOnlyList<FlComboboxOption> Authors =
    [
        new("ada", "Ada Lindqvist") { Note = "Editor" }, new("elena", "Elena Marsh") { Note = "Super Admin" }, new("jonas", "Jonas Weber") { Note = "Author" },
        new("marta", "Marta Okafor") { Note = "Author" }, new("priya", "Priya Nair") { Note = "Author" }, new("tomas", "Tomas Berg") { Note = "Translator" },
        new("agent", "Content Agent") { Note = "MCP client" },
    ];

    public static readonly IReadOnlyList<FlComboboxOption> Tags =
    [
        new("releases", "Releases"), new("product", "Product"), new("editor", "Editor"), new("engineering", "Engineering"), new("guides", "Guides"),
        new("localization", "Localization"), new("media", "Media"), new("scheduling", "Scheduling"),
    ];

    public static readonly IReadOnlyList<FlSelectOption> Categories = [.. SampleContent.Categories.Select(category => new FlSelectOption(category, category))];

    public static readonly IReadOnlyList<FlRadioOption> ScheduleActions = [new("publish", "Publish"), new("unpublish", "Unpublish")];

    public static SampleLocale Locale(string? code) => Locales.FirstOrDefault(locale => locale.Code == code) ?? Locales[0];

    public static string TypeName(string type) => Types.FirstOrDefault(known => known.Key == type) is { Name: { } name } ? name : "Article";

    public static SampleEntryState? Find(string? id)
    {
        int index = id is null ? 0 : SampleContent.Articles.ToList().FindIndex(article => article.Id == id);
        if (index < 0)
        {
            return null;
        }
        Article article = SampleContent.Articles[index];
        int version = index == 0 ? 14 : 2 + index % 12;
        Dictionary<string, SampleSchedule> schedules = [];
        if (article.Schedule is { } schedule)
        {
            schedules["en"] = schedule;
        }
        return new(article, DefaultType, version, History(article, index, version))
        {
            Schedules = schedules,
            Saved = $"Saved {SampleContent.UpdatedText(article.Updated)} by {article.Author.Name}",
        };
    }

    public static SampleEntryState New(string? type)
    {
        string key = Types.Any(known => known.Key == type) ? type! : DefaultType;
        var article = new Article("", "", LocaleState.Missing, LocaleState.Missing, LocaleState.Missing, SampleContent.Elena, "News", SampleContent.Now);
        return new(article, key, 0, [], IsNew: true) { Saved = "Not saved yet" };
    }

    public static EntryDraft Draft(SampleEntryState entry, string locale)
    {
        Article article = entry.Article;
        if (entry.IsNew)
        {
            return new EntryDraft { Author = article.Author.Key, Category = article.Category, GalleryColumns = 3, ScheduleAction = "publish" };
        }

        bool reference = article == SampleContent.Articles[0];
        bool written = entry.State(locale) != LocaleState.Missing;
        string title = !written ? "" : locale switch
        {
            "fr" => reference ? "Les nouveautés de la version de printemps" : article.Title + " (français)",
            "de" => reference ? "Was die Frühjahrsversion bringt" : article.Title + " (Deutsch)",
            _ => article.Title,
        };
        string slug = locale == "en" || !written ? article.Id : article.Id + "-" + locale;
        return new EntryDraft
        {
            Title = title,
            Slug = slug,
            Body = !written ? "" : reference ? ReferenceBody(locale) : $"{title}\n\nThis sample text stands for the body of the article. Change it and save the draft.",
            HeroHeading = reference ? "Spring is here" : article.Title,
            HeroSubheading = reference ? "A faster editor, scheduling per locale and smarter media." : "From the Northwind Journal",
            QuoteText = "We rebuilt the editor around the way teams really publish.",
            QuoteBy = "Ada Lindqvist",
            GalleryTitle = "Behind the release",
            GalleryColumns = 3,
            MetaTitle = written ? Limit($"{title} | Northwind Journal", 70) : "",
            MetaDescription = !written ? "" : reference && locale == "en"
                ? "Faster editor, scheduled publishing per locale and a media library that understands focal points: see everything that shipped in the spring release."
                : $"{title}: a story from the Northwind Journal.",
            Author = article.Author.Key,
            Tags = reference ? ["releases", "product", "editor"] : [article.Category == "Engineering" ? "engineering" : "guides"],
            Category = article.Category,
            PublishedOn = article.En == LocaleState.Draft ? null : new DateTime(2026, 11, 24, 10, 0, 0),
            AltText = locale == "en" ? "Green hills under a low spring sun" : "",
            ScheduleAction = entry.Schedules.TryGetValue(locale, out SampleSchedule? schedule) && schedule.Unpublishes ? "unpublish" : "publish",
            ScheduleAt = schedule?.At ?? new DateTime(2026, 12, 1, 9, 0, 0),
        };
    }

    public static string Words(string? body)
    {
        int words = (body ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
        return $"{words.ToString(CultureInfo.InvariantCulture)} {(words == 1 ? "word" : "words")} · about {Math.Max(1, (words + 199) / 200).ToString(CultureInfo.InvariantCulture)} min read";
    }

    private static string Limit(string text, int length) => text.Length <= length ? text : text[..length];

    private static string ReferenceBody(string locale) => locale switch
    {
        "fr" => "Le printemps est la saison où nous livrons ce que vous avez le plus demandé. Cette version apporte un éditeur plus rapide, la publication programmée par langue et une médiathèque qui comprend enfin les points focaux.",
        "de" => "Der Frühling ist die Zeit, in der wir liefern, wonach Sie am häufigsten gefragt haben. Diese Version bringt einen schnelleren Editor, geplante Veröffentlichung je Sprache und eine Mediathek, die Fokuspunkte versteht.",
        _ => """
            Spring is the season we ship the things you asked for most. This release brings a faster editor, scheduled publishing per locale, and a media library that finally understands focal points.

            A calmer editor

            We rebuilt the editor around the way teams really publish. Drafts save without getting in your way, the status of every locale sits beside the title, and a version is kept on every write, so nothing is lost when two people work on the same story.

            Scheduling is now per locale. Publish the English story on Tuesday morning and hold the French one until the translation is reviewed; the content calendar shows both.
            """,
    };

    private static EntryVersion[] History(Article article, int index, int version)
    {
        if (index == 0)
        {
            return
            [
                new(14, "Jonas Weber", "JW", null, 1, "saved", SampleContent.Now.AddMinutes(-12), "Admin"),
                new(13, "Content Agent", null, FlIcons.Bot, 5, "saved", SampleContent.Now.AddHours(-2), "MCP", FlBadgeTone.Accent),
                new(12, "Elena Marsh", "EM", null, 4, "published", new DateTime(2026, 11, 25, 15, 0, 0), "Admin", Live: true),
                new(11, "Scheduled job", null, FlIcons.Timer, 6, "published", new DateTime(2026, 11, 24, 10, 0, 0), "Job"),
            ];
        }
        SampleAuthor author = article.Author;
        bool agent = author == SampleContent.Agent;
        return
        [
            new(version, author.Name, author.Initials, agent ? FlIcons.Bot : null, author.Category, "saved", article.Updated, agent ? "MCP" : "Admin",
                agent ? FlBadgeTone.Accent : FlBadgeTone.Neutral),
            new(version - 1, "Elena Marsh", "EM", null, 4, article.En == LocaleState.Draft ? "saved" : "published", article.Updated.AddDays(-2), "Admin",
                Live: article.En is LocaleState.Published or LocaleState.Modified),
        ];
    }
}
