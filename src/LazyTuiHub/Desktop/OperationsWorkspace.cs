using System.Globalization;
using LazyTuiHub.Client;
using LazyTuiHub.Interaction;
using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Desktop;

internal sealed class OperationsWorkspace(CapabilityCatalog catalog, string? group, ClientSession? account = null)
    : IWorkspacePage
{
    private IEnumerable<Capability> Actions =>
        catalog
            .Groups.Where(g => g.Available && (group is null || string.Equals(group, g.Name, StringComparison.Ordinal)))
            .SelectMany(g => g.Actions);

    public Task<UiPageContent> LoadAsync(UiQuery query, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        return Task.FromResult(
            new UiPageContent(
                Actions
                    .Select(action => new UiItem(
                        Key(action),
                        AccountCommand(action) ?? action.ToString(),
                        action.Description
                    ))
                    .ToArray(),
                "No available operations.",
                account is null
                    ? []
                    : Actions
                        .Where(a =>
                            a.Name.Equals(
                                account.Token is null || account.Connection is "signin" ? "login" : "logout",
                                StringComparison.Ordinal
                            )
                        )
                        .Select(a => Command(a, Key(a)))
                        .ToArray()
            )
        );
    }

    public Task<UiDetail> InspectAsync(string item, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var action = Find(item);
        var accountCommand = AccountCommand(action);
        return Task.FromResult(
            new UiDetail(accountCommand ?? action.ToString(), action.Description, [Command(action, "run")])
        );
    }

    private static UiAction Command(Capability action, string id) =>
        new(
            id,
            AccountCommand(action) ?? Label(action.Name),
            action
                .Parameters.Where(p => p.IsInput)
                .Select(p => new UiField(p.Name, Label(p.Name) + (p.Optional ? " (optional)" : ""), p.IsSecret))
                .ToArray(),
            DataLossNotice: action.DataLossNotice
        );

    public async Task<string> InvokeAsync(
        string action,
        string item,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken token
    )
    {
        var operation = Find(item.Length == 0 ? action : item);
        List<string> lines = [];
        var result = await operation.InvokeAsync(
            key => fields.TryGetValue(key, out var s) && s.Length > 0 ? s : null,
            key => fields[key],
            new(value => lines.Add(OperationFormatting.Json(value)), lines.Add),
            token
        );
        if (result is UnsuccessfulResult failed)
            throw new InvalidOperationException(OperationFormatting.Json(failed.Detail));
        if (result is IssuedSession session)
            lines.Add($"Signed in to {session.Account}.");
        else if (result is not null)
            lines.Add(OperationFormatting.Json(result));
        return lines.Count == 0 ? "Completed." : string.Join(Environment.NewLine, lines);
    }

    private Capability Find(string item) => Actions.First(a => string.Equals(Key(a), item, StringComparison.Ordinal));

    private static string Key(Capability c) => c.Group.Name + "/" + c.Name;

    private static string Label(string name) =>
        CultureInfo.InvariantCulture.TextInfo.ToTitleCase(name.Replace('-', ' '));

    private static string? AccountCommand(Capability action) =>
        (action.Group.Name, action.Name) switch
        {
            ("access", "login") => "Sign In",
            ("access", "logout") => "Sign Out",
            _ => null,
        };
}
