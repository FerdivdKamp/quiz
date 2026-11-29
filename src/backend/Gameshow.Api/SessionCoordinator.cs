using Gameshow.Core;
using Microsoft.AspNetCore.SignalR;

namespace Gameshow.Api;

// Separate DTOs prevent future host-only fields from leaking into the public projection.
public sealed record PublicSession(Guid SessionId, PresentationStage Stage, IReadOnlyList<Team> Teams, string? ActiveFormatId, int? ActiveRound);
public sealed record HostSession(PublicSession Session, bool CanUndo);

public sealed class SessionCoordinator(GameshowSession session, IHubContext<HostHub> hosts, IHubContext<ContestantHub> contestants)
{
    private readonly SemaphoreSlim gate = new(1, 1);

    private PublicSession PublicSnapshot()
    {
        var s = session.Snapshot;
        return new(s.SessionId, s.Stage, s.Teams, s.ActiveFormatId, s.ActiveRound);
    }
    private HostSession HostSnapshot() => new(PublicSnapshot(), session.CanUndo);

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
    public async Task Execute(Action<GameshowSession> command)
    {
        await gate.WaitAsync();
        try
        {
            try { command(session); }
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
    public Task SetStage(PresentationStage stage) => coordinator.Execute(s => s.SetStage(stage));
    public Task AdjustScore(string teamId, int delta) => coordinator.Execute(s => s.AdjustScore(teamId, delta));
    public Task Undo() => coordinator.Execute(s => s.Undo());
}

public sealed class ContestantHub(SessionCoordinator coordinator) : Hub
{
    public override async Task OnConnectedAsync() { await coordinator.ConnectContestant(Context.ConnectionId); await base.OnConnectedAsync(); }
}
