using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LazyTuiHub.Plugins;

public sealed partial class PluginTaskRunner(PluginRuntime plugins)
{
    private readonly ConcurrentDictionary<(string Plugin, string Task), string> states = new();

    public async Task<IReadOnlyList<PluginTaskView>> ListAsync(CancellationToken token)
    {
        var result = new List<PluginTaskView>();
        foreach (var plugin in plugins.List())
        {
            var id = plugin.Saved.Spec.Id;
            foreach (var task in plugin.Saved.Declaration.Tasks)
            {
                var problem = plugins.IsActive(id) ? null : plugin.Reason ?? plugin.Activation;
                problem ??= await ProblemAsync(task, token);
                var state = problem is null ? states.GetValueOrDefault((id, task.Id)) ?? "ready" : "unavailable";
                result.Add(new(id, task, state, problem));
            }
        }
        return result;
    }

    internal void MarkUnstartedStopped()
    {
        foreach (var (id, task) in plugins.ActiveTasks)
            states.TryAdd((id, task.Id), "stopped");
    }

    internal async Task RunAsync(IServiceProvider services, CancellationToken token)
    {
        var runnable = (await ListAsync(token))
            .Where(task => string.Equals(task.State, "ready", StringComparison.Ordinal))
            .ToArray();
        await Task.WhenAll(
            runnable.Select(async task =>
            {
                states[(task.PluginId, task.Declaration.Id)] = "running";
                try
                {
                    await plugins.GetActiveTask(task.PluginId, task.Declaration.Id).Run(services, token);
                    states[(task.PluginId, task.Declaration.Id)] = "completed";
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    states[(task.PluginId, task.Declaration.Id)] = "stopped";
                }
                catch (Exception error)
                {
                    states[(task.PluginId, task.Declaration.Id)] = $"failed: {error.Message}";
                    LogTaskFailure(
                        services.GetRequiredService<ILogger<PluginTaskRunner>>(),
                        task.PluginId,
                        task.Declaration.Id,
                        error
                    );
                }
            })
        );
    }

    private async Task<string?> ProblemAsync(DeclaredTask task, CancellationToken token)
    {
        foreach (var name in task.Workflows)
        {
            try
            {
                var description = await plugins.Workflows.DescribeAsync(plugins.Workflows.Get(name), token);
                if (description.Problems is [var issue, ..])
                    return $"{issue.NodeType} (plugin {issue.PluginId ?? "unknown"}): {issue.Reason}";
            }
            catch (KeyNotFoundException error)
            {
                return error.Message;
            }
        }
        return null;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Plugin {PluginId} task {TaskId} failed.")]
    private static partial void LogTaskFailure(ILogger logger, string pluginId, string taskId, Exception exception);
}
