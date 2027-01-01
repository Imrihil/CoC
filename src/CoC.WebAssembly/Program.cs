using System.Globalization;
using CoC;
using CoC.Components;
using CoC.Game;
using CoC.Online;
using CoC.WebAssembly;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.JSInterop;

// the games are files here as in the server app, only in memory; BrowserFiles keeps them in the browser
const string Decks = "/app/Decks";
const string Saves = "/app/saves";

// numbers written the same way whatever the language of the browser: a decimal comma would break the drawing of the map
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<Routes>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddSingleton(services => new BrowserFiles(
    services.GetRequiredService<IJSRuntime>(), Saves, services.GetRequiredService<ILogger<BrowserFiles>>()));
builder.Services.AddSingleton(services => new CardStore(Decks, Saves + "/cards",
    services.GetRequiredService<ILogger<CardStore>>(), services.GetRequiredService<BrowserFiles>().Touched));
builder.Services.AddSingleton(services => new GameStore(Saves + "/game.json",
    services.GetRequiredService<ILogger<GameStore>>(), name => services.GetRequiredService<CardStore>().For(name),
    services.GetRequiredService<BrowserFiles>().Touched));

// a game shared with somebody on another device, through a file of Google Drive: only here, where the page has no server
builder.Services.AddSingleton<BrowserDrive>();
builder.Services.AddSingleton<IDrivePage>(services => services.GetRequiredService<BrowserDrive>());
builder.Services.AddSingleton<DriveToken>();
builder.Services.AddSingleton<IGameDrive>(services => new DriveRest(
    new HttpClient(new NoCache()), () => services.GetRequiredService<DriveToken>().Value,
    () => services.GetRequiredService<BrowserDrive>().FakeRoot));
builder.Services.AddSingleton(services => new OnlineSession(
    services.GetRequiredService<GameStore>(), services.GetRequiredService<CardStore>(),
    services.GetRequiredService<IGameDrive>(), services.GetRequiredService<IDrivePage>(),
    services.GetRequiredService<DriveToken>()));

var host = builder.Build();
// the choice of language.js, before anything is drawn
Lang.Default = Lang.Parse(await host.Services.GetRequiredService<IJSRuntime>().InvokeAsync<string>("cocLanguage.get"));
UnpackDecks();

var files = host.Services.GetRequiredService<BrowserFiles>();
var games = host.Services.GetRequiredService<GameStore>();
var cards = host.Services.GetRequiredService<CardStore>();
files.Failed += games.Lost;
files.ChangedElsewhere += () =>
{
    games.Reread();
    cards.Reread();
};
await files.RestoreAsync();

await host.RunAsync();

static void UnpackDecks()
{
    const string Prefix = "Decks/";
    Directory.CreateDirectory(Decks);
    var app = typeof(Program).Assembly;
    foreach (var resource in app.GetManifestResourceNames().Where(name => name.StartsWith(Prefix)))
    {
        using var from = app.GetManifestResourceStream(resource)!;
        using var to = File.Create(Path.Combine(Decks, resource[Prefix.Length..]));
        from.CopyTo(to);
    }
}
