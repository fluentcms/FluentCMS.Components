namespace FluentCMS.Components;

public interface IFlToastService
{
    long Show(FlToastMessage message);

    bool Dismiss(long id);
}
