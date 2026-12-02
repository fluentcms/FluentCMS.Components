using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace FluentCMS.Components.Tests.Reference;

internal abstract record PageBlock;

internal sealed record ProseBlock(string Text) : PageBlock;

internal sealed record HeadingBlock(string Text) : PageBlock;

internal sealed record ListBlock(IReadOnlyList<string> Items) : PageBlock;

internal sealed record ExampleBlock(string Code) : PageBlock;

internal sealed record ParameterRow(string Name, string Type, string? Default, string Description);

internal sealed record ParameterBlock(IReadOnlyList<ParameterRow> Rows) : PageBlock;

internal sealed record SpecRow(string Name, string Text, IReadOnlyList<string> Items);

internal sealed record SpecBlock(IReadOnlyList<SpecRow> Rows) : PageBlock;

internal sealed record PageSection(string Title, IReadOnlyList<PageBlock> Blocks);

internal sealed record GalleryPageModel(string Title, string Level, string Lede, IReadOnlyList<PageSection> Sections);

// Reads the Razor source of a gallery page through the components of Gallery.Client/Chrome. Only what a reader of the
// reference needs is kept: a demo, a state matrix and the markup around them are skipped, never rendered.
internal static partial class GalleryPageReader
{
    private static readonly HashSet<string> VoidElements = ["br", "hr", "img", "input", "link", "meta"];

    public static GalleryPageModel Read(string razor, Func<string, string?> linkFor)
    {
        Element page = Find(razor, "GalleryPage") ?? throw new InvalidOperationException("The page has no GalleryPage.");

        string title = Attribute(page.Attributes, "Title") ?? throw new InvalidOperationException("GalleryPage has no Title.");
        string level = LevelOf(page.Attributes) ?? "";
        string lede = "";
        List<PageSection> sections = [];

        foreach (Element child in Children(page.Inner))
        {
            if (child.Name == "Lede")
            {
                lede = Markdown.Inline(child.Inner, linkFor);
            }
            else if (child.Name == "Section")
            {
                sections.Add(ReadSection(child, razor, linkFor));
            }
        }

        return new GalleryPageModel(title, level, lede, sections);
    }

    // The sentence of GalleryPage.razor that says what a level means, so that the reference never words it twice.
    public static IReadOnlyDictionary<string, string> LevelMeanings(string galleryPageRazor)
    {
        Dictionary<string, string> meanings = [];
        foreach (Match match in LevelMeaning().Matches(galleryPageRazor))
        {
            meanings[match.Groups["level"].Value] = match.Groups["text"].Value;
        }

        Match fallback = LevelFallback().Match(galleryPageRazor);
        if (fallback.Success)
        {
            meanings["Interactive"] = fallback.Groups["text"].Value;
        }

        foreach (string level in new[] { "Static", "Native", "Interactive" })
        {
            if (!meanings.ContainsKey(level))
            {
                throw new InvalidOperationException($"GalleryPage.razor no longer says what the level {level} means.");
            }
        }

        return meanings;
    }

    private static PageSection ReadSection(Element section, string razor, Func<string, string?> linkFor)
    {
        List<PageBlock> blocks = [];
        foreach (Element child in Children(section.Inner))
        {
            switch (child.Name)
            {
                // A paragraph with an attribute, or with a Razor expression in it, is output of a demo, such as a status line.
                case "p" when child.Attributes.Length == 0 && !HasExpression(child.Inner):
                    blocks.Add(new ProseBlock(Markdown.Inline(child.Inner, linkFor)));
                    break;
                case "h3":
                    blocks.Add(new HeadingBlock(Markdown.Inline(child.Inner, linkFor)));
                    break;
                case "ul" when child.Attributes.Length == 0:
                    blocks.Add(new ListBlock(Items(child.Inner, linkFor)));
                    break;
                case "Example":
                    blocks.Add(new ExampleBlock(ExampleCode(child.Attributes, razor)));
                    break;
                case "ParameterTable":
                    blocks.Add(new ParameterBlock(ReadParameters(child, linkFor)));
                    break;
                case "SpecTable":
                    blocks.Add(new SpecBlock(ReadSpec(child, linkFor)));
                    break;
            }
        }

        return new PageSection(Attribute(section.Attributes, "Title") ?? "", blocks);
    }

