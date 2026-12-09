using LazyTuiHub.Cli;
using LazyTuiHub.Commands;
using LazyTuiHub.Desktop;
using LazyTuiHub.Examples;
using Microsoft.Extensions.Options;

namespace LazyTuiHub;

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            return Run(args);
        }
        catch (OptionsValidationException error)
        {
            Console.Error.WriteLine(error.Message);
            return 1;
        }
    }

    private static int Run(string[] args)
    {
        if (args.Contains("--desktop", StringComparer.Ordinal) || args.Length == 0)
        {
            var options = args.Where(value => !string.Equals(value, "--desktop", StringComparison.Ordinal)).ToArray();
            options = DesktopArguments(options);
            return DesktopLauncher.Run(options, (workspaceArgs, configure) =>
                ApplicationHost.CreateDesktop(workspaceArgs, configure)
            );
        }
        RunAsync(args).GetAwaiter().GetResult();
        return Environment.ExitCode;
    }

    private static string[] DesktopArguments(string[] args)
    {
#if CI_DISTRIBUTION
        using var config = new ConfigurationManager();
        config.AddEnvironmentVariables().AddCommandLine(args);
        if (config["database"] is null && config["endpoint"] is null)
            return
            [
                .. args,
                "--database",
                Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "LazyTuiHub",
                    "workspace.db"
                ),
            ];
#endif
        return args;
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
