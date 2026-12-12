using LazyTuiHub.Cli;
using LazyTuiHub.Commands;
using LazyTuiHub.Examples;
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
        if (args.Contains("--workflow-demo", StringComparer.Ordinal))
        {
            await WorkflowDemo.RunAsync();
            return;
        }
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
            Environment.ExitCode = await CapabilityConsole.UntilCancelledAsync(token =>
                CommandRunner.RunAsync(args, token)
            );
            return;
        }
        await using var app = ApplicationHost.Create(args);
        if (app.Configuration.GetValue<bool>("demo"))
            await GreetingDemo.RunAsync(app);
        else
            await app.RunAsync();
    }
}
