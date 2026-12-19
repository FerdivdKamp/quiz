using System.Security.Cryptography;
using System.Text.Json;
using Gameshow.Core;
using Gameshow.Games.FamilyFeud;
using Gameshow.Games.Jeopardy;
using Gameshow.Games.Trivia;
using Microsoft.AspNetCore.SignalR;

namespace Gameshow.Api;

// Separate DTOs prevent future host-only fields from leaking into the public projection.
public sealed record PublicSession(Guid SessionId, PresentationStage Stage, IReadOnlyList<Team> Teams, string ActiveFormatId, int? ActiveRound, PublicFeud Feud, PublicJeopardy Jeopardy, PublicTrivia Trivia);
public sealed record HostSession(PublicSession Session, bool CanUndo, HostFeud Feud, HostJeopardy Jeopardy, HostTrivia Trivia);

public sealed record RecordedAction(string Name, string? Value = null, int Number = 0, int Extra = 0, int Extra2 = 0);
public sealed record ActionLog(int Version, string ContentHash, List<RecordedAction> Actions, string? JeopardyHash = null, string? TriviaHash = null);

public sealed class SessionCoordinator
{
    private readonly GameshowSession session;
    private readonly FamilyFeudGame game;
    private readonly JeopardyGame jeopardy;
    private readonly TriviaGame trivia;
    private string activeFormat = "family-feud";
    private readonly IHubContext<HostHub> hosts;
    private readonly IHubContext<ContestantHub> contestants;
    private readonly string savePath;
    private readonly string contentHash;
    private readonly string jeopardyHash;
    private readonly string triviaHash;
    private readonly List<RecordedAction> actions = [];
    private bool recoveryRequired;

