using CredentialProvider.Pass.Plugin;

if (!args.Contains("-Plugin", StringComparer.OrdinalIgnoreCase))
{
    Console.Error.WriteLine("This executable is a NuGet cross-platform plugin and must be started by NuGet with the -Plugin argument.");
    return 1;
}

using var tokenSource = new CancellationTokenSource();

Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    tokenSource.Cancel();
};

return await PluginHost.RunAsync(tokenSource.Token);
