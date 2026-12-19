namespace CredentialProvider.Pass.Plugin.Auth;

internal interface ISecretStore
{
    Task<SecretReadResult> ReadSecretAsync(string entryName, SecretReadOptions options, CancellationToken cancellationToken);
}

internal readonly record struct SecretReadOptions(TimeSpan Timeout)
{
    public static SecretReadOptions Create(TimeSpan timeout)
    {
        if (timeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(timeout), "Timeout must be positive.");
        }

        return new SecretReadOptions(timeout);
    }
}

internal enum SecretReadStatus
{
    Success,
    NotFound,
    Empty,
    Failed,
    TimedOut,
    Cancelled
}

internal sealed class SecretReadResult
{
    public SecretReadStatus Status { get; }
    public string? Secret { get; }
    public string Message { get; }

    private SecretReadResult(SecretReadStatus status, string? secret, string message)
    {
        Status = status;
        Secret = secret;
        Message = message;
    }

    public static SecretReadResult Success(string secret) => new(SecretReadStatus.Success, secret, "Secret retrieved.");

    public static SecretReadResult NotFound(string message) => new(SecretReadStatus.NotFound, secret: null, message);

    public static SecretReadResult Empty(string message) => new(SecretReadStatus.Empty, secret: null, message);

    public static SecretReadResult Failed(string message) => new(SecretReadStatus.Failed, secret: null, message);

    public static SecretReadResult TimedOut(string message) => new(SecretReadStatus.TimedOut, secret: null, message);

    public static SecretReadResult Cancelled(string message) => new(SecretReadStatus.Cancelled, secret: null, message);
}
