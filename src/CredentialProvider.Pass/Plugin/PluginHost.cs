using NuGet.Protocol.Plugins;

namespace CredentialProvider.Pass.Plugin;

internal static class PluginHost
{
    public static async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        var logger = new PluginStderrLogger();
        var requestHandlers = BuildRequestHandlers(logger);

        try
        {
            logger.LogWarning("Plugin process starting in NuGet protocol mode.");
            using var plugin = await PluginFactory.CreateFromCurrentProcessAsync(
                requestHandlers,
                ConnectionOptions.CreateDefault(),
                cancellationToken);
            logger.LogWarning($"Handshake complete. Negotiated protocol version: {plugin.Connection.ProtocolVersion?.ToNormalizedString() ?? "<unknown>"}.");

            var closedTask = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            plugin.Closed += (_, _) => closedTask.TrySetResult();
            plugin.Connection.Faulted += (_, fault) =>
            {
                var method = fault.Message?.Method.ToString() ?? "<none>";
                var type = fault.Message?.Type.ToString() ?? "<none>";
                logger.LogError($"Protocol fault on {type}/{method}: {fault.Exception.GetType().Name}.");
                closedTask.TrySetException(fault.Exception);
                plugin.Close();
            };

            using var registration = cancellationToken.Register(() =>
            {
                closedTask.TrySetCanceled(cancellationToken);
                plugin.Close();
            });

            await closedTask.Task;
            return 0;
        }
        catch (OperationCanceledException)
        {
            logger.LogInfo("Plugin shutdown cancelled.");
            return 1;
        }
        catch (Exception ex)
        {
            logger.LogError($"Plugin bootstrap failed: {ex.GetType().Name}.");
            return 1;
        }
    }

    private static IRequestHandlers BuildRequestHandlers(PluginStderrLogger logger)
    {
        var handlers = new RequestHandlers();
        handlers.TryAdd(MessageMethod.Initialize, new InitializeRequestHandler(logger));
        handlers.TryAdd(MessageMethod.GetOperationClaims, new GetOperationClaimsRequestHandler(logger));
        handlers.TryAdd(MessageMethod.SetLogLevel, new SetLogLevelRequestHandler(logger));
        handlers.TryAdd(MessageMethod.SetCredentials, new SetCredentialsRequestHandler(logger));
        handlers.TryAdd(MessageMethod.GetAuthenticationCredentials, new GetAuthenticationCredentialsRequestHandler(logger));
        handlers.TryAdd(MessageMethod.GetCredentials, new GetCredentialsRequestHandler(logger));
        return handlers;
    }
}