    public SessionCoordinator(GameshowSession session, FamilyFeudGame game, JeopardyGame jeopardy, TriviaGame trivia, IHubContext<HostHub> hosts, IHubContext<ContestantHub> contestants, IConfiguration config)
    {
        this.session = session; this.game = game; this.jeopardy = jeopardy; this.trivia = trivia; this.hosts = hosts; this.contestants = contestants;
        savePath = Path.GetFullPath(config["Gameshow:SavePath"] ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ChristmasGameshow", "session.json"));
        contentHash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "content", "rehearsal.json"))));
        jeopardyHash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "content", "jeopardy.json"))));
        triviaHash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "content", "trivia.json"))));
        if (!File.Exists(savePath)) return;
        try
        {
            var log = JsonSerializer.Deserialize<ActionLog>(File.ReadAllText(savePath)) ?? throw new InvalidDataException("Empty session log.");
            if (log.Version != 1 || log.ContentHash != contentHash || log.Actions is null || (log.JeopardyHash is not null && log.JeopardyHash != jeopardyHash) || (log.TriviaHash is not null && log.TriviaHash != triviaHash))
            { recoveryRequired = true; return; }
            foreach (var action in log.Actions) { Apply(action); actions.Add(action); }
        }
        catch (Exception ex) when (ex is JsonException or IOException or InvalidOperationException or ArgumentException or KeyNotFoundException or OverflowException)
        { throw new InvalidDataException($"Cannot restore session from '{savePath}': {ex.Message}", ex); }
    }

    private void Save(IReadOnlyCollection<RecordedAction> recorded)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(savePath)!);
        var temp = savePath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(new ActionLog(1, contentHash, [.. recorded], jeopardyHash, triviaHash)));
        File.Move(temp, savePath, true);
    }

    private void Apply(RecordedAction action)
    {
        var before = session.Snapshot; var gameBefore = game.State; var jeopardyBefore = jeopardy.State; var triviaBefore = trivia.State; var formatBefore = activeFormat;
        switch (action.Name)
        {
            case "SetStage": session.SetStage((PresentationStage)action.Number); break;
            case "AdjustScore": session.AdjustScore(action.Value!, action.Number); break;
            case "RevealQuestion": game.RevealQuestion(); break;
            case "SelectTeam": game.SelectTeam(action.Value!); break;
            case "RevealAnswer": game.Reveal(action.Value!); break;
            case "Strike": game.Strike(); break;
            case "RemoveStrike": game.RemoveStrike(); break;
            case "StealSuccess": game.Steal(action.Value!); break;
            case "StealFailure": game.Steal(null); break;
            case "RevealRemaining": game.RevealRemaining(); break;
            case "OverrideWinner": game.OverrideWinner(action.Value!); break;
            case "AwardRound": game.Award(session); break;
            case "NextRound": game.Next(); break;
            case "SelectRound": game.SelectRound(action.Number); break;
            case "SelectFormat":
                if (action.Value is not ("family-feud" or "jeopardy" or "trivia")) throw new ArgumentException("Unknown quiz.");
                activeFormat = action.Value; break;
            case "JeopardySelect": jeopardy.Select(action.Value!); break;
            case "JeopardyReveal": jeopardy.RevealAnswer(); break;
            case "JeopardyCorrect": jeopardy.Score(session, action.Value!, true); break;
            case "JeopardyIncorrect": jeopardy.Score(session, action.Value!, false); break;
            case "JeopardyClose": jeopardy.Close(); break;
            case "TriviaConfigure": trivia.Configure(action.Number, action.Extra, action.Extra2, action.Value!); break;
            case "TriviaRoll": trivia.Roll(action.Value!); break;
            case "TriviaCorrect": trivia.Answer(true); break;
            case "TriviaIncorrect": trivia.Answer(false); break;
            case "TriviaAward": trivia.Award(session); break;
            case "TriviaReset": trivia.Reset(); break;
            default: throw new InvalidDataException($"Unknown saved action '{action.Name}'.");
        }
        var changed = !ReferenceEquals(before, session.Snapshot);
        if (changed || !ReferenceEquals(gameBefore, game.State) || !ReferenceEquals(jeopardyBefore, jeopardy.State) || !ReferenceEquals(triviaBefore, trivia.State) || formatBefore != activeFormat) history.Push((gameBefore, jeopardyBefore, triviaBefore, formatBefore, changed));
        else throw new InvalidOperationException("Action did not change the session.");
    }

    private void UndoLast()
    {
        if (!history.TryPop(out var previous)) throw new InvalidOperationException("There is no action to undo.");
        if (previous.sessionChanged) session.Undo();
        game.Restore(previous.game);
        jeopardy.Restore(previous.jeopardy);
        trivia.Restore(previous.trivia);
        activeFormat = previous.format;
    }
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly Stack<(FeudState game, JeopardyState jeopardy, TriviaState trivia, string format, bool sessionChanged)> history = new();

    private PublicSession PublicSnapshot()
    {
        var s = session.Snapshot;
        return new(s.SessionId, s.Stage, s.Teams, activeFormat, s.ActiveRound, game.Public(), jeopardy.Public(), trivia.Public());
    }
    private HostSession HostSnapshot() => new(PublicSnapshot(), history.Count > 0, game.Host(), jeopardy.Host(), trivia.Host());

    // Subscribe and send the snapshot under the same gate as commands, so no update is missed or reordered.
    public async Task ConnectHost(string id)
    {
        await gate.WaitAsync();
        try { await hosts.Groups.AddToGroupAsync(id, "hosts"); if (recoveryRequired) await hosts.Clients.Client(id).SendAsync("RecoveryRequired"); else await hosts.Clients.Client(id).SendAsync("Snapshot", HostSnapshot()); }
        finally { gate.Release(); }
    }
    public async Task ConnectContestant(string id)
    {
        await gate.WaitAsync();
        try { await contestants.Groups.AddToGroupAsync(id, "contestants"); if (recoveryRequired) await contestants.Clients.Client(id).SendAsync("SessionUnavailable"); else await contestants.Clients.Client(id).SendAsync("Snapshot", PublicSnapshot()); }
        finally { gate.Release(); }
    }
    public async Task StartNewSession()
    {
        await gate.WaitAsync();
        try
        {
            if (!recoveryRequired) throw new HubException("There is no incompatible session to replace.");
            var archive = savePath + ".incompatible-" + Guid.NewGuid().ToString("N");
            try
            {
                File.Move(savePath, archive);
                try { Save([]); }
                catch { File.Move(archive, savePath); throw; }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            { throw new HubException("Could not start a new session: " + ex.Message); }
            recoveryRequired = false;
            await Task.WhenAll(hosts.Clients.Group("hosts").SendAsync("Snapshot", HostSnapshot()), contestants.Clients.Group("contestants").SendAsync("Snapshot", PublicSnapshot()));
        }
        finally { gate.Release(); }
    }
    public async Task Execute(RecordedAction? action)
    {
        await gate.WaitAsync();
        try
        {
            try
            {
                if (recoveryRequired) throw new InvalidOperationException("Start a new session before using game controls.");
                if (action is null)
                {
                    if (actions.Count == 0) throw new InvalidOperationException("There is no action to undo.");
                    Save(actions.Take(actions.Count - 1).ToArray());
                    UndoLast(); actions.RemoveAt(actions.Count - 1);
                }
                else
                {
                    if (action.Name == "TriviaRoll") action = action with { Value = trivia.RandomColor() };
                    Apply(action);
                    try { Save([.. actions, action]); }
                    catch { UndoLast(); throw; }
                    actions.Add(action);
                }
            }
            catch (Exception ex) when (ex is ArgumentException or KeyNotFoundException or InvalidOperationException or OverflowException or IOException or UnauthorizedAccessException)
            { throw new HubException("The action could not be applied: " + ex.Message); }
            await Task.WhenAll(
                hosts.Clients.Group("hosts").SendAsync("Snapshot", HostSnapshot()),
                contestants.Clients.Group("contestants").SendAsync("Snapshot", PublicSnapshot()));
            if (action is not null && action.Name is "RevealQuestion" or "RevealAnswer" or "Strike" or "StealSuccess" or "StealFailure" or "AwardRound" or "NextRound")
                await Task.WhenAll(hosts.Clients.Group("hosts").SendAsync("Presentation", action.Name), contestants.Clients.Group("contestants").SendAsync("Presentation", action.Name));
            else if (action is not null && JeopardyGame.PresentationCue(action.Name) is { } cue)
                await Task.WhenAll(hosts.Clients.Group("hosts").SendAsync("Presentation", cue), contestants.Clients.Group("contestants").SendAsync("Presentation", cue));
            else if (action is not null && TriviaGame.PresentationCue(action.Name) is { } triviaCue)
                await Task.WhenAll(hosts.Clients.Group("hosts").SendAsync("Presentation", triviaCue), contestants.Clients.Group("contestants").SendAsync("Presentation", triviaCue));
        }
        finally { gate.Release(); }
    }
}

