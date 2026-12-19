using LazyTuiHub.Cli;
using LazyTuiHub.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

IConfiguration options;
try
{
    options = AppConfiguration.Load(ConsoleArguments.Parse(args), typeof(RemoteConsole).Assembly);
}
catch (Exception error) when (error is ArgumentException or OptionsValidationException)
{
    await Console.Error.WriteLineAsync(error.Message);
    return 1;
}
return await CapabilityConsole.UntilCancelledAsync(token => RemoteConsole.RunAsync(options, token));
