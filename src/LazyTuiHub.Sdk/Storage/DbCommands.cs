using System.Data.Common;
using System.Globalization;

namespace LazyTuiHub.Sdk;

public static class DbCommands
{
    public static void AddValue(this DbCommand command, string name, object? value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value ?? DBNull.Value;
        command.Parameters.Add(parameter);
    }

    public static void AddValues(this DbCommand command, params (string Name, object? Value)[] values)
    {
        foreach (var (name, value) in values)
            command.AddValue(name, value);
    }

    public static string? ReadStringOrNull(this DbDataReader reader, string column)
    {
        var ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
    }

    public static long? ReadInt64OrNull(this DbDataReader reader, string column)
    {
        var ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : reader.GetInt64(ordinal);
    }

    public static DateTimeOffset ReadUtc(this DbDataReader reader, string column) =>
        DateTimeOffset
            .Parse(
                reader.GetString(reader.GetOrdinal(column)),
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind
            )
            .ToUniversalTime();

    public static DateTimeOffset? ReadUtcOrNull(this DbDataReader reader, string column) =>
        reader.ReadStringOrNull(column) is { } text
            ? DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind).ToUniversalTime()
            : null;
}
