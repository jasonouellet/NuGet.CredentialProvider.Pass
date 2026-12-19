using CredentialProvider.Pass.Plugin;
using CredentialProvider.Pass.Plugin.Auth;
using NuGet.Protocol.Plugins;

internal static class ConfigurationTests
{
    private const string FirstUri = "https://packages.example.test/v3/index.json";
    private const string SecondUri = "https://other.example.test:8443/feed/index.json";

    public static void LoadsMultipleSourcesAndEntries()
    {
        using var fixture = new ConfigFixture();
        var path = fixture.Write("custom.config", """
            <configuration>
              <passCredentials>
                <add key="first" value="https://packages.example.test/v3/index.json" username="team/first-user" password="team/first-token" />
                <add key="second" value="https://other.example.test:8443/feed/index.json" username="team/second-user" password="team/second-token" />
              </passCredentials>
            </configuration>
            """);

        var policy = CredentialSourceConfiguration.Load(fixture.Root, path);
        var first = Assert.NotNull(policy.Find(new Uri(FirstUri)), "First source should be configured");
        var second = Assert.NotNull(policy.Find(new Uri(SecondUri)), "Second source should be configured");
        Assert.Equal("team/first-user", first.UsernameEntry, "First source username entry");
        Assert.Equal("team/first-token", first.PasswordEntry, "First source password entry");
        Assert.Equal("team/second-user", second.UsernameEntry, "Second source username entry");
        Assert.Equal("team/second-token", second.PasswordEntry, "Second source password entry");
        Assert.True(policy.Find(new Uri("https://other.example.test/feed/index.json")) is null, "A different port must be rejected");
        Assert.True(policy.Find(new Uri("https://other.example.test:8443/feed/other.json")) is null, "A different path must be rejected");
    }

    public static void AppliesHierarchyAndClear()
    {
        using var fixture = new ConfigFixture();
        fixture.Write("NuGet.Config", """
            <configuration>
              <passCredentials>
                <clear />
                <add key="first" value="https://packages.example.test/v3/index.json" username="parent/user" password="parent/token" />
              </passCredentials>
            </configuration>
            """);
        var child = Path.Combine(fixture.Root, "child");
        Directory.CreateDirectory(child);
        File.WriteAllText(Path.Combine(child, "NuGet.Config"), """
            <configuration>
              <passCredentials>
                <clear />
                <add key="second" value="https://other.example.test:8443/feed/index.json" username="child/user" password="child/token" />
              </passCredentials>
            </configuration>
            """);

        var policy = CredentialSourceConfiguration.Load(child, null);
        Assert.True(policy.Find(new Uri(FirstUri)) is null, "A clear element should remove parent entries");
        Assert.Equal("child/user", Assert.NotNull(policy.Find(new Uri(SecondUri)), "Child entry should be loaded").UsernameEntry, "Child entry should be selected");
    }

    public static void RejectsInvalidConfiguration()
    {
        using var fixture = new ConfigFixture();
        foreach (var entry in new[]
        {
            """<add key="bad" value="http://packages.example.test/v3/index.json" username="user" password="token" />""",
            """<add key="bad" value="https://packages.example.test/v3/index.json" username="user" />""",
            """<add key="bad" value="https://packages.example.test/v3/index.json" username="../user" password="token" />""",
            """<add key="bad" value="https://packages.example.test/v3/index.json" username="-c" password="token" />""",
            """
            <add key="one" value="https://packages.example.test/v3/index.json" username="user" password="token" />
            <add key="two" value="https://packages.example.test/v3/index.json" username="other" password="token" />
            """
        })
        {
            var path = fixture.Write("invalid.config", $"<configuration><passCredentials>{entry}</passCredentials></configuration>");
            try
            {
                CredentialSourceConfiguration.Load(fixture.Root, path);
                throw new InvalidOperationException("Invalid configuration should have been rejected.");
            }
            catch (InvalidDataException)
            {
            }
        }

        try
        {
            CredentialSourceConfiguration.Load(fixture.Root, Path.Combine(fixture.Root, "missing.config"));
            throw new InvalidOperationException("A missing explicit configuration should have been rejected.");
        }
        catch (FileNotFoundException)
        {
        }
    }

