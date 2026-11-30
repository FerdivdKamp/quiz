using System.Text.Json;
using Gameshow.Core;

namespace Gameshow.Games.Trivia;

public sealed record TriviaQuestion(string Question, string Answer);
public sealed record TriviaCategory(string Id, string Name, string Color, TriviaQuestion[] Questions);
public sealed record TriviaConfig(int QuestionLimit, TriviaCategory[] Categories);
public sealed record TriviaState(int Limit, int LeadBonus, int CatchupBonus, string ActiveTeam, string Phase, string? Color, int QuestionIndex, int Answered, int[] Counts, string[][] Pieces, string? Winner, bool Tie, bool Awarded, int AwardedPoints);
public sealed record TriviaColor(string Id, string Name, string Color);
public sealed record TriviaPieces(string TeamId, string[] Colors);
public sealed record PublicTrivia(int Limit, int LeadBonus, int CatchupBonus, string ActiveTeam, string Phase, string? Color, int Answered, TriviaColor[] Categories, TriviaPieces[] Teams, string? Question, string? Answer, string? Winner, bool Tie, bool Awarded, int AwardedPoints);
public sealed record HostTrivia(string? Answer);

public sealed class TriviaGame : IGameModule
{
    public string FormatId => "trivia";
    public static string? PresentationCue(string action) => action switch
    {
        "TriviaRoll" or "TriviaCorrect" or "TriviaIncorrect" or "TriviaAward" => action,
        _ => null
    };
    private readonly TriviaConfig config;
    private readonly string[] teams;
    public TriviaState State { get; private set; }
    public TriviaGame(string path, IEnumerable<string> teamIds)
    {
        try
        {
            config = JsonSerializer.Deserialize<TriviaConfig>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? throw new InvalidDataException("Missing configuration.");
            if (config.QuestionLimit < 1 || config.QuestionLimit > 999 || config.Categories is null || config.Categories.Length != 6 || config.Categories.Any(c => c is null || string.IsNullOrWhiteSpace(c.Id) || string.IsNullOrWhiteSpace(c.Name) || c.Color is null || !System.Text.RegularExpressions.Regex.IsMatch(c.Color, "^#[0-9a-fA-F]{6}$") || c.Questions is null || c.Questions.Length == 0 || c.Questions.Any(q => q is null || string.IsNullOrWhiteSpace(q.Question) || string.IsNullOrWhiteSpace(q.Answer))) || config.Categories.Select(c => c.Id).Distinct(StringComparer.Ordinal).Count() != 6) throw new InvalidDataException("Require six unique categories with colors and questions, and a question limit from 1 to 999.");
        }
        catch (Exception ex) when (ex is IOException or JsonException or InvalidDataException) { throw new InvalidDataException($"Invalid trivia content '{path}': {ex.Message}", ex); }
        teams = teamIds.ToArray(); if (teams.Length != 2 || teams.Distinct().Count() != 2) throw new ArgumentException("Trivia requires two teams.");
        State = NewState(config.QuestionLimit, 10, 30, teams[0]);
    }
    private TriviaState NewState(int limit, int lead, int catchup, string team) => new(limit, lead, catchup, team, "Ready", null, 0, 0, new int[6], [[], []], null, false, false, 0);
    public void Restore(TriviaState state) => State = state;
    public void Configure(int limit, int lead, int catchup, string team)
    {
        if (State.Answered != 0 || State.Phase != "Ready") throw new InvalidOperationException("Configure before the first roll.");
        if (limit < 1 || limit > 999 || lead < 0 || catchup < lead || catchup > 100000 || !teams.Contains(team)) throw new ArgumentException("Choose a valid team, question limit (1–999) and bonuses (0–100000, with catch-up at least the smaller bonus).");
        if (limit == State.Limit && lead == State.LeadBonus && catchup == State.CatchupBonus && team == State.ActiveTeam) throw new InvalidOperationException("Configuration is unchanged.");
        State = NewState(limit, lead, catchup, team);
    }
    public void Reset() { if (State.Answered == 0 && State.Phase == "Ready") throw new InvalidOperationException("Round has not started."); State = NewState(State.Limit, State.LeadBonus, State.CatchupBonus, teams[0]); }
    public string RandomColor() => config.Categories[System.Security.Cryptography.RandomNumberGenerator.GetInt32(6)].Id;
    public void Roll(string color)
    {
        if (State.Phase is not ("Ready" or "Result")) throw new InvalidOperationException("Cannot roll now.");
        int index = Array.FindIndex(config.Categories, c => c.Id == color); if (index < 0) throw new ArgumentException("Unknown color.");
        var counts = (int[])State.Counts.Clone(); int question = counts[index] % config.Categories[index].Questions.Length; counts[index]++;
        State = State with { Phase = "Question", Color = color, QuestionIndex = question, Counts = counts };
    }
    public void Answer(bool correct)
    {
        if (State.Phase != "Question") throw new InvalidOperationException("No question is awaiting an answer.");
        int current = Array.IndexOf(teams, State.ActiveTeam); var pieces = State.Pieces.Select(p => p.ToArray()).ToArray(); string color = State.Color!;
        if (correct && !pieces[current].Contains(color)) pieces[current] = pieces[current].Append(color).ToArray();
        if (!correct) pieces[current] = pieces[current].Where(c => c != color).ToArray();
        int answered = State.Answered + 1; bool finished = pieces[current].Length == 6 || answered >= State.Limit;
        string? winner = null; bool tie = false;
        if (finished) { if (pieces[0].Length == pieces[1].Length) tie = true; else winner = teams[pieces[0].Length > pieces[1].Length ? 0 : 1]; }
        State = State with { Pieces = pieces, Answered = answered, ActiveTeam = correct ? State.ActiveTeam : teams[1-current], Phase = finished ? "Complete" : "Result", Winner = winner, Tie = tie };
    }
    public void Award(GameshowSession session)
    {
        if (State.Phase != "Complete" || State.Winner is null || State.Awarded) throw new InvalidOperationException("There is no unawarded winner.");
        var winner = session.Snapshot.Teams.Single(t => t.Id == State.Winner);
        var other = session.Snapshot.Teams.Single(t => t.Id != State.Winner);
        int points = winner.Score < other.Score ? State.CatchupBonus : State.LeadBonus;
        session.AdjustScore(winner.Id, points);
        State = State with { Awarded = true, AwardedPoints = points };
    }
    private TriviaQuestion? Current() => State.Color is null ? null : config.Categories.First(c => c.Id == State.Color).Questions[State.QuestionIndex];
    public PublicTrivia Public()
    {
        var current = Current();
        return new(State.Limit, State.LeadBonus, State.CatchupBonus, State.ActiveTeam, State.Phase, State.Color, State.Answered, config.Categories.Select(c => new TriviaColor(c.Id, c.Name, c.Color)).ToArray(), teams.Select((t,i) => new TriviaPieces(t, State.Pieces[i])).ToArray(), current?.Question, State.Phase is "Result" or "Complete" ? current?.Answer : null, State.Winner, State.Tie, State.Awarded, State.AwardedPoints);
    }
    public HostTrivia Host() => new(Current()?.Answer);
}
