// Copyright (c) Dario Kondratiuk.
// Licensed under the MIT License.

using Microsoft.Extensions.AI;
#if NET5_0_OR_GREATER
using System.Diagnostics.CodeAnalysis;
#endif

namespace TypeSafe.AI.Sdk;

/// <summary>
/// <see cref="IDecisionClient"/> for the TypeSafe System One API.
/// </summary>
/// <remarks>
/// Binary questions map to Noul, choice questions to Choice, and score questions to Score.
/// One System One call answers the whole batch. Typed <c>DecisionDefinition&lt;T&gt;</c> calls work
/// through the extensions in the <c>Microsoft.Extensions.AI</c> package, which is separate from this one.
/// PNG and JPEG <see cref="DataContent"/> (and an <see cref="Image"/> passed as
/// <see cref="AIContent.RawRepresentation"/>) are sent as TypeSafe images. The client adds
/// <c>TypeSafe-Danger-Zone-Images: true</c> on those calls. Other media, including audio, throws
/// <see cref="NotSupportedException"/>. Text contents are the state when the request has no state.
/// Text contents combined with <see cref="DecisionRequest.State"/> also throw, because System One
/// has a single state value.
/// A question missing from the response becomes <see cref="UnansweredDecisionAnswer"/> with no
/// reason. System One does not report refusals. Transport and HTTP failures throw the usual
/// <see cref="TypeSafeException"/> types. Choice and score confidence, when the API reports it,
/// is <see cref="DecisionAnswer.AdditionalProperties"/> under <see cref="ConfidencePropertyName"/>.
/// </remarks>
#if NET5_0_OR_GREATER
[Experimental("MEAI001", UrlFormat = "https://aka.ms/dotnet/diagnostics/{0}")]
#endif
public sealed class TypeSafeDecisionClient : IDecisionClient
{
    /// <summary>
    /// Key on <see cref="DecisionAnswer.AdditionalProperties"/> holding the confidence TypeSafe
    /// reported for a choice or score answer.
    /// </summary>
    public const string ConfidencePropertyName = "confidence";

    private readonly ITypeSafeClient _client;
    private readonly bool _ownsClient;
    private readonly DecisionClientMetadata _metadata;
    private bool _disposed;

    /// <summary>Create a client that calls <paramref name="client"/> and does not dispose it.</summary>
    /// <param name="client">The TypeSafe client that performs System One requests.</param>
    /// <param name="ownsClient">
    /// <c>true</c> to dispose <paramref name="client"/> with this instance when it implements
    /// <see cref="IDisposable"/>.
    /// </param>
    public TypeSafeDecisionClient(ITypeSafeClient client, bool ownsClient = false)
    {
#if NET
        ArgumentNullException.ThrowIfNull(client);
#else
        if (client is null)
        {
            throw new ArgumentNullException(nameof(client));
        }
#endif

        _client = client;
        _ownsClient = ownsClient;
        _metadata = DecisionMapping.CreateMetadata(client);
    }

    /// <summary>Create a client that owns a new <see cref="TypeSafeClient"/>.</summary>
    /// <param name="options">Options for the owned client. <c>null</c> reads the environment.</param>
    public TypeSafeDecisionClient(TypeSafeClientOptions? options)
        : this(new TypeSafeClient(options), ownsClient: true) { }

    /// <inheritdoc />
    public async Task<DecisionResponse> GetDecisionAsync(
        DecisionRequest request,
        DecisionOptions? options = null,
        CancellationToken cancellationToken = default
    )
    {
#if NET
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(request);
#else
        if (_disposed)
        {
            throw new ObjectDisposedException(nameof(TypeSafeDecisionClient));
        }

        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }
#endif

        var (systemOne, includesImages) = DecisionMapping.CreateRequest(request, options, this);
        RequestOptions? requestOptions = includesImages
            ? new RequestOptions
            {
                Headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    [DecisionMapping.ImagesHeaderName] = "true",
                },
            }
            : null;

        var result = await _client
            .SystemOneAsync(systemOne, requestOptions, cancellationToken)
            .ConfigureAwait(false);
        return DecisionMapping.CreateResponse(request, result);
    }

    /// <inheritdoc />
    public object? GetService(Type serviceType, object? serviceKey = null)
    {
#if NET
        ArgumentNullException.ThrowIfNull(serviceType);
#else
        if (serviceType is null)
        {
            throw new ArgumentNullException(nameof(serviceType));
        }
#endif

        if (serviceKey is not null)
        {
            return null;
        }

        if (serviceType == typeof(DecisionClientMetadata))
        {
            return _metadata;
        }

        if (serviceType == typeof(ITypeSafeClient) || serviceType == _client.GetType())
        {
            return _client;
        }

        if (serviceType.IsInstanceOfType(this))
        {
            return this;
        }

        return null;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_ownsClient && _client is IDisposable disposable)
        {
            disposable.Dispose();
        }
    }
}
