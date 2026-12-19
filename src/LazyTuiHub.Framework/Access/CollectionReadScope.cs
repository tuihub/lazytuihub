namespace LazyTuiHub.Framework;

public sealed record CollectionReadScope(string[]? IncludedIds, string[]? ExcludedIds)
{
    public static CollectionReadScope Unrestricted { get; } = new(null, null);
    public static CollectionReadScope Empty { get; } = new([], null);

    public bool IsUnrestricted => IncludedIds is null && ExcludedIds is null;
    public bool IsEmpty => IncludedIds is { Length: 0 };

    public bool AllowsChild(string id)
    {
        if (IncludedIds is not null)
            return Array.BinarySearch(IncludedIds, id, StringComparer.Ordinal) >= 0;
        if (ExcludedIds is not null)
            return Array.BinarySearch(ExcludedIds, id, StringComparer.Ordinal) < 0;
        return true;
    }
}
