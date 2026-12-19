namespace CredentialProvider.Pass.Plugin.Auth;

internal sealed class ArtifactorySourcePolicy
{
    private static readonly Uri AllowedServiceIndex = new("https://iafgprod.jfrog.io/artifactory/api/nuget/v3/stable-nuget-virtual/index.json", UriKind.Absolute);
    private static readonly string AllowedIdnHost = AllowedServiceIndex.IdnHost;

    public AuthorizationDecision Evaluate(Uri? requestUri)
    {
        if (requestUri is null || !requestUri.IsAbsoluteUri)
        {
            return AuthorizationDecision.Deny("Request URI is missing or not absolute.");
        }

        if (!string.Equals(requestUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return AuthorizationDecision.Deny("Only HTTPS requests are authorized.");
        }

        if (!requestUri.IsDefaultPort)
        {
            return AuthorizationDecision.Deny("Unexpected explicit port.");
        }

        if (!string.IsNullOrEmpty(requestUri.UserInfo))
        {
            return AuthorizationDecision.Deny("User info in URI is not allowed.");
        }

        if (!string.IsNullOrEmpty(requestUri.Query) || !string.IsNullOrEmpty(requestUri.Fragment))
        {
            return AuthorizationDecision.Deny("Query or fragment is not allowed.");
        }

        if (requestUri.HostNameType != UriHostNameType.Dns)
        {
            return AuthorizationDecision.Deny("Only DNS hostnames are authorized.");
        }

        if (!string.Equals(requestUri.IdnHost, AllowedIdnHost, StringComparison.OrdinalIgnoreCase))
        {
            return AuthorizationDecision.Deny("Host is not authorized.");
        }

        var escapedPath = requestUri.GetComponents(UriComponents.Path, UriFormat.UriEscaped);
        if (escapedPath.Contains("%2f", StringComparison.OrdinalIgnoreCase)
            || escapedPath.Contains("%5c", StringComparison.OrdinalIgnoreCase))
        {
            return AuthorizationDecision.Deny("Encoded path separators are not allowed.");
        }

        if (!string.Equals(requestUri.AbsolutePath, AllowedServiceIndex.AbsolutePath, StringComparison.Ordinal))
        {
            return AuthorizationDecision.Deny("Repository path is not authorized.");
        }

        return AuthorizationDecision.Allow();
    }
}

internal readonly record struct AuthorizationDecision(bool IsAuthorized, string Reason)
{
    public static AuthorizationDecision Allow() => new(true, "Authorized.");

    public static AuthorizationDecision Deny(string reason) => new(false, reason);
}
