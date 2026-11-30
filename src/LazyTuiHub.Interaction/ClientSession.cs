namespace LazyTuiHub.Interaction;

public sealed class ClientSession(string? initialToken, string? initialAccount = null)
{
    private string? token = string.IsNullOrEmpty(initialToken) ? null : initialToken;
    private string connection = "connected";
    public string? Token => Volatile.Read(ref token);
    public string? Account { get; private set; } = initialAccount;
    public string Connection => Volatile.Read(ref connection);
    public event EventHandler? Changed;
    public event EventHandler? ConnectionChanged;

    public void ReportConnection(string state)
    {
        if (!string.Equals(Interlocked.Exchange(ref connection, state), state, StringComparison.Ordinal))
            ConnectionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SignIn(string issued, string? account = null)
    {
        Account = account;
        var previous = Interlocked.Exchange(ref token, issued);
        ReportConnection("connected");
        if (!string.Equals(previous, issued, StringComparison.Ordinal))
            Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SignOut()
    {
        Account = null;
        if (Interlocked.Exchange(ref token, null) is not null)
            Changed?.Invoke(this, EventArgs.Empty);
    }
}
