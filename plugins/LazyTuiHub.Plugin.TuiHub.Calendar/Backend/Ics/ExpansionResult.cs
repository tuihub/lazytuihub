namespace LazyTuiHub.Plugin.TuiHub.Calendar;

internal sealed record ExpansionResult(IReadOnlyList<ExpandedOccurrence> Occurrences, bool Truncated);
