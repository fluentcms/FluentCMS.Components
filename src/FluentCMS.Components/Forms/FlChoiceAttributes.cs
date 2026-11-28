namespace FluentCMS.Components;

internal static class FlChoiceAttributes
{
    internal static readonly HashSet<string> BinaryOwned = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "type", "role", "id", "name", "value", "checked", "disabled", "required", "aria-invalid", "aria-describedby",
        "aria-checked", "onchange", "data-fl-indeterminate",
    };
}
