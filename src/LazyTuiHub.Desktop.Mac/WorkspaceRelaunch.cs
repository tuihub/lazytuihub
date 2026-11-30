using System.Diagnostics;

namespace LazyTuiHub.Desktop.Mac;

internal static class WorkspaceRelaunch
{
    public static ProcessStartInfo Prepare(string mode, string value)
    {
        var start = new ProcessStartInfo(
            Environment.ProcessPath ?? throw new InvalidOperationException("The application executable is unavailable.")
        )
        {
            UseShellExecute = false,
        };
        if (mode is "restart")
        {
            foreach (var argument in Environment.GetCommandLineArgs().Skip(1))
                start.ArgumentList.Add(argument);
            return start;
        }
        start.ArgumentList.Add("--desktop");
        switch (mode)
        {
            case "remote"
                when Uri.TryCreate(value, UriKind.Absolute, out var uri)
                    && uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.Ordinal)
                    && uri.UserInfo.Length == 0:
                start.ArgumentList.Add("--endpoint");
                start.ArgumentList.Add(uri.AbsoluteUri);
                break;
            case "local" when Path.IsPathFullyQualified(value):
                start.Environment.Remove("endpoint");
                start.ArgumentList.Add("--database");
                start.ArgumentList.Add(value);
                break;
            default:
                throw new ArgumentException(
                    "Choose a database file or enter an HTTPS workspace address.",
                    nameof(value)
                );
        }
        foreach (var key in new[] { "Access:Session", "Access:Account" })
        {
            start.ArgumentList.Add("--" + key);
            start.ArgumentList.Add("");
        }
        return start;
    }
}
