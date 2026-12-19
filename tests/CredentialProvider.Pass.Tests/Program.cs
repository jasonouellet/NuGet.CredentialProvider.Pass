using System.Text;
using System.ComponentModel;
using CredentialProvider.Pass.Plugin;
using CredentialProvider.Pass.Plugin.Auth;
using NuGet.Protocol.Plugins;

return await TestSuite.RunAllAsync();

internal static class TestSuite
{
    public static async Task<int> RunAllAsync()
    {
        await BootstrapProtocolTests.HandshakeAndInitializeSucceedAsync();
        await BootstrapProtocolTests.AuthenticationCapabilityAndUnauthorizedSourceReturnsNotFoundAsync();
        await BootstrapProtocolTests.MalformedAuthenticationPayloadIsRejectedAsync();

        SourcePolicyTests.ConfiguredSourceUrlIsAccepted();
        SourcePolicyTests.UnauthorizedHostnameIsRejected();
        SourcePolicyTests.UnauthorizedRepositoryPathIsRejected();
        SourcePolicyTests.HttpSchemeIsRejected();
        SourcePolicyTests.UnexpectedPortIsRejected();
        SourcePolicyTests.UserInfoIsRejected();
        SourcePolicyTests.QueryIsRejected();
        SourcePolicyTests.FragmentIsRejected();
        SourcePolicyTests.TrailingDotHostnameIsRejected();
        SourcePolicyTests.SubdomainImpersonationIsRejected();
        SourcePolicyTests.EncodedPathSeparatorIsRejected();
        ConfigurationTests.LoadsMultipleSourcesAndEntries();
        ConfigurationTests.AppliesHierarchyAndClear();
        ConfigurationTests.RejectsInvalidConfiguration();
        await ConfigurationTests.UsesEntriesForEachSourceAsync();
        await ConfigurationTests.PluginReadsExplicitConfigurationAsync();

        await PassSecretStoreTests.SuccessfulCredentialRetrievalAsync();
        await PassSecretStoreTests.MissingPassEntryAsync();
        await PassSecretStoreTests.EmptyCredentialAsync();
        await PassSecretStoreTests.PassProcessFailureAsync();
        await PassSecretStoreTests.GpgFailureAsync();
        await PassSecretStoreTests.MissingPassExecutableAsync();
        await PassSecretStoreTests.PassTimeoutAsync();
        await PassSecretStoreTests.CancellationAsync();
        await PassSecretStoreTests.ConfiguredTimeoutIsAppliedAsync();

        await AuthenticationServiceTests.UnauthorizedSourceDoesNotAccessPassAsync();
        await AuthenticationServiceTests.SuccessResponseContainsBasicCredentialsAsync();
        await AuthenticationServiceTests.MissingSecretReturnsNotFoundAsync();
        await AuthenticationServiceTests.EmptySecretReturnsNotFoundAsync();
        await AuthenticationServiceTests.PassFailureReturnsErrorAsync();
        await AuthenticationServiceTests.TimeoutReturnsErrorAsync();
        await AuthenticationServiceTests.InvalidUriReturnsNotFoundAsync();
        await AuthenticationServiceTests.RetryUsesSingleLookupCycleAsync();
        await AuthenticationServiceTests.ConcurrentRequestsRemainIsolatedAsync();
        await AuthenticationServiceTests.CancellationIsIsolatedPerRequestAsync();
        await AuthenticationServiceTests.InteractiveRequestUsesInteractiveTimeoutAsync();
        await AuthenticationServiceTests.NonInteractiveRequestUsesNonInteractiveTimeoutAsync();
        await AuthenticationServiceTests.MissingTerminalFallsBackToNonInteractiveTimeoutAsync();
        await AuthenticationServiceTests.InteractiveTimeoutReturnsErrorAsync();
        await AuthenticationServiceTests.CancellationDuringInteractivePinentryReturnsErrorAsync();
        await AuthenticationServiceTests.SuccessfulRetrievalAfterInteractiveUnlockAsync();
        await AuthenticationServiceTests.NoCredentialLeakageInLogsAsync();

        Console.WriteLine("All tests passed.");
        return 0;
    }
}