    private static bool HasExpression(string markup) => Regex.IsMatch(markup, "(?<!@)@(?!@)");

    private static List<ParameterRow> ReadParameters(Element table, Func<string, string?> linkFor) =>
        Children(table.Inner)
            .Where(row => row.Name == "ParameterRow")
            .Select(row => new ParameterRow(
                Required(row, "Name"),
                Required(row, "Type"),
                Attribute(row.Attributes, "Default"),
                Markdown.Inline(row.Inner, linkFor)))
            .ToList();

    private static List<SpecRow> ReadSpec(Element table, Func<string, string?> linkFor) =>
        Children(table.Inner)
            .Where(row => row.Name == "SpecRow")
            .Select(row => ReadSpecRow(row, linkFor))
            .ToList();

    private static SpecRow ReadSpecRow(Element row, Func<string, string?> linkFor)
    {
        string name = Required(row, "Name");
        Element? list = Children(row.Inner).FirstOrDefault(child => child.Name == "ul");
        if (list is null)
        {
            return new SpecRow(name, Markdown.Inline(row.Inner, linkFor), []);
        }

        string lead = Markdown.Inline(row.Inner[..list.Start] + row.Inner[list.End..], linkFor);
        return new SpecRow(name, lead, Items(list.Inner, linkFor));
    }

    private static List<string> Items(string list, Func<string, string?> linkFor) =>
        Children(list).Where(item => item.Name == "li").Select(item => Markdown.Inline(item.Inner, linkFor)).ToList();

    private static string Required(Element element, string name) =>
        Attribute(element.Attributes, name) ?? throw new InvalidOperationException($"<{element.Name}> has no {name}: {element.Attributes}");

    private static string ExampleCode(string attributes, string razor)
    {
        string code = Attribute(attributes, "Code") ?? throw new InvalidOperationException("Example has no Code.");
        return code.StartsWith('@') ? ResolveConstant(razor, code[1..]) : code;
    }

    // The value of a `const string` or `static readonly string` that holds a raw string literal, with the indentation of
    // its closing quotes taken off every line, as the compiler does.
    internal static string ResolveConstant(string razor, string name)
    {
        Match declaration = Regex.Match(
            razor,
            @"\bstring\s+" + Regex.Escape(name) + @"\s*=\s*(?<quotes>""{3,})[ \t]*\r?\n");
        if (!declaration.Success)
        {
            throw new InvalidOperationException($"No raw string literal is declared for the example '{name}'.");
        }

        string quotes = declaration.Groups["quotes"].Value;
        int start = declaration.Index + declaration.Length;
        Match closing = Regex.Match(razor[start..], @"(?:^|\n)(?<indent>[ \t]*)" + quotes + @"(?!"")");
        if (!closing.Success)
        {
            throw new InvalidOperationException($"The raw string literal of the example '{name}' is not closed.");
        }

        string indent = closing.Groups["indent"].Value;
        string body = razor.Substring(start, closing.Index);
        IEnumerable<string> lines = body.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n')
            .Select(line => line.StartsWith(indent, StringComparison.Ordinal) ? line[indent.Length..] : line.TrimStart());
        return string.Join('\n', lines);
    }

    private static string? LevelOf(string attributes)
    {
        Match match = Regex.Match(attributes, @"Level=""ComponentLevel\.(?<level>\w+)""");
        return match.Success ? match.Groups["level"].Value : null;
    }

    internal static string? Attribute(string attributes, string name)
    {
        Match match = Regex.Match(attributes, @"(?<![\w-])" + Regex.Escape(name) + "=\"(?<value>[^\"]*)\"");
        return match.Success ? WebUtility.HtmlDecode(match.Groups["value"].Value) : null;
    }

    internal sealed record Element(string Name, string Attributes, string Inner, int Start, int End);

    // A page that brings its own shell, such as the app shell, holds its GalleryPage inside that shell.
    private static Element? Find(string markup, string name)
    {
        foreach (Element element in Children(markup))
        {
            if (element.Name == name)
            {
                return element;
            }

            if (Find(element.Inner, name) is { } inner)
            {
                return inner;
            }
        }

        return null;
    }

