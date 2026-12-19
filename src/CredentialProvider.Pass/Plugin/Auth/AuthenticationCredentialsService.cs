using System.IO;
using NuGet.Protocol.Plugins;

namespace CredentialProvider.Pass.Plugin.Auth;

internal sealed class AuthenticationCredentialsService
{
    private const string UserEntry = "jfrog/user";
    private const string TokenEntry = "jfrog/token";
    private readonly AuthenticationTimeoutPolicy _timeoutPolicy;
    private readonly ITerminalContext _terminalContext;
    private readonly ArtifactorySourcePolicy _sourcePolicy;
    private readonly ISecretStore _secretStore;
    private readonly PluginStderrLogger _logger;

    public AuthenticationCredentialsService(
        ArtifactorySourcePolicy sourcePolicy,
        ISecretStore secretStore,
        ITerminalContext terminalContext,
        AuthenticationTimeoutPolicy timeoutPolicy,
        PluginStderrLogger logger)
    {
        _sourcePolicy = sourcePolicy ?? throw new ArgumentNullException(nameof(sourcePolicy));
        _secretStore = secretStore ?? throw new ArgumentNullException(nameof(secretStore));
        _terminalContext = terminalContext ?? throw new ArgumentNullException(nameof(terminalContext));
        _timeoutPolicy = timeoutPolicy ?? throw new ArgumentNullException(nameof(timeoutPolicy));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<GetAuthenticationCredentialsResponse> GetCredentialsAsync(
        GetAuthenticationCredentialsRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var sourceDecision = _sourcePolicy.Evaluate(request.Uri);
        if (!sourceDecision.IsAuthorized)
        {
            _logger.LogWarning($"Authentication request denied for URI '{request.Uri.GetLeftPart(UriPartial.Path)}': {sourceDecision.Reason}");
            return NotFound("Requested URI is outside the configured repository scope.");
        }

        var readOptions = ResolveSecretReadOptions(request);

        var usernameRead = await _secretStore.ReadSecretAsync(UserEntry, readOptions, cancellationToken).ConfigureAwait(false);
        if (usernameRead.Status != SecretReadStatus.Success)
        {
            return CreateFailureResponse(usernameRead, "username");
        }

        var tokenRead = await _secretStore.ReadSecretAsync(TokenEntry, readOptions, cancellationToken).ConfigureAwait(false);
        if (tokenRead.Status != SecretReadStatus.Success)
        {
            return CreateFailureResponse(tokenRead, "token");
        }

        _logger.LogWarning("Credentials resolved from pass for authorized source.");
        return new GetAuthenticationCredentialsResponse(
            username: usernameRead.Secret,
            password: tokenRead.Secret,
            message: null,
            authenticationTypes: ["basic"],
            responseCode: MessageResponseCode.Success);
    }

    private GetAuthenticationCredentialsResponse CreateFailureResponse(SecretReadResult readResult, string secretKind)
    {
        switch (readResult.Status)
        {
            case SecretReadStatus.NotFound:
            case SecretReadStatus.Empty:
                _logger.LogWarning($"pass secret for {secretKind} unavailable: {readResult.Message}");
                return NotFound($"Credential secret '{secretKind}' is unavailable.");

            case SecretReadStatus.Cancelled:
                _logger.LogWarning($"pass secret retrieval cancelled for {secretKind}.");
                return Error($"Credential secret '{secretKind}' retrieval cancelled.");

            case SecretReadStatus.TimedOut:
                _logger.LogWarning($"pass secret retrieval timed out for {secretKind}.");
                return Error($"Credential secret '{secretKind}' retrieval timed out.");

            default:
                _logger.LogWarning($"pass secret retrieval failed for {secretKind}: {readResult.Message}");
                return Error($"Credential secret '{secretKind}' retrieval failed.");
        }
    }

    private static GetAuthenticationCredentialsResponse NotFound(string message) =>
        new(
            username: null,
            password: null,
            message: message,
            authenticationTypes: null,
            responseCode: MessageResponseCode.NotFound);

    private static GetAuthenticationCredentialsResponse Error(string message) =>
        new(
            username: null,
            password: null,
            message: message,
            authenticationTypes: null,
            responseCode: MessageResponseCode.Error);

    private SecretReadOptions ResolveSecretReadOptions(GetAuthenticationCredentialsRequest request)
    {
        var interactiveRequested = !request.IsNonInteractive && request.CanShowDialog;
        if (!interactiveRequested)
        {
            return SecretReadOptions.Create(_timeoutPolicy.NonInteractiveTimeout);
        }

        if (!_terminalContext.HasUsableGpgTerminal())
        {
            _logger.LogWarning("Interactive authentication requested but no usable GPG_TTY terminal was detected. Falling back to non-interactive timeout.");
            return SecretReadOptions.Create(_timeoutPolicy.NonInteractiveTimeout);
        }

        return SecretReadOptions.Create(_timeoutPolicy.InteractiveTimeout);
    }
}

internal sealed class AuthenticationTimeoutPolicy
{
    public static AuthenticationTimeoutPolicy Default { get; } =
        new(TimeSpan.FromSeconds(8), TimeSpan.FromSeconds(90));

    public TimeSpan NonInteractiveTimeout { get; }
    public TimeSpan InteractiveTimeout { get; }

    public AuthenticationTimeoutPolicy(TimeSpan nonInteractiveTimeout, TimeSpan interactiveTimeout)
    {
        if (nonInteractiveTimeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(nonInteractiveTimeout), "Non-interactive timeout must be positive.");
        }

        if (interactiveTimeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(interactiveTimeout), "Interactive timeout must be positive.");
        }

        NonInteractiveTimeout = nonInteractiveTimeout;
        InteractiveTimeout = interactiveTimeout;
    }
}

internal interface ITerminalContext
{
    bool HasUsableGpgTerminal();
}

internal sealed class ProcessTerminalContext : ITerminalContext
{
    public bool HasUsableGpgTerminal()
    {
        var gpgTty = Environment.GetEnvironmentVariable("GPG_TTY");
        if (string.IsNullOrWhiteSpace(gpgTty))
        {
            return false;
        }

        if (!Path.IsPathRooted(gpgTty))
        {
            return false;
        }

        try
        {
            using var tty = File.Open(gpgTty, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
            return tty.CanRead && tty.CanWrite;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }
}