internal static class BootstrapProtocolTests
{
    public static async Task HandshakeAndInitializeSucceedAsync()
    {
        await using var harness = await PluginHarness.StartAsync();

        Assert.Equal("2.0.0", harness.Plugin.Connection.ProtocolVersion?.ToNormalizedString(), "Negotiated protocol version should be 2.0.0");

        var response = await harness.Plugin.Connection.SendRequestAndReceiveResponseAsync<InitializeRequest, InitializeResponse>(
            MessageMethod.Initialize,
            new InitializeRequest(clientVersion: "test-client", culture: "en-US", requestTimeout: TimeSpan.FromSeconds(10)),
            CancellationToken.None);

        var initializeResponse = Assert.NotNull(response, "Initialize response should not be null");
        Assert.Equal(MessageResponseCode.Success, initializeResponse.ResponseCode, "Initialize should succeed");
    }

    public static async Task AuthenticationCapabilityAndUnauthorizedSourceReturnsNotFoundAsync()
    {
        await using var harness = await PluginHarness.StartAsync();

        var claimsResponse = await harness.Plugin.Connection.SendRequestAndReceiveResponseAsync<GetOperationClaimsRequest, GetOperationClaimsResponse>(
            MessageMethod.GetOperationClaims,
            new GetOperationClaimsRequest(packageSourceRepository: null, serviceIndexJson: null),
            CancellationToken.None);

        var claims = Assert.NotNull(claimsResponse, "GetOperationClaims response should not be null");
        Assert.True(claims.Claims.Contains(OperationClaim.Authentication), "Authentication capability should be advertised");

        var credentialResponse = await harness.Plugin.Connection.SendRequestAndReceiveResponseAsync<GetAuthenticationCredentialsRequest, GetAuthenticationCredentialsResponse>(
            MessageMethod.GetAuthenticationCredentials,
            new GetAuthenticationCredentialsRequest(new Uri("https://example.test/nuget/v3/index.json"), isRetry: false, isNonInteractive: true, canShowDialog: false),
            CancellationToken.None);

        var credentials = Assert.NotNull(credentialResponse, "GetAuthenticationCredentials response should not be null");
        Assert.Equal(MessageResponseCode.NotFound, credentials.ResponseCode, "Unauthorized source should return NotFound");
    }

    public static async Task MalformedAuthenticationPayloadIsRejectedAsync()
    {
        await using var harness = await PluginHarness.StartAsync();

        try
        {
            await harness.Plugin.Connection.SendRequestAndReceiveResponseAsync<InitializeRequest, GetAuthenticationCredentialsResponse>(
                MessageMethod.GetAuthenticationCredentials,
                new InitializeRequest(clientVersion: "malformed-test", culture: "en-US", requestTimeout: TimeSpan.FromSeconds(5)),
                CancellationToken.None);
            throw new InvalidOperationException("Malformed payload should have failed.");
        }
        catch (Exception ex)
        {
            Assert.True(!ex.ToString().Contains("TEST_SECRET_DO_NOT_EXPOSE_123456789", StringComparison.Ordinal), "Malformed payload failure must not leak synthetic secrets.");
        }
    }
}

internal static class SourcePolicyTests
{
    private static readonly SourcePolicy Policy = new([new CredentialSource(new Uri("https://packages.example.test/nuget/v3/index.json"), "feeds/example/user", "feeds/example/token")]);

    public static void ConfiguredSourceUrlIsAccepted()
    {
        var result = Policy.Find(new Uri("https://packages.example.test/nuget/v3/index.json"));
        Assert.True(result is not null, "Expected URL should be authorized.");
    }

    public static void UnauthorizedHostnameIsRejected()
    {
        var result = Policy.Find(new Uri("https://evil.example.test/nuget/v3/index.json"));
        Assert.True(result is null, "Unexpected host should be rejected.");
    }