    // The elements at the top level of a piece of markup. Razor comments, code blocks and the markup inside them are
    // skipped, so that a paragraph under an @if is not taken for one of the page.
    internal static IEnumerable<Element> Children(string markup)
    {
        int i = 0;
        while (i < markup.Length)
        {
            char c = markup[i];
            if (c == '@' && i + 1 < markup.Length && markup[i + 1] == '*')
            {
                int end = markup.IndexOf("*@", i + 2, StringComparison.Ordinal);
                i = end < 0 ? markup.Length : end + 2;
            }
            else if (c == '{')
            {
                i = SkipBraces(markup, i);
            }
            else if (c == '<' && i + 1 < markup.Length && char.IsLetter(markup[i + 1]))
            {
                Element element = ReadElement(markup, i);
                yield return element;
                i = element.End;
            }
            else
            {
                i++;
            }
        }
    }

    private static Element ReadElement(string markup, int start)
    {
        int nameEnd = start + 1;
        while (nameEnd < markup.Length && (char.IsLetterOrDigit(markup[nameEnd]) || markup[nameEnd] is '.' or ':' or '-'))
        {
            nameEnd++;
        }

        string name = markup[(start + 1)..nameEnd];
        (int tagEnd, bool selfClosing) = EndOfTag(markup, nameEnd);
        string attributes = markup[nameEnd..(selfClosing ? tagEnd - 1 : tagEnd)].Trim();
        if (selfClosing || VoidElements.Contains(name))
        {
            return new Element(name, attributes, "", start, tagEnd + 1);
        }

        int depth = 1;
        int i = tagEnd + 1;
        string open = "<" + name;
        string close = "</" + name + ">";
        while (i < markup.Length)
        {
            if (string.CompareOrdinal(markup, i, close, 0, close.Length) == 0)
            {
                depth--;
                if (depth == 0)
                {
                    return new Element(name, attributes, markup[(tagEnd + 1)..i], start, i + close.Length);
                }

                i += close.Length;
            }
            else if (string.CompareOrdinal(markup, i, open, 0, open.Length) == 0
                && i + open.Length < markup.Length && (char.IsWhiteSpace(markup[i + open.Length]) || markup[i + open.Length] is '>' or '/'))
            {
                (int nestedEnd, bool nestedSelfClosing) = EndOfTag(markup, i + open.Length);
                if (!nestedSelfClosing)
                {
                    depth++;
                }

                i = nestedEnd + 1;
            }
            else
            {
                i++;
            }
        }

        throw new InvalidOperationException($"<{name}> is never closed: {markup[start..Math.Min(markup.Length, start + 80)]}");
    }

    // The index of the `>` that ends a start tag, not counting one inside a quoted attribute value.
    private static (int End, bool SelfClosing) EndOfTag(string markup, int from)
    {
        char quote = '\0';
        for (int i = from; i < markup.Length; i++)
        {
            char c = markup[i];
            if (quote != '\0')
            {
                if (c == quote)
                {
                    quote = '\0';
                }
            }
            else if (c is '"' or '\'')
            {
                quote = c;
            }
            else if (c == '>')
            {
                return (i, markup[i - 1] == '/');
            }
        }

        throw new InvalidOperationException($"A tag is never closed: {markup[(from - 1)..Math.Min(markup.Length, from + 80)]}");
    }

    private static int SkipBraces(string text, int start)
    {
        int depth = 0;
        for (int i = start; i < text.Length; i++)
        {
            switch (text[i])
            {
                case '{':
                    depth++;
                    break;
                case '}':
                    depth--;
                    if (depth == 0)
                    {
                        return i + 1;
                    }

                    break;
                case '"':
                    i = SkipString(text, i);
                    break;
            }
        }

        return text.Length;
    }

    private static int SkipString(string text, int start)
    {
        for (int i = start + 1; i < text.Length; i++)
        {
            if (text[i] == '\\')
            {
                i++;
            }
            else if (text[i] == '"')
            {
                return i;
            }
        }

        return text.Length;
    }

    [GeneratedRegex(@"ComponentLevel\.(?<level>Static|Native)\s*=>\s*""(?<text>[^""]*)""")]
    private static partial Regex LevelMeaning();

    [GeneratedRegex(@"_\s*=>\s*""(?<text>[^""]*)""")]
    private static partial Regex LevelFallback();
}

