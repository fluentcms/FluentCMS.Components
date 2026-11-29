using System.Text.Json;
using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components;

// What the script reports when the page toggles a details: how many toggles it has seen, and the state the element is in.
internal static class DisclosureRequest
{
    internal static bool TryRead(ChangeEventArgs args, out long sequence, out bool open)
    {
        sequence = 0;
        open = false;
        if (args.Value is not JsonElement { ValueKind: JsonValueKind.Object } request
            || !request.TryGetProperty("sequence", out var number) || number.ValueKind != JsonValueKind.Number
            || !number.TryGetInt64(out sequence)
            || !request.TryGetProperty("open", out var state) || state.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            return false;
        }

        open = state.GetBoolean();
        return true;
    }
}
