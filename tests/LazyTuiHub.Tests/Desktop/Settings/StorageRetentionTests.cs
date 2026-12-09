using System.Windows.Input;
using LazyTuiHub.Dao;
using LazyTuiHub.Desktop.Settings.Storage;
using LazyTuiHub.Framework;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk.Avalonia;
using LazyTuiHub.UniversalUi;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed class StorageRetentionTests
{
    [Fact]
    public async Task CleanupRequiresConfirmationAndHonorsPausedAndPrivateTables()
    {
        using var workspace = new PluginWorkspace();
        using var http = new HttpClient();
        await using var host = PluginTestHost.Create(workspace.Database, http);
        var runtime = host.Services.GetRequiredService<PluginRuntime>();
        var records = runtime.Daos.Resolve<IRecordDao>(new("records", DaoMode.Unified, DaoContracts.Records));
        var delegated = new DaoTable("lazytuihub.plugin.tuihub.rss", "fetch_details");
        var privateTable = new DaoTable(delegated.Namespace, "private_details");
        var expired = DateTimeOffset.UtcNow.AddDays(-1);
        records.Put(delegated, "expired", true, expired);
        records.Put(delegated, "permanent", true);
        records.CreateTable(privateTable);
        records.Put(privateTable, "private", true, expired);
        var confirmation = new CleanupConfirmation();
        var model = new StorageRetentionViewModel(
            runtime,
            host.Services.GetRequiredService<ResourceAccess>(),
            operation => operation(TestContext.Current.CancellationToken),
            confirmation,
            new SilentToasts()
        );
        await model.InitializeAsync();

        await model.CleanCommand.ExecuteAsync(null);
        Assert.Equal(RetentionRuntime.CleanupNotice, confirmation.Message);
        Assert.True(confirmation.Destructive);
        Assert.Equal(2, records.Read<bool>(delegated, DateTimeOffset.UtcNow, includeExpired: true).Count);

        var target = Assert.Single(model.Targets);
        target.IsEnabled = false;
        await target.SaveCommand.ExecutionTask!;
        confirmation.Allow = true;
        await model.CleanCommand.ExecuteAsync(null);
        Assert.Equal("paused", Assert.Single(runtime.Retention.List()).State);
        Assert.Equal(2, records.Read<bool>(delegated, DateTimeOffset.UtcNow, includeExpired: true).Count);

        target = Assert.Single(model.Targets);
        target.IsEnabled = true;
        await target.SaveCommand.ExecutionTask!;
        await model.CleanCommand.ExecuteAsync(null);
        Assert.Null(model.ErrorMessage);
        Assert.Single(records.Read<bool>(delegated, DateTimeOffset.UtcNow, includeExpired: true));
        Assert.Single(records.Read<bool>(privateTable, DateTimeOffset.UtcNow, includeExpired: true));
        Assert.Equal(1, Assert.Single(runtime.Retention.List()).Saved.LastDeleted);
    }

    private sealed class CleanupConfirmation : IDesktopConfirmationService
    {
        public bool Allow { get; set; }
        public string? Message { get; private set; }
        public bool Destructive { get; private set; }

        public Task<bool> ConfirmAsync(
            string title,
            string message,
            string confirmText = "Continue",
            bool destructive = false,
            CancellationToken cancellationToken = default
        )
        {
            Message = message;
            Destructive = destructive;
            return Task.FromResult(Allow);
        }
    }

    private sealed class SilentToasts : IToastService
    {
        public void Show(
            string message,
            ToastSeverity severity = ToastSeverity.Info,
            TimeSpan? duration = null,
            string? actionText = null,
            ICommand? actionCommand = null
        ) { }
    }
}
