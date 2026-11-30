namespace FluentCMS.Components;

public interface IFlToastService
{
    long Show(FlToastMessage message);

    bool Dismiss(long id);

    bool Announce(string message, bool assertive = false);
}
