namespace LazyTuiHub.Interaction;

public sealed class ClientSession(string? initialToken)
{
    private string? token = string.IsNullOrEmpty(initialToken) ? null : initialToken;
    public string? Token => Volatile.Read(ref token);
    public event EventHandler? Changed;

    public void SignIn(string issued)
    {
        var previous = Interlocked.Exchange(ref token, issued);
        if (!string.Equals(previous, issued, StringComparison.Ordinal))
            Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SignOut()
    {
        if (Interlocked.Exchange(ref token, null) is not null)
            Changed?.Invoke(this, EventArgs.Empty);
    }
}