    public static void UnauthorizedRepositoryPathIsRejected()
    {
        var result = Policy.Find(new Uri("https://packages.example.test/nuget/other/index.json"));
        Assert.True(result is null, "Unexpected path should be rejected.");
    }

    public static void HttpSchemeIsRejected()
    {
        var result = Policy.Find(new Uri("http://packages.example.test/nuget/v3/index.json"));
        Assert.True(result is null, "HTTP should be rejected.");
    }

    public static void UnexpectedPortIsRejected()
    {
        var result = Policy.Find(new Uri("https://packages.example.test:8443/nuget/v3/index.json"));
        Assert.True(result is null, "Unexpected port should be rejected.");
    }

    public static void UserInfoIsRejected()
    {
        var result = Policy.Find(new Uri("https://user@packages.example.test/nuget/v3/index.json"));
        Assert.True(result is null, "User info should be rejected.");
    }

    public static void QueryIsRejected()
    {
        var result = Policy.Find(new Uri("https://packages.example.test/nuget/v3/index.json?x=1"));
        Assert.True(result is null, "Query should be rejected.");
    }

    public static void FragmentIsRejected()
    {
        var result = Policy.Find(new Uri("https://packages.example.test/nuget/v3/index.json#f"));
        Assert.True(result is null, "Fragment should be rejected.");
    }

    public static void TrailingDotHostnameIsRejected()
    {
        var result = Policy.Find(new Uri("https://packages.example.test./nuget/v3/index.json"));
        Assert.True(result is null, "Trailing-dot host should be rejected.");
    }

    public static void SubdomainImpersonationIsRejected()
    {
        var result = Policy.Find(new Uri("https://packages.example.test.attacker.test/nuget/v3/index.json"));
        Assert.True(result is null, "Subdomain impersonation should be rejected.");
    }

    public static void EncodedPathSeparatorIsRejected()
    {
        var result = Policy.Find(new Uri("https://packages.example.test/nuget/v3%2findex.json"));
        Assert.True(result is null, "Encoded path separators should be rejected.");
    }
}

internal static class PassSecretStoreTests
{
    private static readonly SecretReadOptions DefaultReadOptions = SecretReadOptions.Create(TimeSpan.FromSeconds(8));

    public static async Task SuccessfulCredentialRetrievalAsync()
    {
        var store = new PassSecretStore(new FakePassExecutor(_ => new PassCommandExecutionResult(0, "my-secret\nmetadata", string.Empty)));
        var result = await store.ReadSecretAsync("feeds/example/token", DefaultReadOptions, CancellationToken.None);
        Assert.Equal(SecretReadStatus.Success, result.Status, "Expected successful secret retrieval.");
        Assert.Equal("my-secret", result.Secret, "Expected first line secret extraction.");
    }

    public static async Task MissingPassEntryAsync()
    {
        var store = new PassSecretStore(new FakePassExecutor(_ => new PassCommandExecutionResult(1, string.Empty, "is not in the password store")));
        var result = await store.ReadSecretAsync("feeds/example/missing", DefaultReadOptions, CancellationToken.None);
        Assert.Equal(SecretReadStatus.NotFound, result.Status, "Missing pass entry should map to NotFound.");
    }

    public static async Task EmptyCredentialAsync()
    {
        var store = new PassSecretStore(new FakePassExecutor(_ => new PassCommandExecutionResult(0, "\n", string.Empty)));
        var result = await store.ReadSecretAsync("feeds/example/empty", DefaultReadOptions, CancellationToken.None);
        Assert.Equal(SecretReadStatus.Empty, result.Status, "Empty pass output should map to Empty.");
    }

    public static async Task PassProcessFailureAsync()
    {
        var store = new PassSecretStore(new FakePassExecutor(_ => new PassCommandExecutionResult(2, string.Empty, "gpg failed")));
        var result = await store.ReadSecretAsync("feeds/example/token", DefaultReadOptions, CancellationToken.None);
        Assert.Equal(SecretReadStatus.Failed, result.Status, "pass failure should map to Failed.");
    }

