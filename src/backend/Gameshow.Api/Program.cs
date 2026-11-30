using System.Text.Json.Serialization;
using Gameshow.Api;
using Gameshow.Core;
using Gameshow.Games.FamilyFeud;
using Gameshow.Games.Jeopardy;
using Gameshow.Games.Trivia;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Services.AddSignalR().AddJsonProtocol(options =>
    options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddSingleton(new GameshowSession(
    [new Team("online", "Team Online", "#4d9de0"), new Team("local", "Team Local", "#e66b68")],
    new GameRegistry([])));
builder.Services.AddSingleton(sp => new FamilyFeudGame(Path.Combine(AppContext.BaseDirectory, "content", "rehearsal.json"), sp.GetRequiredService<GameshowSession>().Snapshot.Teams.Select(t => t.Id)));
builder.Services.AddSingleton(sp => new JeopardyGame(Path.Combine(AppContext.BaseDirectory, "content", "jeopardy.json"), sp.GetRequiredService<GameshowSession>().Snapshot.Teams.Select(t => t.Id)));
builder.Services.AddSingleton(sp => new TriviaGame(Path.Combine(AppContext.BaseDirectory, "content", "trivia.json"), sp.GetRequiredService<GameshowSession>().Snapshot.Teams.Select(t => t.Id)));
builder.Services.AddSingleton<SessionCoordinator>();
var app = builder.Build();
// Restore before accepting connections, and fail clearly if the save is incompatible.
_ = app.Services.GetRequiredService<SessionCoordinator>();

app.UseDefaultFiles();
app.UseStaticFiles();
app.MapHub<HostHub>("/hubs/host");
app.MapHub<ContestantHub>("/hubs/contestant");
app.MapFallbackToFile("index.html");
app.Run();

public partial class Program { }
