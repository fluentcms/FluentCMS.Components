using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components;

public sealed partial class FlAvatar
{
    [Parameter] public string? Name { get; set; }
    [Parameter] public string? Initials { get; set; }
    [Parameter] public string? Src { get; set; }
    [Parameter] public FlIconDefinition? Icon { get; set; }
    [Parameter] public FlAvatarSize Size { get; set; } = FlAvatarSize.Medium;
    [Parameter] public int? Category { get; set; }
    [Parameter] public bool Decorative { get; set; }
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    private static readonly HashSet<string> OwnedAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "role", "aria-label", "aria-labelledby", "aria-hidden", "tabindex", "autofocus", "contenteditable",
        "onfocus", "onblur", "onfocusin", "onfocusout",
    };

    private IEnumerable<KeyValuePair<string, object>>? HostAttributes =>
        AdditionalAttributes?.Where(attribute => !OwnedAttributes.Contains(attribute.Key));

    private FlSize IconSize => Size switch
    {
        FlAvatarSize.Small => FlSize.Small,
        FlAvatarSize.Large or FlAvatarSize.ExtraLarge => FlSize.Large,
        _ => FlSize.Medium,
    };

    private string InitialsText => !string.IsNullOrWhiteSpace(Initials) ? Initials! : DeriveInitials(Name);

    // The address is written as a CSS string, so that no character of it can end the string or the declaration.
    private string ImageStyle => "background-image:url(\"" + EscapeCssString(Src!) + "\")";

    internal static string EscapeCssString(string value)
    {
        var text = new System.Text.StringBuilder(value.Length);
        foreach (char c in value)
        {
            if (c is '"' or '\\')
            {
                text.Append('\\').Append(c);
            }
            else if (char.IsControl(c))
            {
                text.Append('\\').Append(((int)c).ToString("x", CultureInfo.InvariantCulture)).Append(' ');
            }
            else
            {
                text.Append(c);
            }
        }
        return text.ToString();
    }

    // Stable across renders and render modes; string.GetHashCode is randomized per process.
    private int? ResolvedCategory
    {
        get
        {
            if (Category is { } chosen)
            {
                return chosen == 0 ? null : chosen;
            }
            if (Icon is not null || string.IsNullOrWhiteSpace(Name))
            {
                return null;
            }
            int sum = 0;
            foreach (char c in Name.Trim())
            {
                sum += c;
            }
            return sum % 6 + 1;
        }
    }

    private string CssClass
    {
        get
        {
            string classes = Size switch
            {
                FlAvatarSize.Small => "fl-avatar fl-avatar--s",
                FlAvatarSize.Large => "fl-avatar fl-avatar--l",
                FlAvatarSize.ExtraLarge => "fl-avatar fl-avatar--xl",
                _ => "fl-avatar",
            };
            if (ResolvedCategory is { } category)
            {
                classes += " fl-avatar--category-" + category.ToString(CultureInfo.InvariantCulture);
            }
            return classes + FlBadge.HostClass(AdditionalAttributes);
        }
    }

    private static string DeriveInitials(string? name)
    {
        string[] words = (name ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            return "";
        }
        string first = FirstElement(words[0]);
        return words.Length == 1 ? first : first + FirstElement(words[^1]);
    }

    private static string FirstElement(string word) =>
        new StringInfo(word).SubstringByTextElements(0, 1).ToUpperInvariant();

    protected override void OnParametersSet()
    {
        if (Category is < 0 or > 6)
        {
            throw new InvalidOperationException("Category must be 0 (neutral) or from 1 to 6.");
        }
        if (Icon is not null && !string.IsNullOrWhiteSpace(Initials))
        {
            throw new InvalidOperationException("Show Initials or an Icon, not both.");
        }
        if (Decorative)
        {
            if (Icon is null && InitialsText.Length == 0 && string.IsNullOrEmpty(Src))
            {
                throw new InvalidOperationException("A decorative avatar still needs a Name or Initials, an Icon or a Src to show.");
            }
        }
        else if (string.IsNullOrWhiteSpace(Name))
        {
            throw new InvalidOperationException("Supply a nonblank Name: it is the accessible name. Use Decorative beside a visible name.");
        }
    }
}
