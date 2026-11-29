using Gameshow.Core;
using Gameshow.Games.FamilyFeud;
using Microsoft.AspNetCore.SignalR;

namespace Gameshow.Api;

// Separate DTOs prevent future host-only fields from leaking into the public projection.
public sealed record PublicSession(Guid SessionId, PresentationStage Stage, IReadOnlyList<Team> Teams, string? ActiveFormatId, int? ActiveRound, PublicFeud Feud);
public sealed record HostSession(PublicSession Session, bool CanUndo, HostFeud Feud);

public sealed class SessionCoordinator(GameshowSession session, FamilyFeudGame game, IHubContext<HostHub> hosts, IHubContext<ContestantHub> contestants)
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly Stack<(FeudState game, bool sessionChanged)> history = new();

    private PublicSession PublicSnapshot()
    {
        var s = session.Snapshot;
        return new(s.SessionId, s.Stage, s.Teams, s.ActiveFormatId, s.ActiveRound, game.Public());
    }
    private HostSession HostSnapshot() => new(PublicSnapshot(), history.Count > 0, game.Host());

    // Subscribe and send the snapshot under the same gate as commands, so no update is missed or reordered.
    public async Task ConnectHost(string id)
    {
        await gate.WaitAsync();
        try { await hosts.Groups.AddToGroupAsync(id, "hosts"); await hosts.Clients.Client(id).SendAsync("Snapshot", HostSnapshot()); }
        finally { gate.Release(); }
    }
    public async Task ConnectContestant(string id)
    {
        await gate.WaitAsync();
        try { await contestants.Groups.AddToGroupAsync(id, "contestants"); await contestants.Clients.Client(id).SendAsync("Snapshot", PublicSnapshot()); }
        finally { gate.Release(); }
    }
    public async Task Execute(Action<GameshowSession, FamilyFeudGame> command, bool undo = false)
    {
        await gate.WaitAsync();
        try
        {
            try
            {
                if (undo)
                {
                    if (!history.TryPop(out var previous)) throw new InvalidOperationException("There is no action to undo.");
                    if (previous.sessionChanged) session.Undo();
                    game.Restore(previous.game);
                }
                else
                {
                    var before = session.Snapshot;
                    var gameBefore = game.State;
                    command(session, game);
                    var changed = !ReferenceEquals(before, session.Snapshot);
                    if (changed || !ReferenceEquals(gameBefore, game.State)) history.Push((gameBefore, changed));
                }
            }
            catch (Exception ex) when (ex is ArgumentException or KeyNotFoundException or InvalidOperationException or OverflowException)
            { throw new HubException("The action could not be applied: " + ex.Message); }
            await Task.WhenAll(
                hosts.Clients.Group("hosts").SendAsync("Snapshot", HostSnapshot()),
                contestants.Clients.Group("contestants").SendAsync("Snapshot", PublicSnapshot()));
        }
        finally { gate.Release(); }
    }
}

public sealed class HostHub(SessionCoordinator coordinator) : Hub
{
    public override async Task OnConnectedAsync() { await coordinator.ConnectHost(Context.ConnectionId); await base.OnConnectedAsync(); }
    public Task SetStage(PresentationStage stage) => coordinator.Execute((s, _) => s.SetStage(stage));
    public Task AdjustScore(string teamId, int delta) => coordinator.Execute((s, _) => s.AdjustScore(teamId, delta));
    public Task RevealQuestion() => coordinator.Execute((_, g) => g.RevealQuestion());
    public Task SelectTeam(string team) => coordinator.Execute((_, g) => g.SelectTeam(team));
    public Task RevealAnswer(string id) => coordinator.Execute((_, g) => g.Reveal(id));
    public Task Strike() => coordinator.Execute((_, g) => g.Strike());
    public Task RemoveStrike() => coordinator.Execute((_, g) => g.RemoveStrike());
    public Task StealSuccess(string id) => coordinator.Execute((_, g) => g.Steal(id));
    public Task StealFailure() => coordinator.Execute((_, g) => g.Steal(null));
    public Task RevealRemaining() => coordinator.Execute((_, g) => g.RevealRemaining());
    public Task OverrideWinner(string team) => coordinator.Execute((_, g) => g.OverrideWinner(team));
    public Task AwardRound() => coordinator.Execute((s, g) => g.Award(s));
    public Task NextRound() => coordinator.Execute((_, g) => g.Next());
    public Task Undo() => coordinator.Execute((_, _) => { }, true);
}

public sealed class ContestantHub(SessionCoordinator coordinator) : Hub
{
    public override async Task OnConnectedAsync() { await coordinator.ConnectContestant(Context.ConnectionId); await base.OnConnectedAsync(); }
}
