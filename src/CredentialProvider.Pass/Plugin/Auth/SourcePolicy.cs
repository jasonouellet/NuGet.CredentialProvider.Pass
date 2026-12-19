namespace CredentialProvider.Pass.Plugin.Auth;

internal sealed record CredentialSource(Uri Uri, string UsernameEntry, string PasswordEntry);

internal sealed class SourcePolicy
{
    private readonly IReadOnlyList<CredentialSource> _sources;

    public SourcePolicy(IReadOnlyList<CredentialSource> sources)
    {
        _sources = sources ?? throw new ArgumentNullException(nameof(sources));
    }

    public CredentialSource? Find(Uri? requestUri)
    {
        if (!IsValidUri(requestUri))
        {
            return null;
        }

        return _sources.SingleOrDefault(source =>
            source.Uri.Port == requestUri!.Port
            && string.Equals(source.Uri.IdnHost, requestUri.IdnHost, StringComparison.OrdinalIgnoreCase)
            && string.Equals(source.Uri.AbsolutePath, requestUri.AbsolutePath, StringComparison.Ordinal));
    }

    public static bool IsValidUri(Uri? uri)
    {
        if (uri is null || !uri.IsAbsoluteUri
            || !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrEmpty(uri.Host)
            || !string.IsNullOrEmpty(uri.UserInfo)
            || !string.IsNullOrEmpty(uri.Query)
            || !string.IsNullOrEmpty(uri.Fragment))
        {
            return false;
        }

        var path = uri.GetComponents(UriComponents.Path, UriFormat.UriEscaped);
        return !path.Contains("%2f", StringComparison.OrdinalIgnoreCase)
            && !path.Contains("%5c", StringComparison.OrdinalIgnoreCase);
    }
}
