using System.Text.Json;
using Gameshow.Core;

namespace Gameshow.Games.Jeopardy;

public sealed record Clue(string Id, int Value, string Text, string Answer);
public sealed record Category(string Name, Clue[] Clues);
public sealed record JeopardyContent(Category[] Categories);
public sealed record JeopardyState(string[] Used, string? CurrentId, bool AnswerRevealed, string[] Attempted);
public sealed record PublicTile(string Id, int Value, bool Used);
public sealed record PublicCategory(string Name, PublicTile[] Clues);
public sealed record PublicClue(string Category, int Value, string Text, string? Answer);
public sealed record PublicJeopardy(PublicCategory[] Categories, PublicClue? Current, bool Complete, string[] Attempted);
public sealed record HostJeopardy(string? Answer);

public sealed class JeopardyGame : IGameModule
{
    public string FormatId => "jeopardy";
    public static string? PresentationCue(string action) => action switch
    {
        "JeopardySelect" or "JeopardyReveal" or "JeopardyCorrect" or "JeopardyIncorrect" or "JeopardyClose" => action,
        _ => null
    };
    private readonly Category[] categories;
    private readonly HashSet<string> teams;
    public JeopardyState State { get; private set; } = new([], null, false, []);
    public JeopardyGame(string path, IEnumerable<string> teamIds)
    {
        try
        {
            // Configuration calls the displayed prompt a clue, while the model calls it Text.
            var content = JsonSerializer.Deserialize<Config>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (content?.Categories is null || content.Categories.Length == 0 || content.Categories.Any(c => c is null || string.IsNullOrWhiteSpace(c.Name) || c.Clues is null || c.Clues.Length == 0 || c.Clues.Any(q => q is null || string.IsNullOrWhiteSpace(q.Id) || string.IsNullOrWhiteSpace(q.Clue) || string.IsNullOrWhiteSpace(q.Answer) || q.Value <= 0))) throw new InvalidDataException("Categories and clues require names, unique IDs, text, answers and positive values.");
            categories = content.Categories.Select(c => new Category(c.Name, c.Clues.Select(q => new Clue(q.Id, q.Value, q.Clue, q.Answer)).ToArray())).ToArray();
            if (categories.SelectMany(c => c.Clues).Select(q => q.Id).Distinct(StringComparer.Ordinal).Count() != categories.Sum(c => c.Clues.Length)) throw new InvalidDataException("Clue IDs must be unique.");
        }
        catch (Exception ex) when (ex is JsonException or IOException or InvalidDataException) { throw new InvalidDataException($"Invalid Jeopardy content '{path}': {ex.Message}", ex); }
        teams = teamIds.ToHashSet(StringComparer.Ordinal);
    }
    private sealed record Config(ConfigCategory[] Categories);
    private sealed record ConfigCategory(string Name, ConfigClue[] Clues);
    private sealed record ConfigClue(string Id, int Value, string Clue, string Answer);
    public void Restore(JeopardyState state) => State = state;
    private Clue Current() => categories.SelectMany(c => c.Clues).First(q => q.Id == State.CurrentId);
    public void Select(string id)
    {
        if (State.CurrentId is not null) throw new InvalidOperationException("Finish the current clue first.");
        if (!categories.SelectMany(c => c.Clues).Any(q => q.Id == id)) throw new ArgumentException("Unknown clue.");
        if (State.Used.Contains(id)) throw new InvalidOperationException("Clue already used.");
        State = State with { CurrentId = id, AnswerRevealed = false };
    }
    public void RevealAnswer() { if (State.CurrentId is null || State.AnswerRevealed) throw new InvalidOperationException("No unrevealed answer."); State = State with { AnswerRevealed = true }; }
    public void Score(GameshowSession session, string team, bool correct)
    {
        if (State.CurrentId is null || State.AnswerRevealed) throw new InvalidOperationException("Scoring is closed for this clue.");
        if (!teams.Contains(team)) throw new ArgumentException("Unknown team.");
        if (State.Attempted.Contains(team)) throw new InvalidOperationException("Team already attempted this clue.");
        session.AdjustScore(team, correct ? Current().Value : -Current().Value);
        State = State with { AnswerRevealed = correct, Attempted = State.Attempted.Append(team).ToArray() };
    }
    public void Close()
    {
        if (State.CurrentId is null) throw new InvalidOperationException("No clue is open.");
        State = new(State.Used.Append(State.CurrentId).ToArray(), null, false, []);
    }
    public PublicJeopardy Public()
    {
        PublicClue? current = null;
        if (State.CurrentId is not null) { var clue = Current(); var category = categories.First(c => c.Clues.Contains(clue)); current = new(category.Name, clue.Value, clue.Text, State.AnswerRevealed ? clue.Answer : null); }
        return new(categories.Select(c => new PublicCategory(c.Name, c.Clues.Select(q => new PublicTile(q.Id, q.Value, State.Used.Contains(q.Id))).ToArray())).ToArray(), current, State.Used.Length == categories.Sum(c => c.Clues.Length), State.Attempted);
    }
    public HostJeopardy Host() => new(State.CurrentId is null ? null : Current().Answer);
}
