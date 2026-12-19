using NuGet.Common;

namespace CredentialProvider.Pass.Plugin;

internal sealed class PluginStderrLogger
{
    private readonly object _gate = new();
    private readonly TextWriter _writer;
    private const string Prefix = "[CredentialProvider.Pass]";
    private LogLevel _minimumLevel = LogLevel.Warning;

    public PluginStderrLogger()
        : this(Console.Error)
    {
    }

    internal PluginStderrLogger(TextWriter writer)
    {
        _writer = writer ?? throw new ArgumentNullException(nameof(writer));
    }

    public void SetMinimumLevel(LogLevel logLevel)
    {
        _minimumLevel = logLevel;
    }

    public void LogInfo(string message)
    {
        Write(LogLevel.Information, message);
    }

    public void LogError(string message)
    {
        Write(LogLevel.Error, message);
    }

    public void LogWarning(string message)
    {
        Write(LogLevel.Warning, message);
    }

    private void Write(LogLevel level, string message)
    {
        if (level < _minimumLevel)
        {
            return;
        }

        lock (_gate)
        {
            _writer.WriteLine($"[{DateTimeOffset.UtcNow:O}] {Prefix} [{level}] {message}");
            _writer.Flush();
        }
    }
}
