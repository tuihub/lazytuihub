namespace LazyTuiHub.Plugin.TuiHub.Games;

internal sealed record GameDetails(
    GameEntry Entry,
    IReadOnlyList<GameMetadata> Sources,
    IReadOnlyList<GameSession> Sessions,
    IReadOnlyList<GameAvailability> Availability,
    IReadOnlyDictionary<string, string> Overrides
)
{
    public IReadOnlyList<GameField> Fields
    {
        get
        {
            List<GameField> fields = [];
            void Select(string name, Func<GameMetadata, string?> read)
            {
                if (Overrides.TryGetValue(name, out var personal))
                {
                    fields.Add(new(name, personal, "Personal"));
                    return;
                }
                foreach (var source in Sources)
                {
                    var value = read(source);
                    if (string.IsNullOrWhiteSpace(value))
                        continue;
                    fields.Add(new(name, value, source.Provider + ":" + source.ExternalId));
                    break;
                }
            }
            Select(GameField.Description, s => s.Description);
            Select(GameField.Cover, s => s.ImageUrl);
            Select(GameField.Released, s => s.ReleaseDate);
            Select(GameField.OtherTitle, s => s.AlternativeTitle ?? string.Join(", ", s.OtherTitles ?? []));
            Select(GameField.Developers, s => string.Join(", ", s.Developers ?? []));
            Select(GameField.Publishers, s => string.Join(", ", s.Publishers ?? []));
            return fields;
        }
    }
}
