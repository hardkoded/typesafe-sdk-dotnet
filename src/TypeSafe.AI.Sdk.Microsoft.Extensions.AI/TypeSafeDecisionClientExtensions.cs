// Copyright (c) Dario Kondratiuk.
// Licensed under the MIT License.

using Microsoft.Extensions.AI;
#if NET5_0_OR_GREATER
using System.Diagnostics.CodeAnalysis;
#endif

namespace TypeSafe.AI.Sdk;

/// <summary><see cref="IDecisionClient"/> helpers for <see cref="ITypeSafeClient"/>.</summary>
#if NET5_0_OR_GREATER
[Experimental("MEAI001", UrlFormat = "https://aka.ms/dotnet/diagnostics/{0}")]
#endif
public static class TypeSafeDecisionClientExtensions
{
    /// <summary>
    /// Use <paramref name="client"/> as an <see cref="IDecisionClient"/>.
    /// The returned client does not dispose <paramref name="client"/>.
    /// </summary>
    /// <param name="client">The TypeSafe client that performs System One requests.</param>
    /// <exception cref="ArgumentNullException"><paramref name="client"/> is <c>null</c>.</exception>
#if NET5_0_OR_GREATER
    [Experimental("MEAI001", UrlFormat = "https://aka.ms/dotnet/diagnostics/{0}")]
#endif
    public static TypeSafeDecisionClient AsIDecisionClient(this ITypeSafeClient client)
    {
#if NET
        ArgumentNullException.ThrowIfNull(client);
#else
        if (client is null)
        {
            throw new ArgumentNullException(nameof(client));
        }
#endif

        return new TypeSafeDecisionClient(client);
    }
}
