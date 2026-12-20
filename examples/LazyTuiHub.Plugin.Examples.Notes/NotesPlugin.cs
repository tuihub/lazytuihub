using LazyTuiHub.Sdk;
using LazyTuiHub.Sdk.Sqlite;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.Examples.Notes;

internal sealed class NotesPlugin : IApplicationPlugin
{
    public void Configure(PluginRegistration registration)
    {
        var db = registration.AddSqliteDatabase([NoteStore.InitialMigration()]);
        var notesNode = registration.SpaceNode.Child("notes");

        registration.Services.AddSingleton(new NoteStore(db, notesNode));
        registration.Pages.Add(new DeclaredPage(Id: "notes", Title: "Notes", Icon: "book"));
        registration.AddCapabilities<NoteCommands>("notes");
        registration.MapEndpoints = MapEndpoints;
    }

    private static void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/notes", (NoteStore store) => Results.Ok(store.List()));

        endpoints.MapGet("/notes/{id}", (string id, NoteStore store) =>
            store.Get(id) is { } note ? Results.Ok(note) : Results.NotFound()
        );

        endpoints.MapPost("/notes", (CreateNoteRequest request, NoteStore store) =>
            string.IsNullOrWhiteSpace(request.Title)
                ? Results.BadRequest(new { error = "Title is required." })
                : Results.Ok(store.Add(request.Title.Trim(), request.Body ?? string.Empty))
        );

        endpoints.MapDelete("/notes/{id}", (string id, NoteStore store) =>
            store.Delete(id) ? Results.NoContent() : Results.NotFound()
        );
    }
}
