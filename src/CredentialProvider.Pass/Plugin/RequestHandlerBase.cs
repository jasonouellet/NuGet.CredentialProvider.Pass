using NuGet.Protocol.Plugins;

namespace CredentialProvider.Pass.Plugin;

internal abstract class RequestHandlerBase<TRequest, TResponse> : IRequestHandler
    where TRequest : class
    where TResponse : class
{
    public virtual CancellationToken CancellationToken => CancellationToken.None;

    public async Task HandleResponseAsync(
        IConnection connection,
        Message request,
        IResponseHandler responseHandler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(responseHandler);
        cancellationToken.ThrowIfCancellationRequested();

        var payload = MessageUtilities.DeserializePayload<TRequest>(request)
            ?? throw new ProtocolException($"Missing or invalid payload for {request.Method}.");

        var response = await HandleRequestAsync(payload, cancellationToken).ConfigureAwait(false);

        // Response transmission must complete even if the request token is later canceled.
        await responseHandler.SendResponseAsync(request, response, CancellationToken.None).ConfigureAwait(false);
    }

    protected abstract Task<TResponse> HandleRequestAsync(TRequest request, CancellationToken cancellationToken);
}