    public static async Task GpgFailureAsync()
    {
        var store = new PassSecretStore(new FakePassExecutor(_ => new PassCommandExecutionResult(1, string.Empty, "gpg: decryption failed: No secret key")));
        var result = await store.ReadSecretAsync("feeds/example/token", DefaultReadOptions, CancellationToken.None);
        Assert.Equal(SecretReadStatus.Failed, result.Status, "GPG failure should map to Failed.");
    }

    public static async Task MissingPassExecutableAsync()
    {
        var store = new PassSecretStore(new FakePassExecutor(_ => throw new Win32Exception("not found")));
        var result = await store.ReadSecretAsync("feeds/example/token", DefaultReadOptions, CancellationToken.None);
        Assert.Equal(SecretReadStatus.Failed, result.Status, "Missing pass executable should map to Failed.");
    }

    public static async Task PassTimeoutAsync()
    {
        var store = new PassSecretStore(new FakePassExecutor(_ => throw new TimeoutException("timeout")));
        var result = await store.ReadSecretAsync("feeds/example/token", DefaultReadOptions, CancellationToken.None);
        Assert.Equal(SecretReadStatus.TimedOut, result.Status, "Timeout should map to TimedOut.");
    }

    public static async Task CancellationAsync()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var store = new PassSecretStore(new FakePassExecutor(_ => throw new OperationCanceledException(cts.Token)));
        var result = await store.ReadSecretAsync("feeds/example/token", DefaultReadOptions, cts.Token);
        Assert.Equal(SecretReadStatus.Cancelled, result.Status, "Cancellation should map to Cancelled.");
    }

    public static async Task ConfiguredTimeoutIsAppliedAsync()
    {
        var executor = new RecordingPassExecutor();
        var store = new PassSecretStore(executor);
        var expectedTimeout = TimeSpan.FromSeconds(90);

        var result = await store.ReadSecretAsync(
            "feeds/example/token",
            SecretReadOptions.Create(expectedTimeout),
            CancellationToken.None);

        Assert.Equal(SecretReadStatus.Success, result.Status, "Expected successful retrieval.");
        Assert.Equal(expectedTimeout, executor.LastTimeout, "Configured timeout should be passed to pass executor.");
    }
}

internal static class AuthenticationServiceTests
{
    private const string SyntheticSecret = "TEST_SECRET_DO_NOT_EXPOSE_123456789";
    private static readonly AuthenticationTimeoutPolicy TimeoutPolicy =
        new(TimeSpan.FromSeconds(8), TimeSpan.FromSeconds(90));

    public static async Task UnauthorizedSourceDoesNotAccessPassAsync()
    {
        var store = new FakeSecretStore();
        var service = CreateService(store, out _);

        var response = await service.GetCredentialsAsync(
            new GetAuthenticationCredentialsRequest(
                new Uri("https://example.test/nuget/v3/index.json"),
                isRetry: false,
                isNonInteractive: true,
                canShowDialog: false),
            CancellationToken.None);

        Assert.Equal(MessageResponseCode.NotFound, response.ResponseCode, "Unauthorized URI should return NotFound.");
        Assert.Equal(0, store.CallCount, "Secret store must not be called for unauthorized URI.");
    }

    public static async Task SuccessResponseContainsBasicCredentialsAsync()
    {
        var store = new FakeSecretStore()
            .With("feeds/example/user", SecretReadResult.Success("john"))
            .With("feeds/example/token", SecretReadResult.Success("tok123"));

        var service = CreateService(store, out _);
        var response = await service.GetCredentialsAsync(AuthorizedRequest(), CancellationToken.None);

        Assert.Equal(MessageResponseCode.Success, response.ResponseCode, "Authorized request should succeed with valid secrets.");
        Assert.Equal("john", response.Username, "Username should match pass secret.");
        Assert.Equal("tok123", response.Password, "Token should match pass secret.");
        Assert.True(response.AuthenticationTypes is not null && response.AuthenticationTypes.Contains("basic"), "Auth types should include basic.");
    }

