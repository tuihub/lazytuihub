using System.Data.Common;
using Grpc.Core;
using LazyTuiHub.Cli;
using LazyTuiHub.Framework;
using LazyTuiHub.Interaction;
using Microsoft.Extensions.Options;

namespace LazyTuiHub;

public static class Program
{
    public static int Main(string[] args)
    {
        try
        {
            RunAsync(args).GetAwaiter().GetResult();
            return Environment.ExitCode;
        }
        catch (OptionsValidationException error)
        {
            Console.Error.WriteLine(error.Message);
            return 1;
        }
    }

    private static async Task RunAsync(string[] args)
    {
        var cli = args.Contains("--cli", StringComparer.Ordinal);
        if (cli)
        {
            try
            {
                args = ConsoleArguments.Parse(
                    args.Where(value => !string.Equals(value, "--cli", StringComparison.Ordinal)).ToArray()
                );
            }
            catch (ArgumentException error)
            {
                await Console.Error.WriteLineAsync(error.Message);
                Environment.ExitCode = 1;
                return;
            }
        }
        using var options = new ConfigurationManager();
        options.AddEnvironmentVariables().AddCommandLine(args);
        if (options["endpoint"] is not null && (cli || options["command"] is not null))
        {
            options["plugin-directory"] ??= HostComposition.PluginDirectory(options);
            Environment.ExitCode = await CapabilityConsole.UntilCancelledAsync(token =>
                RemoteConsole.RunAsync(options, token)
            );
            return;
        }
        if (cli || options["command"] is not null)
        {
            Environment.ExitCode = await CapabilityConsole.UntilCancelledAsync(token => RunLocalCliAsync(args, token));
            return;
        }
        await using var app = ApplicationHost.Create(args);
        await app.RunAsync();
    }

    private static async Task<int> RunLocalCliAsync(string[] args, CancellationToken token)
    {
        try
        {
            using var host = ApplicationHost.CreateCli(args);
            return await CapabilityConsole.RunAsync(
                host.Services.GetRequiredService<CapabilityCatalog>(),
                host.Services.GetRequiredService<IConfiguration>(),
                token
            );
        }
        catch (Exception error)
            when (error
                    is PipelineExecutionException
                        or DbException
                        or RpcException
                        or ArgumentException
                        or InvalidOperationException
                        or KeyNotFoundException
                        or System.Text.Json.JsonException
                        or HttpRequestException
                        or FormatException
                        or IOException
            )
        {
            await Console.Error.WriteLineAsync(error.Message.AsMemory(), CancellationToken.None);
            return 1;
        }
    }
}
