using System.Text;
using System.Text.RegularExpressions;
using static System.FormattableString;

namespace FluentCMS.Components.Tests.Reference;

// Writes the files of docs/components from the pages of the gallery and from the source of the components, so that the
// reference is never written by hand. ComponentReferenceTests fails when the committed files differ from this output.
internal static partial class ComponentReference
{
    private static readonly string[] LevelRows = ["Level", "Static fallback", "Static form", "With no script"];
    private static readonly string[] KeyRows = ["Keyboard", "Keys", "ARIA and keys", "Keys and focus"];

    private const int MaxExampleLines = 30;

    public const string Regenerate = "$env:FLUENTCMS_WRITE_REFERENCE = '1'; dotnet test --project tests/FluentCMS.Components.Tests --filter-class \"*ComponentReferenceTests\"";

    public static string FindRoot()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "FluentCMS.Components.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("The root of the repository is not above the test assembly.");
    }

    // The files of docs/components, by the name of the file.
    public static IReadOnlyDictionary<string, string> Generate(string root)
    {
        string chrome = Path.Combine(root, "gallery", "Gallery.Client", "Chrome");
        IReadOnlyDictionary<string, string> meanings = GalleryPageReader.LevelMeanings(File.ReadAllText(Path.Combine(chrome, "GalleryPage.razor")));
        Dictionary<string, string> files = ReferencePages.All.ToDictionary(page => page.Route, page => page.File + ".md");
        string[] sources = Directory.EnumerateFiles(Path.Combine(root, "src", "FluentCMS.Components"), "*", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .ToArray();

        var output = new SortedDictionary<string, string>(StringComparer.Ordinal);
        List<(ReferencePage Page, GalleryPageModel Model)> pages = [];
        foreach (ReferencePage page in ReferencePages.All)
        {
            string razor = File.ReadAllText(Path.Combine(root, "gallery", "Gallery.Client", "Pages", PageFile(page.Route)));
            GalleryPageModel model;
            try
            {
                model = GalleryPageReader.Read(razor, route => files.GetValueOrDefault(route));
            }
            catch (InvalidOperationException error)
            {
                throw new InvalidOperationException($"The gallery page '{page.Route}' cannot be read: {error.Message}", error);
            }

            if (model.Level.Length == 0)
            {
                throw new InvalidOperationException($"The page '{page.Route}' declares no level.");
            }

            pages.Add((page, model));
            output[files[page.Route]] = Page(page, model, meanings, ThrowsOf(page, sources));
        }

        output["README.md"] = Index(pages, meanings);

        // A checkout on Windows may have CRLF in the pages and in this file, and the committed files have LF.
        return output.ToDictionary(file => file.Key, file => file.Value.Replace("\r\n", "\n", StringComparison.Ordinal));
    }

    // The file of Pages/ for a route: the route in Pascal case, apart from the pages that are named for what they hold.
    private static string PageFile(string route) => route switch
    {
        "choices" => "Choices.razor",
        "date-time" => "DateTimeFields.razor",
        _ => string.Concat(route.Split('-').Select(part => char.ToUpperInvariant(part[0]) + part[1..])) + ".razor",
    };

    private static string Page(ReferencePage page, GalleryPageModel model, IReadOnlyDictionary<string, string> meanings, List<(string Type, string Message)> throws)
    {
        List<ExampleUnit> examples = ChooseExamples(model, page.Examples);
        PageSection[] parameters = model.Sections.Where(section => section.Blocks.OfType<ParameterBlock>().Any()).ToArray();
        SpecRow[] spec = model.Sections.SelectMany(section => section.Blocks.OfType<SpecBlock>()).SelectMany(block => block.Rows).ToArray();
        SpecRow[] levelRows = spec.Where(row => LevelRows.Contains(row.Name)).Select(row => TrimLevel(row, model.Level)).ToArray();
        SpecRow[] keyRows = spec.Where(row => KeyRows.Contains(row.Name)).ToArray();
        SpecRow[] otherRows = spec.Where(row => !LevelRows.Contains(row.Name) && !KeyRows.Contains(row.Name)).ToArray();

        var text = new StringBuilder();
        text.Append(Invariant($"# {model.Title}\n\n"));
        if (model.Lede.Length > 0)
        {
            text.Append(model.Lede).Append("\n\n");
        }

        text.Append(Invariant($"- **Components:** {string.Join(", ", page.Components.Select(Markdown.Code))}\n"));
        text.Append(Invariant($"- **Level:** {model.Level}. {meanings[model.Level]}\n\n"));

        if (levelRows.Length > 0)
        {
            text.Append("## Level and the static fallback\n\n");
            AppendSpec(text, levelRows);
        }

        if (examples.Count > 0)
        {
            text.Append("## Examples\n\n");
            string? section = null;
            foreach (ExampleUnit unit in examples)
            {
                if (unit.Section != section)
                {
                    section = unit.Section;
                    text.Append(Invariant($"### {Title(section)}\n\n"));
                }

                AppendBlocks(text, unit.Blocks, 4);
            }
        }

        if (parameters.Length > 0)
        {
            text.Append("## Parameters\n\n");
            foreach (PageSection section in parameters)
            {
                bool named = section.Title != "Parameters";
                if (named)
                {
                    text.Append(Invariant($"### {Title(section.Title)}\n\n"));
                }

                AppendBlocks(text, section.Blocks, named ? 4 : 3);
            }
        }

        if (keyRows.Length > 0)
        {
            text.Append("## Keyboard and ARIA\n\n");
            AppendSpec(text, keyRows);
        }

        if (otherRows.Length > 0)
        {
            text.Append("## Spec\n\n");
            AppendSpec(text, otherRows);
        }

        if (throws.Count > 0)
        {
            text.Append("## Throws\n\n");
            text.Append("The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.\n\n");
            foreach ((string type, string message) in throws)
            {
                text.Append(Invariant($"- {message}{(type == "InvalidOperationException" ? "" : $" (`{type}`)")}\n"));
            }

            text.Append('\n');
        }

        text.Append("## See also\n\n");
        text.Append("- [All components](README.md)\n");
        text.Append("- [Render modes](../guides/render-modes.md), for what runs where no code does\n");
        foreach (string guide in page.Guides ?? [])
        {
            text.Append(Invariant($"- [{char.ToUpperInvariant(guide[0]) + guide[1..]}](../guides/{guide}.md)\n"));
        }

        return text.ToString();
    }

    private sealed record ExampleUnit(string Section, IReadOnlyList<PageBlock> Blocks);

    // An example with the prose that leads up to it. A reference is read in one go, so only the first few examples that
    // are short enough to copy stay, three unless the page sets another number; the gallery page holds the rest.
    private static List<ExampleUnit> ChooseExamples(GalleryPageModel model, int count)
    {
        List<ExampleUnit> units = [];
        foreach (PageSection section in model.Sections.Where(section => !section.Blocks.Any(block => block is ParameterBlock or SpecBlock)))
        {
            List<PageBlock> lead = [];
            foreach (PageBlock block in section.Blocks)
            {
                if (block is not ExampleBlock example)
                {
                    lead.Add(block);
                }
                else
                {
                    if (example.Code.Count(c => c == '\n') < MaxExampleLines)
                    {
                        units.Add(new ExampleUnit(section.Title, [.. lead, block]));
                    }

                    lead = [];
                }
            }
        }

        return units.Take(count).ToList();
    }

    private static SpecRow TrimLevel(SpecRow row, string level) =>
        row.Text.StartsWith(level + ". ", StringComparison.Ordinal) ? row with { Text = row.Text[(level.Length + 2)..] } : row;

    private static string Title(string title) => title.TrimEnd('.', ':', ',', ';', '!');

    private static void AppendBlocks(StringBuilder text, IReadOnlyList<PageBlock> blocks, int headingLevel)
    {
        foreach (PageBlock block in blocks)
        {
            switch (block)
            {
                case ProseBlock prose when prose.Text.Length > 0:
                    text.Append(prose.Text).Append("\n\n");
                    break;
                case HeadingBlock heading:
                    text.Append(new string('#', headingLevel)).Append(' ').Append(Title(heading.Text)).Append("\n\n");
                    break;
                case ListBlock list:
                    foreach (string item in list.Items)
                    {
                        text.Append("- ").Append(item).Append('\n');
                    }

                    text.Append('\n');
                    break;
                case ExampleBlock example:
                    text.Append(Markdown.Fence(example.Code)).Append("\n\n");
                    break;
                case ParameterBlock table:
                    AppendParameters(text, table);
                    break;
            }
        }
    }

    private static void AppendParameters(StringBuilder text, ParameterBlock table)
    {
        text.Append("| Parameter | Type | Default | What it does |\n| --- | --- | --- | --- |\n");
        foreach (ParameterRow row in table.Rows)
        {
            string[] cells =
            [
                Markdown.Code(row.Name),
                Markdown.Code(row.Type),
                row.Default is { Length: > 0 } ? Markdown.Code(row.Default) : "",
                row.Description,
            ];
            text.Append('|').Append(string.Join('|', cells.Select(cell => cell.Length == 0 ? " " : $" {Markdown.Cell(cell)} "))).Append("|\n");
        }

        text.Append('\n');
    }

    private static void AppendSpec(StringBuilder text, IEnumerable<SpecRow> rows)
    {
        foreach (SpecRow row in rows)
        {
            text.Append(Invariant($"- **{row.Name}.**{(row.Text.Length > 0 ? " " + row.Text : "")}\n"));
            foreach (string item in row.Items)
            {
                text.Append("  - ").Append(item).Append('\n');
            }
        }

        text.Append('\n');
    }

    private static string Index(IReadOnlyList<(ReferencePage Page, GalleryPageModel Model)> pages, IReadOnlyDictionary<string, string> meanings)
    {
        var text = new StringBuilder();
        text.Append(Invariant($"""
            # Component reference

            The reference of the components of FluentCMS Components, one file for each gallery page. A file says what the component is for, what it does where no code runs, its parameters, a few short examples to copy, its keys, and what makes it throw. The files are generated from the gallery pages and the source of the components, so they match the version you have: do not edit them, and see [Regenerating](#regenerating) to change them.

            For how to set up an application first, read [Set up a host application](../guides/setting-up-a-host.md).

            ## Levels

            Every component has one of three levels. What a level means is the same in every file.

            - **Static.** {meanings["Static"]}
            - **Native.** {meanings["Native"]}
            - **Interactive.** {meanings["Interactive"]}

            ## Components

            | Page | Components | Level | For |
            | --- | --- | --- | --- |
            """));
        text.Append('\n');

        foreach ((ReferencePage page, GalleryPageModel model) in pages)
        {
            string components = string.Join(", ", page.Components.Select(Markdown.Code));
            text.Append(Invariant($"| [{Markdown.Cell(model.Title)}]({page.File}.md) | {components} | {model.Level} | {Markdown.Cell(FirstSentence(model.Lede))} |\n"));
        }

        text.Append("""

            ## For coding agents

            - **Where the files are.** The package carries them in its `docs` folder: `docs/components` is this reference and `docs/guides` holds the guides it links to. After a restore they are under the package's folder of the NuGet packages directory, for the version you installed: `<packages>/fluentcms.components/<version>/docs/components/README.md`. `dotnet nuget locals global-packages --list` prints the packages directory.
            - **A gap is an issue.** If the library does not do what a screen needs, report it as an issue in [fluentcms/FluentCMS.Components](https://github.com/fluentcms/FluentCMS.Components/issues), with what was needed and the component. Do not work around it with CSS in the host: the library's classes, tokens and structure are its own.
            - **Whole screens.** [CSS patterns](../guides/css-patterns.md) says how to lay a page out with the library's patterns, and [Reference screens](../guides/reference-screens.md) shows the dashboard, the content list, the entry editor and the settings built from these components.
            - **The other guides.** [Forms](../guides/forms.md), [theming](../guides/theming.md) and [render modes](../guides/render-modes.md) say what a file here only points to.

            ## Regenerating

            A file here is the output of a test in `tests/FluentCMS.Components.Tests`, which fails when a committed file differs from what the gallery pages and the source say, or when a public component has no file. After a change to a gallery page or to a component, run from the root of the repository:

            ```powershell
            """);
        text.Append('\n').Append(Regenerate).Append("\n```\n");
        return text.ToString();
    }

    private static string FirstSentence(string text)
    {
        Match match = Regex.Match(text, @"^.+?[.!?](?=\s|$)");
        string sentence = match.Success ? match.Value : text;
        return sentence.Count(c => c == '`') % 2 == 0 ? sentence : text;
    }

    // The messages of the exceptions that the source of a component throws, which say what a caller must change.
    private static List<(string Type, string Message)> ThrowsOf(ReferencePage page, string[] sources)
    {
        List<(string, string)> throws = [];
        foreach (string name in page.Components.Concat(page.Sources ?? []))
        {
            string[] files = sources
                .Where(path => Path.GetFileName(path) is { } file && (file == name + ".razor.cs" || file == name + ".razor" || file == name + ".cs"))
                .Order(StringComparer.Ordinal)
                .ToArray();
            if (files.Length == 0)
            {
                throw new InvalidOperationException($"The source of {name} was not found under src/FluentCMS.Components.");
            }

            foreach (string path in files)
            {
                throws.AddRange(ThrowsIn(File.ReadAllText(path)));
            }
        }

        return throws.Distinct().ToList();
    }

    internal static IEnumerable<(string Type, string Message)> ThrowsIn(string source)
    {
        foreach (Match start in ThrowStatement().Matches(source))
        {
            int depth = 1;
            int i = start.Index + start.Length;
            int argumentsStart = i;
            for (; i < source.Length && depth > 0; i++)
            {
                if (source[i] == '"')
                {
                    i = EndOfLiteral(source, i);
                }
                else if (source[i] == '(')
                {
                    depth++;
                }
                else if (source[i] == ')')
                {
                    depth--;
                }
            }

            string arguments = source[argumentsStart..i];
            foreach (Match literal in StringLiteral().Matches(arguments))
            {
                string message = literal.Groups["text"].Value.Replace("\\\"", "\"", StringComparison.Ordinal);
                message = Interpolation().Replace(message, "…").Replace("{{", "{", StringComparison.Ordinal).Replace("}}", "}", StringComparison.Ordinal);
                yield return (start.Groups["type"].Value, message);
            }
        }
    }

    private static int EndOfLiteral(string source, int start)
    {
        for (int i = start + 1; i < source.Length; i++)
        {
            if (source[i] == '\\')
            {
                i++;
            }
            else if (source[i] == '"')
            {
                return i;
            }
        }

        return source.Length - 1;
    }

    [GeneratedRegex(@"throw\s+new\s+(?<type>\w+)\(")]
    private static partial Regex ThrowStatement();

    [GeneratedRegex(@"\$?""(?<text>(?:[^""\\]|\\.)*)""")]
    private static partial Regex StringLiteral();

    [GeneratedRegex(@"(?<!\{)\{[^{}]+\}(?!\})")]
    private static partial Regex Interpolation();
}
