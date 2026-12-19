using NuGet.Configuration;

namespace CredentialProvider.Pass.Plugin.Auth;

internal static class CredentialSourceConfiguration
{
    public const string ConfigFileEnvironmentVariable = "NUGET_PASS_CONFIG_FILE";

    public static SourcePolicy Load(string root, string? configFile)
    {
        ISettings settings;
        if (configFile is null)
        {
            settings = Settings.LoadDefaultSettings(root);
        }
        else
        {
            if (string.IsNullOrWhiteSpace(configFile))
            {
                throw new InvalidDataException($"{ConfigFileEnvironmentVariable} must identify an existing configuration file.");
            }

            var path = Path.GetFullPath(configFile);
            if (!File.Exists(path))
            {
                throw new FileNotFoundException("The configured NuGet configuration file was not found.", path);
            }

            settings = Settings.LoadSpecificSettings(Path.GetDirectoryName(path)!, Path.GetFileName(path));
        }

        var sources = new List<CredentialSource>();
        var section = settings.GetSection("passCredentials");
        if (section is null)
        {
            return new SourcePolicy(sources);
        }

        foreach (var item in section.Items)
        {
            if (item is ClearItem)
            {
                continue;
            }

            if (item is not AddItem entry
                || !Uri.TryCreate(entry.Value, UriKind.Absolute, out var uri)
                || !SourcePolicy.IsValidUri(uri)
                || !entry.AdditionalAttributes.TryGetValue("username", out var username)
                || !entry.AdditionalAttributes.TryGetValue("password", out var password)
                || !IsValidEntry(username)
                || !IsValidEntry(password))
            {
                throw new InvalidDataException("A passCredentials entry is invalid.");
            }

            if (new SourcePolicy(sources).Find(uri) is not null)
            {
                throw new InvalidDataException("Multiple passCredentials entries refer to the same source URI.");
            }

            sources.Add(new CredentialSource(uri, username, password));
        }

        return new SourcePolicy(sources);
    }

    private static bool IsValidEntry(string entry) =>
        !string.IsNullOrWhiteSpace(entry)
        && !entry.StartsWith('-')
        && !entry.Any(char.IsControl)
        && !Path.IsPathRooted(entry)
        && !entry.Split('/').Any(part => part is "" or "." or "..");
}