    public static async Task MissingSecretReturnsNotFoundAsync()
    {
        var store = new FakeSecretStore()
            .With("feeds/example/user", SecretReadResult.Success("john"))
            .With("feeds/example/token", SecretReadResult.NotFound("missing"));

        var service = CreateService(store, out _);
        var response = await service.GetCredentialsAsync(AuthorizedRequest(), CancellationToken.None);

        Assert.Equal(MessageResponseCode.NotFound, response.ResponseCode, "Missing token should return NotFound.");
    }

    public static async Task EmptySecretReturnsNotFoundAsync()
    {
        var store = new FakeSecretStore()
            .With("feeds/example/user", SecretReadResult.Success("john"))
            .With("feeds/example/token", SecretReadResult.Empty("empty"));

        var service = CreateService(store, out _);
        var response = await service.GetCredentialsAsync(AuthorizedRequest(), CancellationToken.None);

        Assert.Equal(MessageResponseCode.NotFound, response.ResponseCode, "Empty token should return NotFound.");
    }

    public static async Task PassFailureReturnsErrorAsync()
    {
        var store = new FakeSecretStore()
            .With("feeds/example/user", SecretReadResult.Success("john"))
            .With("feeds/example/token", SecretReadResult.Failed("pass failed"));

        var service = CreateService(store, out _);
        var response = await service.GetCredentialsAsync(AuthorizedRequest(), CancellationToken.None);

        Assert.Equal(MessageResponseCode.Error, response.ResponseCode, "pass failure should return Error.");
    }

    public static async Task TimeoutReturnsErrorAsync()
    {
        var store = new FakeSecretStore()
            .With("feeds/example/user", SecretReadResult.Success("john"))
            .With("feeds/example/token", SecretReadResult.TimedOut("timed out"));

        var service = CreateService(store, out _);
        var response = await service.GetCredentialsAsync(AuthorizedRequest(), CancellationToken.None);

        Assert.Equal(MessageResponseCode.Error, response.ResponseCode, "Timeout should return Error.");
    }

    public static async Task InvalidUriReturnsNotFoundAsync()
    {
        var store = new FakeSecretStore();
        var service = CreateService(store, out _);
        var response = await service.GetCredentialsAsync(
            new GetAuthenticationCredentialsRequest(
                new Uri("http://packages.example.test/nuget/v3/index.json"),
                isRetry: false,
                isNonInteractive: true,
                canShowDialog: false),
            CancellationToken.None);

        Assert.Equal(MessageResponseCode.NotFound, response.ResponseCode, "Invalid source should return NotFound.");
        Assert.Equal(0, store.CallCount, "Secret store must not be called for invalid source.");
    }

    public static async Task RetryUsesSingleLookupCycleAsync()
    {
        var store = new FakeSecretStore()
            .With("feeds/example/user", SecretReadResult.Success("john"))
            .With("feeds/example/token", SecretReadResult.Success("tok123"));

        var service = CreateService(store, out _);
        var response = await service.GetCredentialsAsync(
            new GetAuthenticationCredentialsRequest(
                new Uri("https://packages.example.test/nuget/v3/index.json"),
                isRetry: true,
                isNonInteractive: true,
                canShowDialog: false),
            CancellationToken.None);

        Assert.Equal(MessageResponseCode.Success, response.ResponseCode, "Retry request should succeed.");
        Assert.Equal(2, store.CallCount, "Retry should trigger exactly one username and one token lookup.");
    }

    public static async Task ConcurrentRequestsRemainIsolatedAsync()
    {
        var store = new DelayedSecretStore(
            userResult: SecretReadResult.Success("john"),
            tokenResult: SecretReadResult.Success(SyntheticSecret),
            delay: TimeSpan.FromMilliseconds(20));
        var service = CreateService(store, out _);

        var tasks = Enumerable.Range(0, 20)
            .Select(_ => service.GetCredentialsAsync(AuthorizedRequest(), CancellationToken.None));

        var responses = await Task.WhenAll(tasks);
        Assert.Equal(40, store.CallCount, "Concurrent calls should perform two lookups each.");
        Assert.True(responses.All(r => r.ResponseCode == MessageResponseCode.Success), "Concurrent requests should all succeed.");
        Assert.True(responses.All(r => r.Password == SyntheticSecret), "No credential crossover should occur.");
    }

