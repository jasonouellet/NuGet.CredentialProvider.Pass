using NuGet.Protocol.Plugins;
using NuGet.Configuration;
using CredentialProvider.Pass.Plugin.Auth;

namespace CredentialProvider.Pass.Plugin;

internal sealed class InitializeRequestHandler(PluginStderrLogger logger)
    : RequestHandlerBase<InitializeRequest, InitializeResponse>
{
    protected override Task<InitializeResponse> HandleRequestAsync(InitializeRequest request, CancellationToken cancellationToken)
    {
        logger.LogWarning($"Initialize received from NuGet client {request.ClientVersion}.");
        return Task.FromResult(new InitializeResponse(MessageResponseCode.Success));
    }
}

internal sealed class SetLogLevelRequestHandler(PluginStderrLogger logger)
    : RequestHandlerBase<SetLogLevelRequest, SetLogLevelResponse>
{
    private static readonly SetLogLevelResponse Success = new(MessageResponseCode.Success);

    protected override Task<SetLogLevelResponse> HandleRequestAsync(SetLogLevelRequest request, CancellationToken cancellationToken)
    {
        logger.SetMinimumLevel(request.LogLevel);
        return Task.FromResult(Success);
    }
}

internal sealed class SetCredentialsRequestHandler(PluginStderrLogger logger)
    : RequestHandlerBase<SetCredentialsRequest, SetCredentialsResponse>
{
    private static readonly SetCredentialsResponse Success = new(MessageResponseCode.Success);

    protected override Task<SetCredentialsResponse> HandleRequestAsync(SetCredentialsRequest request, CancellationToken cancellationToken)
    {
        logger.LogWarning("SetCredentials received. Last-known credentials ignored in bootstrap mode.");
        return Task.FromResult(Success);
    }
}

internal sealed class GetOperationClaimsRequestHandler(PluginStderrLogger logger)
    : RequestHandlerBase<GetOperationClaimsRequest, GetOperationClaimsResponse>
{
    private static readonly GetOperationClaimsResponse AuthenticationResponse =
        new([OperationClaim.Authentication]);

    protected override Task<GetOperationClaimsResponse> HandleRequestAsync(GetOperationClaimsRequest request, CancellationToken cancellationToken)
    {
        var sourceAgnostic = string.IsNullOrEmpty(request.PackageSourceRepository) && string.IsNullOrEmpty(request.ServiceIndexJson);
        logger.LogWarning($"GetOperationClaims received. SourceAgnostic={sourceAgnostic}.");
        return Task.FromResult(AuthenticationResponse);
    }
}

internal sealed class GetAuthenticationCredentialsRequestHandler(PluginStderrLogger logger)
    : RequestHandlerBase<GetAuthenticationCredentialsRequest, GetAuthenticationCredentialsResponse>
{
    protected override Task<GetAuthenticationCredentialsResponse> HandleRequestAsync(GetAuthenticationCredentialsRequest request, CancellationToken cancellationToken)
    {
        logger.LogWarning(
            $"GetAuthenticationCredentials received. Retry={request.IsRetry}, NonInteractive={request.IsNonInteractive}, CanShowDialog={request.CanShowDialog}.");
        try
        {
            var policy = CredentialSourceConfiguration.Load(
                Environment.CurrentDirectory,
                Environment.GetEnvironmentVariable(CredentialSourceConfiguration.ConfigFileEnvironmentVariable));
            var service = new AuthenticationCredentialsService(
                policy, new PassSecretStore(), new ProcessTerminalContext(), AuthenticationTimeoutPolicy.Default, logger);
            return service.GetCredentialsAsync(request, cancellationToken);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException or NuGetConfigurationException)
        {
            logger.LogError($"Unable to load pass credential configuration: {ex.GetType().Name}.");
            return Task.FromResult(new GetAuthenticationCredentialsResponse(
                username: null,
                password: null,
                message: "Invalid or inaccessible pass credential configuration.",
                authenticationTypes: null,
                responseCode: MessageResponseCode.Error));
        }
    }
}

internal sealed class GetCredentialsRequestHandler(PluginStderrLogger logger)
    : RequestHandlerBase<GetCredentialsRequest, GetCredentialsResponse>
{
    private static readonly GetCredentialsResponse NotFoundResponse =
        new(MessageResponseCode.NotFound, username: null, password: null);

    protected override Task<GetCredentialsResponse> HandleRequestAsync(GetCredentialsRequest request, CancellationToken cancellationToken)
    {
        logger.LogWarning("GetCredentials received. Returning NotFound in bootstrap mode.");
        return Task.FromResult(NotFoundResponse);
    }
}
