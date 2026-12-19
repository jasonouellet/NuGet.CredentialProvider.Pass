using System.Diagnostics;
using System.IO;
using System.ComponentModel;

namespace CredentialProvider.Pass.Plugin.Auth;

internal sealed class PassSecretStore : ISecretStore
{
    private readonly IPassCommandExecutor _commandExecutor;

    public PassSecretStore()
        : this(new PassCommandExecutor())
    {
    }

    internal PassSecretStore(IPassCommandExecutor commandExecutor)
    {
        _commandExecutor = commandExecutor ?? throw new ArgumentNullException(nameof(commandExecutor));
    }

    public async Task<SecretReadResult> ReadSecretAsync(string entryName, SecretReadOptions options, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(entryName))
        {
            throw new ArgumentException("Entry name is required.", nameof(entryName));
        }

        if (options.Timeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "Timeout must be positive.");
        }

        try
        {
            var execution = await _commandExecutor.ExecuteShowAsync(entryName, options.Timeout, cancellationToken).ConfigureAwait(false);

            if (execution.ExitCode != 0)
            {
                if (execution.StandardError.Contains("not in the password store", StringComparison.OrdinalIgnoreCase))
                {
                    return SecretReadResult.NotFound("Secret entry does not exist in pass.");
                }

                return SecretReadResult.Failed("pass failed to retrieve secret.");
            }

            var firstLine = ReadFirstLine(execution.StandardOutput);
            if (string.IsNullOrEmpty(firstLine))
            {
                return SecretReadResult.Empty("Secret entry is empty.");
            }

            return SecretReadResult.Success(firstLine);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return SecretReadResult.Cancelled("Secret retrieval cancelled.");
        }
        catch (TimeoutException)
        {
            return SecretReadResult.TimedOut("Secret retrieval timed out.");
        }
        catch (InvalidOperationException)
        {
            return SecretReadResult.Failed("Secret retrieval failed.");
        }
        catch (IOException)
        {
            return SecretReadResult.Failed("Secret retrieval failed.");
        }
        catch (Win32Exception)
        {
            return SecretReadResult.Failed("pass executable is not available.");
        }
    }

    private static string ReadFirstLine(string output)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return string.Empty;
        }

        var firstLine = output.Split('\n')[0].TrimEnd('\r');
        return firstLine;
    }
}

internal interface IPassCommandExecutor
{
    Task<PassCommandExecutionResult> ExecuteShowAsync(string entryName, TimeSpan timeout, CancellationToken cancellationToken);
}

internal sealed class PassCommandExecutor : IPassCommandExecutor
{
    public async Task<PassCommandExecutionResult> ExecuteShowAsync(string entryName, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var process = new Process();
        process.StartInfo = new ProcessStartInfo
        {
            FileName = "pass",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        process.StartInfo.ArgumentList.Add("show");
        process.StartInfo.ArgumentList.Add(entryName);

        if (!process.Start())
        {
            throw new InvalidOperationException("Failed to start pass process.");
        }

        using var timeoutCts = new CancellationTokenSource(timeout);
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

        var stdOutTask = process.StandardOutput.ReadToEndAsync();
        var stdErrTask = process.StandardError.ReadToEndAsync();

        try
        {
            await process.WaitForExitAsync(linkedCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (timeoutCts.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            TryKillProcess(process);
            throw new TimeoutException("pass process timed out.");
        }
        catch (OperationCanceledException)
        {
            TryKillProcess(process);
            throw;
        }

        var stdOut = await stdOutTask.ConfigureAwait(false);
        var stdErr = await stdErrTask.ConfigureAwait(false);
        return new PassCommandExecutionResult(process.ExitCode, stdOut, stdErr);
    }

    private static void TryKillProcess(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                process.WaitForExit(2000);
            }
        }
        catch (InvalidOperationException)
        {
            // best effort
        }
        catch (NotSupportedException)
        {
            // best effort
        }
        catch (Win32Exception)
        {
            // best effort
        }
    }
}

internal sealed class PassCommandExecutionResult
{
    public int ExitCode { get; }
    public string StandardOutput { get; }
    public string StandardError { get; }

    public PassCommandExecutionResult(int exitCode, string standardOutput, string standardError)
    {
        ExitCode = exitCode;
        StandardOutput = standardOutput ?? string.Empty;
        StandardError = standardError ?? string.Empty;
    }
}
