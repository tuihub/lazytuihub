using LazyTuiHub.Framework;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace LazyTuiHub.Web.Endpoints;

internal static class FilesystemEndpoints
{
    private const string GamesPluginId = "lazytuihub.plugin.tuihub.games";

    public static void Map(WebApplication app) => app.MapGet("/api/web/fs", Browse);

    private static IResult Browse(string? path, ResourceAccess access) =>
        WebApiHelpers.Run(() =>
        {
            var permitted =
                access.Allows(ResourceUri.SystemControl("operations"), AccessMode.Write)
                || access.Allows(
                    ResourceUri.InAccount(GamesPluginId, access.Account, "connections"),
                    AccessMode.Read | AccessMode.Write
                );
            if (!permitted)
                throw new AccessDeniedException();

            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var homePath = !string.IsNullOrWhiteSpace(home) && Directory.Exists(home) ? Path.GetFullPath(home) : null;

            if (string.IsNullOrWhiteSpace(path))
                return WebApiHelpers.Json(
                    new
                    {
                        path = (string?)null,
                        parent = (string?)null,
                        home = homePath,
                        entries = RootEntries(homePath),
                    }
                );

            var fullPath = Path.GetFullPath(path);
            if (!Directory.Exists(fullPath))
                throw new KeyNotFoundException($"Directory not found: {fullPath}");

            var parent = Directory.GetParent(fullPath)?.FullName;
            var entries = ReadSubdirectories(fullPath);
            return WebApiHelpers.Json(
                new
                {
                    path = fullPath,
                    parent,
                    home = homePath,
                    entries,
                }
            );
        });

    private static FsEntry[] RootEntries(string? homePath)
    {
        if (OperatingSystem.IsWindows())
        {
            return DriveInfo
                .GetDrives()
                .Where(IsReadyDrive)
                .Select(drive => new FsEntry(drive.Name, drive.RootDirectory.FullName))
                .OrderBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }
        var roots = new List<FsEntry>();
        if (homePath is not null)
            roots.Add(new("Home", homePath));
        roots.Add(new("/", "/"));
        if (OperatingSystem.IsMacOS() && Directory.Exists("/Volumes"))
            roots.Add(new("Volumes", "/Volumes"));
        return roots.ToArray();
    }

    private static bool IsReadyDrive(DriveInfo drive)
    {
        try
        {
            return drive.IsReady;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static FsEntry[] ReadSubdirectories(string fullPath)
    {
        var options = new EnumerationOptions
        {
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System,
        };
        var entries = new List<FsEntry>();
        foreach (var dir in new DirectoryInfo(fullPath).EnumerateDirectories("*", options))
        {
            try
            {
                if (dir.LinkTarget is not null)
                    continue;
                entries.Add(new(dir.Name, dir.FullName));
            }
            catch (IOException)
            {
                // Skip unreadable directory entries.
            }
            catch (UnauthorizedAccessException)
            {
                // Skip inaccessible directory entries.
            }
        }
        entries.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name));
        return entries.ToArray();
    }

    private sealed record FsEntry(string Name, string Path);
}
