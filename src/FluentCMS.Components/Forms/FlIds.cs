using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using Microsoft.AspNetCore.Components.Forms;

namespace FluentCMS.Components;

// Generated ids come from what the host already keeps stable: the model type, the bound member and the
// field's label. Every renderer computes the same id, so prerendering, the first interactive render and
// separately rendered roots agree without coordinating. Generated control ids are "fl-<member>_<hash>",
// which neither a member slug nor a part suffix ("__help") can spell. Only instances that are identical
// in all three get an ordinal ("_2"), in render order, from a set per service scope; such duplicates in
// different render roots cannot be told apart and need an id from the host.
internal static class FlIds
{
    private static readonly ConditionalWeakTable<IServiceProvider, HashSet<string>> Scopes = new();

    internal static string Stem(FieldIdentifier field, string label)
    {
        string identity = field.Model.GetType().FullName + "\n" + field.FieldName + "\n" + label.Trim();
        return "fl-" + Slug(field.FieldName) + "_" + Hash(identity);
    }

    // For a component that is named by its label alone, such as a set of tabs: "fl-<kind>-<label>_<hash>".
    internal static string Stem(string kind, string label)
    {
        string trimmed = label.Trim();
        return "fl-" + kind + "-" + Slug(trimmed) + "_" + Hash(kind + "\n" + trimmed);
    }

    internal static string Reserve(IServiceProvider scope, string stem)
    {
        HashSet<string> taken = Scopes.GetValue(scope, _ => new HashSet<string>(StringComparer.Ordinal));
        lock (taken)
        {
            string id = stem;
            for (int ordinal = 2; !taken.Add(id); ordinal++)
            {
                id = stem + "_" + ordinal.ToString(CultureInfo.InvariantCulture);
            }
            return id;
        }
    }

    internal static void Release(IServiceProvider scope, string id)
    {
        if (Scopes.TryGetValue(scope, out HashSet<string>? taken))
        {
            lock (taken)
            {
                taken.Remove(id);
            }
        }
    }

    private static string Slug(string member)
    {
        var slug = new StringBuilder(member.Length);
        foreach (char c in member)
        {
            if (char.IsAsciiLetterOrDigit(c))
            {
                slug.Append(char.ToLowerInvariant(c));
            }
            else if (slug.Length > 0 && slug[^1] != '-')
            {
                slug.Append('-');
            }
        }
        string result = slug.ToString().TrimEnd('-');
        return result.Length == 0 ? "field" : result;
    }

    // FNV-1a over the UTF-16 code units: the same in every process, unlike string.GetHashCode.
    private static string Hash(string text)
    {
        uint hash = 2166136261;
        foreach (char c in text)
        {
            hash = (hash ^ c) * 16777619;
        }
        const string digits = "0123456789abcdefghijklmnopqrstuvwxyz";
        var chars = new char[7];
        for (int i = chars.Length - 1; i >= 0; i--)
        {
            chars[i] = digits[(int)(hash % 36)];
            hash /= 36;
        }
        return new string(chars);
    }
}

// One merger for every id reference list: tokens split on ASCII whitespace, each kept once, owned first.
internal static class FlIdRefs
{
    private static readonly char[] Whitespace = [' ', '\t', '\n', '\f', '\r'];

    internal static string? Merge(IEnumerable<string> owned, object? host)
    {
        var tokens = new List<string>();
        foreach (string token in owned)
        {
            Add(tokens, token);
        }
        if (host?.ToString() is { } text)
        {
            foreach (string token in text.Split(Whitespace, StringSplitOptions.RemoveEmptyEntries))
            {
                Add(tokens, token);
            }
        }
        return tokens.Count == 0 ? null : string.Join(" ", tokens);
    }

    internal static bool Names(object? host, string id) =>
        host?.ToString()?.Split(Whitespace, StringSplitOptions.RemoveEmptyEntries).Contains(id, StringComparer.Ordinal) == true;

    private static void Add(List<string> tokens, string token)
    {
        if (!tokens.Contains(token, StringComparer.Ordinal))
        {
            tokens.Add(token);
        }
    }
}