    public static async Task CancellationIsIsolatedPerRequestAsync()
    {
        var store = new DelayedSecretStore(
            userResult: SecretReadResult.Success("john"),
            tokenResult: SecretReadResult.Success("tok123"),
            delay: TimeSpan.FromMilliseconds(100));
        var service = CreateService(store, out _);

        using var cts = new CancellationTokenSource();
        var cancelledTask = service.GetCredentialsAsync(AuthorizedRequest(), cts.Token);
        cts.CancelAfter(10);

        var normalTask = service.GetCredentialsAsync(AuthorizedRequest(), CancellationToken.None);
        var responses = await Task.WhenAll(cancelledTask, normalTask);

        Assert.Equal(MessageResponseCode.Error, responses[0].ResponseCode, "Cancelled request should return Error.");
        Assert.Equal(MessageResponseCode.Success, responses[1].ResponseCode, "Independent request should still succeed.");
    }

    public static async Task InteractiveRequestUsesInteractiveTimeoutAsync()
    {
        var store = new FakeSecretStore()
            .With("feeds/example/user", SecretReadResult.Success("john"))
            .With("feeds/example/token", SecretReadResult.Success("tok123"));

        var service = CreateService(store, out _, terminalContext: new FakeTerminalContext(hasUsableGpgTerminal: true));
        var response = await service.GetCredentialsAsync(AuthorizedRequest(isNonInteractive: false, canShowDialog: true), CancellationToken.None);

        Assert.Equal(MessageResponseCode.Success, response.ResponseCode, "Interactive request should succeed.");
        Assert.True(store.ReadOptions.All(o => o.Timeout == TimeSpan.FromSeconds(90)), "Interactive request should use interactive timeout.");
    }

    public static async Task NonInteractiveRequestUsesNonInteractiveTimeoutAsync()
    {
        var store = new FakeSecretStore()
            .With("feeds/example/user", SecretReadResult.Success("john"))
            .With("feeds/example/token", SecretReadResult.Success("tok123"));

        var service = CreateService(store, out _, terminalContext: new FakeTerminalContext(hasUsableGpgTerminal: true));
        var response = await service.GetCredentialsAsync(AuthorizedRequest(isNonInteractive: true, canShowDialog: true), CancellationToken.None);

        Assert.Equal(MessageResponseCode.Success, response.ResponseCode, "Non-interactive request should succeed.");
        Assert.True(store.ReadOptions.All(o => o.Timeout == TimeSpan.FromSeconds(8)), "Non-interactive request should use non-interactive timeout.");
    }

    public static async Task MissingTerminalFallsBackToNonInteractiveTimeoutAsync()
    {
        var store = new FakeSecretStore()
            .With("feeds/example/user", SecretReadResult.Success("john"))
            .With("feeds/example/token", SecretReadResult.Success("tok123"));

        var service = CreateService(store, out _, terminalContext: new FakeTerminalContext(hasUsableGpgTerminal: false));
        var response = await service.GetCredentialsAsync(AuthorizedRequest(isNonInteractive: false, canShowDialog: true), CancellationToken.None);

        Assert.Equal(MessageResponseCode.Success, response.ResponseCode, "Interactive request should still succeed with fallback timeout.");
        Assert.True(store.ReadOptions.All(o => o.Timeout == TimeSpan.FromSeconds(8)), "Missing terminal should force non-interactive timeout.");
    }