    public static async Task UsesEntriesForEachSourceAsync()
    {
        using var fixture = new ConfigFixture();
        var path = fixture.Write("custom.config", """
            <configuration>
              <passCredentials>
                <add key="first" value="https://packages.example.test/v3/index.json" username="first/user" password="first/token" />
                <add key="second" value="https://other.example.test:8443/feed/index.json" username="second/user" password="second/token" />
              </passCredentials>
            </configuration>
            """);
        var store = new FakeSecretStore()
            .With("first/user", SecretReadResult.Success("first-user"))
            .With("first/token", SecretReadResult.Success("first-password"))
            .With("second/user", SecretReadResult.Success("second-user"))
            .With("second/token", SecretReadResult.Success("second-password"));
        var service = new AuthenticationCredentialsService(
            CredentialSourceConfiguration.Load(fixture.Root, path),
            store,
            new FakeTerminalContext(false),
            AuthenticationTimeoutPolicy.Default,
            new PluginStderrLogger(new StringWriter()));

        foreach (var (uri, username, password) in new[]
        {
            (FirstUri, "first-user", "first-password"),
            (SecondUri, "second-user", "second-password")
        })
        {
            var response = await service.GetCredentialsAsync(
                new GetAuthenticationCredentialsRequest(new Uri(uri), false, true, false), CancellationToken.None);
            Assert.Equal(MessageResponseCode.Success, response.ResponseCode, "Configured source should authenticate");
            Assert.Equal(username, response.Username, "Source should use its own username entry");
            Assert.Equal(password, response.Password, "Source should use its own password entry");
        }

        var denied = await service.GetCredentialsAsync(
            new GetAuthenticationCredentialsRequest(new Uri("https://unknown.example.test/v3/index.json"), false, true, false), CancellationToken.None);
        Assert.Equal(MessageResponseCode.NotFound, denied.ResponseCode, "Unconfigured source should be rejected");
        Assert.Equal(4, store.CallCount, "Unconfigured source must not access pass");
    }

    public static async Task PluginReadsExplicitConfigurationAsync()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using var fixture = new ConfigFixture();
        var path = fixture.Write("custom.config", """
            <configuration>
              <passCredentials>
                <add key="first" value="https://packages.example.test/v3/index.json" username="first/user" password="first/token" />
              </passCredentials>
            </configuration>
            """);
        var executable = fixture.Write("pass", """
            #!/bin/sh
            case "$2" in
              first/user) printf '%s\n' 'plugin-user' ;;
              first/token) printf '%s\n' 'plugin-password' ;;
              *) exit 1 ;;
            esac
            """);
        File.SetUnixFileMode(executable, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        var previousConfig = Environment.GetEnvironmentVariable(CredentialSourceConfiguration.ConfigFileEnvironmentVariable);
        var previousPath = Environment.GetEnvironmentVariable("PATH");
        try
        {
            Environment.SetEnvironmentVariable(CredentialSourceConfiguration.ConfigFileEnvironmentVariable, path);
            Environment.SetEnvironmentVariable("PATH", $"{fixture.Root}{Path.PathSeparator}{previousPath}");
            await using var harness = await PluginHarness.StartAsync();
            var response = await harness.Plugin.Connection.SendRequestAndReceiveResponseAsync<GetAuthenticationCredentialsRequest, GetAuthenticationCredentialsResponse>(
                MessageMethod.GetAuthenticationCredentials,
                new GetAuthenticationCredentialsRequest(new Uri(FirstUri), false, true, false),
                CancellationToken.None);
            var credentials = Assert.NotNull(response, "Plugin response should not be null");
            Assert.Equal(MessageResponseCode.Success, credentials.ResponseCode, "Plugin should load the explicit configuration");
            Assert.Equal("plugin-user", credentials.Username, "Plugin should read the configured username");
            Assert.Equal("plugin-password", credentials.Password, "Plugin should read the configured password");

            fixture.Write("custom.config", """
                <configuration><passCredentials>
                  <add key="invalid" value="http://packages.example.test/v3/index.json" username="user" password="token" />
                </passCredentials></configuration>
                """);
            var invalidResponse = await harness.Plugin.Connection.SendRequestAndReceiveResponseAsync<GetAuthenticationCredentialsRequest, GetAuthenticationCredentialsResponse>(
                MessageMethod.GetAuthenticationCredentials,
                new GetAuthenticationCredentialsRequest(new Uri(FirstUri), false, true, false),
                CancellationToken.None);
            Assert.Equal(MessageResponseCode.Error, Assert.NotNull(invalidResponse, "Invalid configuration should return a response").ResponseCode, "Invalid configuration should return an error");
        }
        finally
        {
            Environment.SetEnvironmentVariable(CredentialSourceConfiguration.ConfigFileEnvironmentVariable, previousConfig);
            Environment.SetEnvironmentVariable("PATH", previousPath);
        }
    }

    private sealed class ConfigFixture : IDisposable
    {
        public string Root { get; } = Path.Combine(Path.GetTempPath(), $"credential-provider-pass-{Guid.NewGuid():N}");

        public ConfigFixture() => Directory.CreateDirectory(Root);

        public string Write(string name, string content)
        {
            var path = Path.Combine(Root, name);
            File.WriteAllText(path, content);
            return path;
        }

        public void Dispose() => Directory.Delete(Root, recursive: true);
    }
}