public sealed class HostHub(SessionCoordinator coordinator) : Hub
{
    public override async Task OnConnectedAsync() { await coordinator.ConnectHost(Context.ConnectionId); await base.OnConnectedAsync(); }
    public Task StartNewSession() => coordinator.StartNewSession();
    public Task SetStage(PresentationStage stage) => coordinator.Execute(new("SetStage", Number: (int)stage));
    public Task AdjustScore(string teamId, int delta) => coordinator.Execute(new("AdjustScore", teamId, delta));
    public Task RevealQuestion() => coordinator.Execute(new("RevealQuestion"));
    public Task SelectTeam(string team) => coordinator.Execute(new("SelectTeam", team));
    public Task RevealAnswer(string id) => coordinator.Execute(new("RevealAnswer", id));
    public Task Strike() => coordinator.Execute(new("Strike"));
    public Task RemoveStrike() => coordinator.Execute(new("RemoveStrike"));
    public Task StealSuccess(string id) => coordinator.Execute(new("StealSuccess", id));
    public Task StealFailure() => coordinator.Execute(new("StealFailure"));
    public Task RevealRemaining() => coordinator.Execute(new("RevealRemaining"));
    public Task OverrideWinner(string team) => coordinator.Execute(new("OverrideWinner", team));
    public Task AwardRound() => coordinator.Execute(new("AwardRound"));
    public Task NextRound() => coordinator.Execute(new("NextRound"));
    public Task SelectRound(int round) => coordinator.Execute(new("SelectRound", Number: round));
    public Task SelectFormat(string format) => coordinator.Execute(new("SelectFormat", format));
    public Task JeopardySelect(string id) => coordinator.Execute(new("JeopardySelect", id));
    public Task JeopardyReveal() => coordinator.Execute(new("JeopardyReveal"));
    public Task JeopardyCorrect(string team) => coordinator.Execute(new("JeopardyCorrect", team));
    public Task JeopardyIncorrect(string team) => coordinator.Execute(new("JeopardyIncorrect", team));
    public Task JeopardyClose() => coordinator.Execute(new("JeopardyClose"));
    public Task TriviaConfigure(int limit, int lead, int catchup, string team) => coordinator.Execute(new("TriviaConfigure", team, limit, lead, catchup));
    public Task TriviaRoll() => coordinator.Execute(new("TriviaRoll"));
    public Task TriviaCorrect() => coordinator.Execute(new("TriviaCorrect"));
    public Task TriviaIncorrect() => coordinator.Execute(new("TriviaIncorrect"));
    public Task TriviaAward() => coordinator.Execute(new("TriviaAward"));
    public Task TriviaReset() => coordinator.Execute(new("TriviaReset"));
    public Task Undo() => coordinator.Execute(null);
}

public sealed class ContestantHub(SessionCoordinator coordinator) : Hub
{
    public override async Task OnConnectedAsync() { await coordinator.ConnectContestant(Context.ConnectionId); await base.OnConnectedAsync(); }
}