    public static async Task InteractiveTimeoutReturnsErrorAsync()
    {
        var store = new FakeSecretStore()
            .With("feeds/example/user", SecretReadResult.Success("john"))
            .With("feeds/example/token", SecretReadResult.TimedOut("timed out"));

        var service = CreateService(store, out _, terminalContext: new FakeTerminalContext(hasUsableGpgTerminal: true));
        var response = await service.GetCredentialsAsync(AuthorizedRequest(isNonInteractive: false, canShowDialog: true), CancellationToken.None);

        Assert.Equal(MessageResponseCode.Error, response.ResponseCode, "Interactive timeout should return Error.");
        Assert.True(store.ReadOptions.All(o => o.Timeout == TimeSpan.FromSeconds(90)), "Interactive timeout path should still use interactive timeout.");
    }

    public static async Task CancellationDuringInteractivePinentryReturnsErrorAsync()
    {
        var store = new DelayedSecretStore(
            userResult: SecretReadResult.Cancelled("cancelled"),
            tokenResult: SecretReadResult.Success("tok123"),
            delay: TimeSpan.FromMilliseconds(100));
        var service = CreateService(store, out _, terminalContext: new FakeTerminalContext(hasUsableGpgTerminal: true));

        using var cts = new CancellationTokenSource(10);
        var response = await service.GetCredentialsAsync(AuthorizedRequest(isNonInteractive: false, canShowDialog: true), cts.Token);

        Assert.Equal(MessageResponseCode.Error, response.ResponseCode, "Cancellation during interactive retrieval should return Error.");
    }

    public static async Task SuccessfulRetrievalAfterInteractiveUnlockAsync()
    {
        var store = new FakeSecretStore()
            .With("feeds/example/user", SecretReadResult.Success("john"))
            .With("feeds/example/token", SecretReadResult.Success("tok123"));

        var service = CreateService(store, out _, terminalContext: new FakeTerminalContext(hasUsableGpgTerminal: true));
        var response = await service.GetCredentialsAsync(AuthorizedRequest(isNonInteractive: false, canShowDialog: true), CancellationToken.None);

        Assert.Equal(MessageResponseCode.Success, response.ResponseCode, "Interactive retrieval should succeed after unlock.");
        Assert.Equal("john", response.Username, "Username should match.");
        Assert.Equal("tok123", response.Password, "Token should match.");
    }

    public static async Task NoCredentialLeakageInLogsAsync()
    {
        const string user = "unit-user";
        const string token = SyntheticSecret;

        var store = new FakeSecretStore()
            .With("feeds/example/user", SecretReadResult.Success(user))
            .With("feeds/example/token", SecretReadResult.Success(token));

        var service = CreateService(store, out var logOutput);
        var response = await service.GetCredentialsAsync(AuthorizedRequest(), CancellationToken.None);
        Assert.Equal(MessageResponseCode.Success, response.ResponseCode, "Expected success.");

        var logs = logOutput.ToString();
        Assert.True(!logs.Contains(user, StringComparison.Ordinal), "Logs must not contain username.");
        Assert.True(!logs.Contains(token, StringComparison.Ordinal), "Logs must not contain token.");
        Assert.True(!response.ToString()!.Contains(SyntheticSecret, StringComparison.Ordinal), "Response string representation must not expose synthetic secret.");
    }

    private static AuthenticationCredentialsService CreateService(
        ISecretStore store,
        out StringBuilder logOutput,
        ITerminalContext? terminalContext = null)
    {
        logOutput = new StringBuilder();
        var logger = new PluginStderrLogger(new StringWriter(logOutput));
        return new AuthenticationCredentialsService(
            new SourcePolicy([new CredentialSource(new Uri("https://packages.example.test/nuget/v3/index.json"), "feeds/example/user", "feeds/example/token")]),
            store,
            terminalContext ?? new FakeTerminalContext(hasUsableGpgTerminal: false),
            TimeoutPolicy,
            logger);
    }

    private static GetAuthenticationCredentialsRequest AuthorizedRequest(bool isNonInteractive = true, bool canShowDialog = false) =>
        new(new Uri("https://packages.example.test/nuget/v3/index.json"), isRetry: false, isNonInteractive: isNonInteractive, canShowDialog: canShowDialog);
}

