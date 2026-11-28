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
        _ => throw new ArgumentOutOfRangeException(nameof(text), text, "No English text is defined."),
    };
}
