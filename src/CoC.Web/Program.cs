using CoC.Components;
using CoC.Game;
using CoC.Web.Components;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Games are kept in files, so a reload or a restart does not lose them. The setting "SavePath" gives the file of
// the first one; the others stand next to it.
var savePath = builder.Configuration["SavePath"]
    ?? Path.Combine(builder.Environment.ContentRootPath, "saves", "game.json");
builder.Services.AddSingleton(services => new GameStore(savePath, services.GetRequiredService<ILogger<GameStore>>(),
    name => services.GetRequiredService<CardStore>().For(name)));
// the decks are part of the project; the cards drawn stand in a folder of their own next to the games
builder.Services.AddSingleton(services => new CardStore(
    Path.Combine(builder.Environment.ContentRootPath, "Decks"),
    Path.Combine(Path.GetDirectoryName(Path.GetFullPath(savePath))!, "cards"),
    services.GetRequiredService<ILogger<CardStore>>()));

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddAdditionalAssemblies(typeof(Routes).Assembly);

app.Run();
