using System.Text.Json.Serialization;
using Gameshow.Api;
using Gameshow.Core;
using Gameshow.Games.FamilyFeud;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Services.AddSignalR().AddJsonProtocol(options =>
    options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddSingleton(new GameshowSession(
    [new Team("online", "Team Online", "#4d9de0"), new Team("local", "Team Local", "#e66b68")],
    new GameRegistry([])));
builder.Services.AddSingleton(sp => new FamilyFeudGame(Path.Combine(AppContext.BaseDirectory, "content", "rehearsal.json"), sp.GetRequiredService<GameshowSession>().Snapshot.Teams.Select(t => t.Id)));
builder.Services.AddSingleton<SessionCoordinator>();
var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();
app.MapHub<HostHub>("/hubs/host");
app.MapHub<ContestantHub>("/hubs/contestant");
app.MapFallbackToFile("index.html");
app.Run();

public partial class Program { }
