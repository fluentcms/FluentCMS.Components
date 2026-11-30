using AngleSharp.Dom;

namespace FluentCMS.Components.Tests.Forms;

// Checks that a rendered field is wired to itself: unique ids, a label that names its own control,
// and description references that each resolve to exactly one element. For any FlField control.
internal static class FieldAssert
{
    private static readonly char[] Whitespace = [' ', '\t', '\n', '\f', '\r'];
    private static readonly string[] GroupRoles = ["group", "radiogroup"];

    internal static void Wired(INode root)
    {
        IElement[] all = [.. root.GetDescendantsAndSelf().OfType<IElement>()];
        string[] ids = [.. all.Select(element => element.Id).OfType<string>().Where(id => id.Length > 0)];
        Assert.Equal(ids.Distinct(StringComparer.Ordinal).Count(), ids.Length);

        foreach (IElement field in all.Where(element => element.ClassList.Contains("fl-field")))
        {
            IElement[] controls = [.. field.QuerySelectorAll("input:not([type=hidden], [hidden]), select, textarea")];
            if (field.QuerySelector(":scope > label.fl-field__label") is { } label)
            {
                Assert.Equal(label.GetAttribute("for"), Assert.Single(controls).Id);
            }
            else
            {
                Assert.Contains(field.GetAttribute("role"), GroupRoles);
                Assert.Equal(field.QuerySelector(":scope > div.fl-field__label")!.Id, field.GetAttribute("aria-labelledby"));
            }
            foreach (IElement owner in controls.Append(field))
            {
                string[] tokens = owner.GetAttribute("aria-describedby")?.Split(Whitespace, StringSplitOptions.RemoveEmptyEntries) ?? [];
                Assert.Equal(tokens.Distinct(StringComparer.Ordinal).Count(), tokens.Length);
                foreach (string token in tokens.Where(token => token.Contains("__", StringComparison.Ordinal)))
                {
                    Assert.Single(all, element => element.Id == token);
                }
            }
        }
    }
}