// The text of a gallery page, as the markdown of the reference says it.
internal static class Markdown
{
    public static string Inline(string html, Func<string, string?> linkFor)
    {
        var result = new StringBuilder();
        int i = 0;
        while (i < html.Length)
        {
            char c = html[i];
            if (c == '<' && i + 1 < html.Length && (char.IsLetter(html[i + 1]) || html[i + 1] == '/'))
            {
                i = Tag(html, i, result, linkFor);
            }
            else if (c == '@')
            {
                if (i + 1 < html.Length && html[i + 1] == '@')
                {
                    result.Append('@');
                    i += 2;
                }
                else
                {
                    throw new InvalidOperationException($"Razor code in text of a page that the reference cannot say: {html[i..Math.Min(html.Length, i + 60)]}");
                }
            }
            else
            {
                int end = i + 1;
                while (end < html.Length && html[end] is not ('<' or '@'))
                {
                    end++;
                }

                result.Append(Escape(WebUtility.HtmlDecode(html[i..end])));
                i = end;
            }
        }

        return Regex.Replace(result.ToString(), @"\s+", " ").Trim();
    }

    public static string Code(string text)
    {
        string trimmed = text.Trim();
        return trimmed.Contains('`', StringComparison.Ordinal) ? $"`` {trimmed} ``" : $"`{trimmed}`";
    }

    public static string Fence(string code)
    {
        int longest = Regex.Matches(code, "`+").Select(match => match.Length).DefaultIfEmpty(0).Max();
        string fence = new('`', Math.Max(3, longest + 1));
        return $"{fence}razor\n{code.TrimEnd()}\n{fence}";
    }

    public static string Cell(string text) => text.Replace("|", "\\|", StringComparison.Ordinal);

    private static int Tag(string html, int start, StringBuilder result, Func<string, string?> linkFor)
    {
        int end = html.IndexOf('>', start);
        if (end < 0)
        {
            throw new InvalidOperationException($"A tag is never closed in: {html}");
        }

        string tag = html[(start + 1)..end];
        bool closing = tag.StartsWith('/');
        string name = Regex.Match(tag, @"^/?(?<name>[A-Za-z][A-Za-z0-9]*)").Groups["name"].Value;
        if (closing)
        {
            result.Append(name switch { "strong" or "b" => "**", "em" or "i" => "*", _ => "" });
            return end + 1;
        }

        switch (name)
        {
            case "code" or "kbd":
                string close = $"</{name}>";
                int closeAt = html.IndexOf(close, end, StringComparison.Ordinal);
                if (closeAt < 0)
                {
                    throw new InvalidOperationException($"<{name}> is never closed in: {html}");
                }

                string code = WebUtility.HtmlDecode(html[(end + 1)..closeAt].Replace("@@", "@", StringComparison.Ordinal));
                result.Append(Code(code));
                return closeAt + close.Length;
            case "strong" or "b":
                result.Append("**");
                break;
            case "em" or "i":
                result.Append('*');
                break;
            case "br":
                result.Append(' ');
                break;
            case "PageLink":
                return PageLink(html, start, end, tag, result, linkFor);
        }

        return end + 1;
    }

    private static int PageLink(string html, int start, int end, string tag, StringBuilder result, Func<string, string?> linkFor)
    {
        int closeAt = html.IndexOf("</PageLink>", end, StringComparison.Ordinal);
        string text = Inline(html[(end + 1)..closeAt], linkFor);
        string? target = GalleryPageReader.Attribute(tag, "Page") is { } page ? linkFor(page) : null;
        result.Append(target is null ? text : $"[{text}]({target})");
        return closeAt + "</PageLink>".Length;
    }

    // Underscores inside a word are plain text. A run that begins or ends a word, as in "__handle", would open emphasis.
    private static string Escape(string text) =>
        Regex.Replace(
            text.Replace("<", "\\<", StringComparison.Ordinal).Replace("*", "\\*", StringComparison.Ordinal),
            @"(?<![A-Za-z0-9_])_+|(?<=[A-Za-z0-9])_+(?![A-Za-z0-9_])",
            match => string.Concat(Enumerable.Repeat(@"\_", match.Length)));
}
