// Copyright (c) Dario Kondratiuk.
// Licensed under the MIT License.

using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
#if NET5_0_OR_GREATER
using System.Diagnostics.CodeAnalysis;
#endif

namespace TypeSafe.AI.Sdk.DependencyInjection;

/// <summary>Dependency-injection helpers for <see cref="TypeSafeDecisionClient"/>.</summary>
#if NET5_0_OR_GREATER
[Experimental("MEAI001", UrlFormat = "https://aka.ms/dotnet/diagnostics/{0}")]
#endif
public static class TypeSafeDecisionServiceCollectionExtensions
{
    /// <summary>
    /// Register <see cref="ITypeSafeClient"/> and a singleton <see cref="IDecisionClient"/> that calls it.
    /// The decision client does not dispose the TypeSafe client.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Optional TypeSafe client configuration.</param>
    /// <returns>The same service collection, so calls can be chained.</returns>
    /// <remarks>
    /// For logging or other decision middleware, reference <c>Microsoft.Extensions.AI</c> and call
    /// <c>AddDecisionClient</c> with <see cref="TypeSafeDecisionClientExtensions.AsIDecisionClient"/>
    /// instead of this method. Registering both replaces one of the <see cref="IDecisionClient"/> entries.
    /// </remarks>
#if NET5_0_OR_GREATER
    [Experimental("MEAI001", UrlFormat = "https://aka.ms/dotnet/diagnostics/{0}")]
#endif
    public static IServiceCollection AddTypeSafeDecisionClient(
        this IServiceCollection services,
        Action<TypeSafeClientOptions>? configure = null
    )
    {
#if NET
        ArgumentNullException.ThrowIfNull(services);
#else
        if (services is null)
        {
            throw new ArgumentNullException(nameof(services));
        }
#endif

        services.AddTypeSafeClient(configure);
        services.AddSingleton<IDecisionClient>(static sp =>
            sp.GetRequiredService<ITypeSafeClient>().AsIDecisionClient()
        );
        return services;
    }
}
