// A stand-in for Google Drive, for trying the screens of a game shared over a Drive on one's own machine; it keeps the
// files in memory and lets everyone in. Run it from the repository:
//
//     dotnet run tools/FakeDrive.cs -- --urls http://localhost:5310
//
// and in the console of the game's page (on localhost or 127.0.0.1 only; the two are separate "devices"):
//
//     localStorage.setItem('coc.drive.fake', 'http://localhost:5310')
//
// Any keys that look like keys will then do. To see what a failure looks like, open /break?status=401 (or 403, 404,
// 500) of the stand-in, and /break?status=0 to mend it.

#:sdk Microsoft.NET.Sdk.Web
#:property PublishAot=false

using System.Collections.Concurrent;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Net.Http.Headers;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddCors();
var app = builder.Build();
app.UseCors(policy => policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());

var files = new ConcurrentDictionary<string, (string Content, int Revision)>();
var made = 0;
var broken = 0;

IResult Json(string json) => Results.Text(json, "application/json");
IResult Stamp(string id, int revision) => Json($$"""{"id":"{{id}}","headRevisionId":"r{{revision}}"}""");
async Task<string> Body(Stream body) => await new StreamReader(body).ReadToEndAsync();

app.Use(async (context, next) =>
{
    if (broken != 0 && !context.Request.Path.StartsWithSegments("/break"))
    {
        context.Response.StatusCode = broken;
        return;
    }

    await next();
});

app.MapGet("/break", (int status) => $"broken: {broken = status}");

app.MapGet("/drive/v3/files/{id}", (string id, string? alt) =>
    !files.TryGetValue(id, out var file) ? Results.NotFound()
    : alt == "media" ? Json(file.Content)
    : Stamp(id, file.Revision));

app.MapPost("/upload/drive/v3/files", async (HttpRequest request) =>
{
    var boundary = HeaderUtilities.RemoveQuotes(MediaTypeHeaderValue.Parse(request.ContentType).Boundary).Value!;
    var reader = new MultipartReader(boundary, request.Body);
    // what is said of the file, and then what is in it
    await reader.ReadNextSectionAsync();
    var content = await Body((await reader.ReadNextSectionAsync())!.Body);
    var id = $"fake-file-{Interlocked.Increment(ref made):D6}";
    files[id] = (content, 1);
    return Stamp(id, 1);
});

app.MapPatch("/upload/drive/v3/files/{id}", async (string id, HttpRequest request) =>
{
    if (!files.TryGetValue(id, out var file))
    {
        return Results.NotFound();
    }

    files[id] = (await Body(request.Body), file.Revision + 1);
    return Stamp(id, file.Revision + 1);
});

app.MapPost("/drive/v3/files/{id}/permissions", (string id) =>
    files.ContainsKey(id) ? Json("{}") : Results.NotFound());

app.Run();
