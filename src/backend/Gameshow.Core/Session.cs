namespace Gameshow.Core;

public enum PresentationStage
{
    Welcome, TeamIntroduction, GameshowIntroduction, RoundIntroduction, ActiveGame,
    RoundResults, OverallScoreboard, Intermission, FinalResults, WinnerCelebration
}

public sealed record Team(string Id, string Name, string Color, int Score = 0);

/// <summary>A game format supplies its own rules and projections; the engine does not inspect game state.</summary>
public interface IGameModule
{
    string FormatId { get; }
}

public sealed class GameRegistry
{
    private readonly Dictionary<string, IGameModule> modules = new(StringComparer.Ordinal);

    public GameRegistry(IEnumerable<IGameModule> modules)
    {
        foreach (var module in modules)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(module.FormatId);
            if (!this.modules.TryAdd(module.FormatId, module))
                throw new ArgumentException($"Duplicate game format: {module.FormatId}", nameof(modules));
        }
    }

    public IGameModule Get(string formatId) => modules.TryGetValue(formatId, out var module)
        ? module : throw new KeyNotFoundException($"Unknown game format: {formatId}");
}

/// <summary>Immutable snapshot of shared state. Game-specific state belongs to the module.</summary>
public sealed record SessionSnapshot(
    Guid SessionId, PresentationStage Stage, IReadOnlyList<Team> Teams,
    string? ActiveFormatId, int? ActiveRound);

/// <summary>Single authoritative session. Serialize access when used by concurrent clients.</summary>
public sealed class GameshowSession
{
    private readonly GameRegistry registry;
    private readonly Stack<SessionSnapshot> history = new();
    private SessionSnapshot state;

    public GameshowSession(IEnumerable<Team> teams, GameRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(teams);
        ArgumentNullException.ThrowIfNull(registry);
        var configuredTeams = teams.ToArray();
        if (configuredTeams.Length == 0 || configuredTeams.Any(t => t is null ||
            string.IsNullOrWhiteSpace(t.Id) || string.IsNullOrWhiteSpace(t.Name) ||
            string.IsNullOrWhiteSpace(t.Color)))
            throw new ArgumentException("At least one team with an ID, name and color is required.", nameof(teams));
        if (configuredTeams.Select(t => t.Id).Distinct(StringComparer.Ordinal).Count() != configuredTeams.Length)
            throw new ArgumentException("Team IDs must be unique.", nameof(teams));
        this.registry = registry;
        state = new(Guid.NewGuid(), PresentationStage.Welcome, Array.AsReadOnly(configuredTeams), null, null);
    }

    public SessionSnapshot Snapshot => state;
    public bool CanUndo => history.Count > 0;

    public void SetStage(PresentationStage stage)
    {
        if (!Enum.IsDefined(stage)) throw new ArgumentOutOfRangeException(nameof(stage));
        if (state.Stage != stage) Change(state with { Stage = stage });
    }

    public void SelectGame(string formatId, int round)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(formatId);
        if (round < 1) throw new ArgumentOutOfRangeException(nameof(round));
        registry.Get(formatId);
        if (state.ActiveFormatId != formatId || state.ActiveRound != round)
            Change(state with { ActiveFormatId = formatId, ActiveRound = round });
    }

    public void AdjustScore(string teamId, int delta)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(teamId);
        var teams = state.Teams.ToArray();
        var index = Array.FindIndex(teams, t => t.Id == teamId);
        if (index < 0) throw new KeyNotFoundException($"Unknown team: {teamId}");
        if (delta == 0) return;
        teams[index] = teams[index] with { Score = checked(teams[index].Score + delta) };
        Change(state with { Teams = Array.AsReadOnly(teams) });
    }

    public void Undo()
    {
        if (!history.TryPop(out var previous)) throw new InvalidOperationException("There is no action to undo.");
        state = previous;
    }

    private void Change(SessionSnapshot next)
    {
        history.Push(state);
        state = next;
    }
}
