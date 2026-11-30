using FluentCMS.Components;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Microsoft.Extensions.DependencyInjection;

public static class FluentCmsComponentsServiceCollectionExtensions
{
    public static IServiceCollection AddFluentCmsComponents(this IServiceCollection services)
    {
        services.TryAddSingleton<IFlTextProvider>(EnglishTextProvider.Instance);
        // Scoped, so that each circuit, each WebAssembly application and each request has toasts of its own.
        services.TryAddScoped<IFlToastService>(static provider => new FlToastService(provider.GetService<TimeProvider>() ?? TimeProvider.System));
        return services;
    }
}
