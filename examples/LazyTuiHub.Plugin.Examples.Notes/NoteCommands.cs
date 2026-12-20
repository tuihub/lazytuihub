using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugin.Examples.Notes;

internal sealed class NoteCommands(NoteStore store)
{
    [Capability("List notes")]
    public IReadOnlyList<Note> List() => store.List();

    [Capability("Add a note")]
    public Note Add(string title, string body = "") => store.Add(title, body);

    [Capability("Delete a note")]
    public object Delete(string id) => new { deleted = store.Delete(id) };
}
