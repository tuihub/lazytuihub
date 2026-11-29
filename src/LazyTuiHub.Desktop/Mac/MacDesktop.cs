using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Hosting;

namespace LazyTuiHub.Desktop.Mac;

public static partial class MacDesktop
{
    public const string Executable = "LazyTuiHub.Mac";

    // Re-enter through a Mach-O linked with the project's SDK. AppKit reads the main executable's SDK.
    public static void SelectAppHost(string[] args)
    {
        if (string.Equals(Path.GetFileName(Environment.ProcessPath), Executable, StringComparison.Ordinal))
            return;
        var file = Path.Combine(AppContext.BaseDirectory, Executable);
        var values = new[] { file }.Concat(args).Select(Marshal.StringToCoTaskMemUTF8).Append(nint.Zero).ToArray();
        try
        {
            _ = Exec(file, values);
            throw new Win32Exception(Marshal.GetLastPInvokeError(), $"Could not launch {file}.");
        }
        finally
        {
            foreach (var pointer in values)
                Marshal.FreeCoTaskMem(pointer);
        }
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    [LibraryImport(
        "/usr/lib/libSystem.B.dylib",
        EntryPoint = "execv",
        SetLastError = true,
        StringMarshalling = StringMarshalling.Utf8
    )]
    private static partial int Exec(string path, [In] nint[] argv);

    public static int Run(Func<IHost> createHost)
    {
        using var host = createHost();
        host.StartAsync().GetAwaiter().GetResult();
        new NativeWorkspace(host.Services).RunWindow(() =>
        {
            try
            {
                host.StopAsync(CancellationToken.None).GetAwaiter().GetResult();
            }
            finally
            {
                host.Dispose();
            }
        });
        return 0;
    }
}