internal sealed class FakePassExecutor(Func<string, PassCommandExecutionResult> behavior) : IPassCommandExecutor
{
    public Task<PassCommandExecutionResult> ExecuteShowAsync(string entryName, TimeSpan timeout, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(behavior(entryName));
    }
}

internal sealed class RecordingPassExecutor : IPassCommandExecutor
{
    public TimeSpan LastTimeout { get; private set; }

    public Task<PassCommandExecutionResult> ExecuteShowAsync(string entryName, TimeSpan timeout, CancellationToken cancellationToken)
    {
        LastTimeout = timeout;
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(new PassCommandExecutionResult(0, "my-secret", string.Empty));
    }
}

internal sealed class FakeSecretStore : ISecretStore
{
    private readonly Dictionary<string, SecretReadResult> _results = new(StringComparer.Ordinal);
    public int CallCount { get; private set; }
    public List<SecretReadOptions> ReadOptions { get; } = [];

    public FakeSecretStore With(string entry, SecretReadResult result)
    {
        _results[entry] = result;
        return this;
    }

    public Task<SecretReadResult> ReadSecretAsync(string entryName, SecretReadOptions options, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        CallCount++;
        ReadOptions.Add(options);
        if (_results.TryGetValue(entryName, out var result))
        {
            return Task.FromResult(result);
        }

        return Task.FromResult(SecretReadResult.NotFound("Missing"));
    }
}

internal sealed class DelayedSecretStore(SecretReadResult userResult, SecretReadResult tokenResult, TimeSpan delay) : ISecretStore
{
    private int _callCount;
    public int CallCount => _callCount;
    public List<SecretReadOptions> ReadOptions { get; } = [];

    public async Task<SecretReadResult> ReadSecretAsync(string entryName, SecretReadOptions options, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _callCount);
        ReadOptions.Add(options);
        try
        {
            await Task.Delay(delay, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return SecretReadResult.Cancelled("cancelled");
        }

        return entryName switch
        {
            "feeds/example/user" => userResult,
            "feeds/example/token" => tokenResult,
            _ => SecretReadResult.NotFound("Missing")
        };
    }
}

internal sealed class FakeTerminalContext(bool hasUsableGpgTerminal) : ITerminalContext
{
    public bool HasUsableGpgTerminal() => hasUsableGpgTerminal;
}

internal sealed class PluginHarness : IAsyncDisposable
{
    private readonly PluginFactory _pluginFactory;

    public IPlugin Plugin { get; }

    private PluginHarness(PluginFactory pluginFactory, IPlugin plugin)
    {
        _pluginFactory = pluginFactory;
        Plugin = plugin;
    }

    public static async Task<PluginHarness> StartAsync()
    {
        var pluginAssemblyPath = Path.Combine(
            AppContext.BaseDirectory,
            "CredentialProvider.Pass.dll");

        if (!File.Exists(pluginAssemblyPath))
        {
            throw new FileNotFoundException(
                $"Plugin assembly not found at {pluginAssemblyPath}");
        }

        var pluginFile = new PluginFile(
            pluginAssemblyPath,
            new Lazy<PluginFileState>(() => PluginFileState.Valid),
            requiresDotnetHost: true);

        var pluginFactory = new PluginFactory(TimeSpan.FromMinutes(1));
        var requestHandlers = new RequestHandlers();
        var options = ConnectionOptions.CreateDefault();

        var plugin = await pluginFactory.GetOrCreateAsync(
            pluginFile,
            arguments: ["-Plugin"],
            requestHandlers,
            options,
            CancellationToken.None);

        return new PluginHarness(pluginFactory, plugin);
    }

    public ValueTask DisposeAsync()
    {
        _pluginFactory.Dispose();
        return ValueTask.CompletedTask;
    }
}

internal static class Assert
{
    public static void True(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    public static T NotNull<T>(T? value, string message)
        where T : class
    {
        if (value is null)
        {
            throw new InvalidOperationException(message);
        }

        return value;
    }

    public static void Equal<T>(T expected, T actual, string message)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException($"{message}. Expected: {expected}. Actual: {actual}.");
        }
    }
}
