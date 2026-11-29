using System.Data.Common;
using System.Text.Json;

namespace LazyTuiHub.Plugin.TuiHub.Games;

internal sealed partial class GameLibrary
{
    private static string PhysicalKey(string path) =>
        Environment.MachineName + "/" + (OperatingSystem.IsWindows() ? path.ToUpperInvariant() : path);

    private void SaveInstallation(DbConnection db, DbTransaction tx, string origin, PlatformGame game)
    {
        using var cmd = Command(
            db,
            tx,
            $"""
            INSERT INTO {installations}(account,origin,evidence,physical,detail) VALUES ($account,$origin,$evidence,$physical,$detail)
            ON CONFLICT(account,origin,evidence) DO UPDATE SET physical=excluded.physical, detail=excluded.detail
            """,
            (OriginId, origin),
            (EvidenceId, game.Path),
            ("$physical", PhysicalKey(game.Path!)),
            ("$detail", game.Installation is null ? null : JsonSerializer.Serialize(game.Installation))
        );
        cmd.ExecuteNonQuery();
    }
}
