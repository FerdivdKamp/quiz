using System.Text.Json;
using Gameshow.Core;

namespace Gameshow.Games.FamilyFeud;

public sealed record Answer(string Id, string Text, int Points);
public sealed record Round(string Id, string Question, int Multiplier, int MaxStrikes, Answer[] Answers);
public sealed record Content(Round[] Rounds);
public sealed record FeudState(int RoundIndex, string Phase, string? ActiveTeam, int Strikes, int Pool, string[] Revealed, string? Winner, bool Awarded);
public sealed record PublicAnswer(int Rank, string? Text, int? Points);
public sealed record PublicFeud(int Round, int TotalRounds, string Phase, string? Question, int Multiplier, int MaxStrikes, string? ActiveTeam, int Strikes, int Pool, string? Winner, bool Awarded, PublicAnswer[] Answers);
public sealed record HostAnswer(string Id, string Text, int Points, bool Revealed);
public sealed record HostFeud(PublicFeud Board, string Question, HostAnswer[] Answers);

public sealed class FamilyFeudGame : IGameModule
{
    public string FormatId => "family-feud";
    private readonly Round[] rounds;
    private readonly HashSet<string> teams;
    public FeudState State { get; private set; } = NewRound(0);
    private Round Current => rounds[State.RoundIndex];
    private static FeudState NewRound(int index) => new(index, "Introduction", null, 0, 0, [], null, false);
    public FamilyFeudGame(string path, IEnumerable<string> teamIds)
    {
        try
        {
            var content = JsonSerializer.Deserialize<Content>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            rounds = content?.Rounds ?? throw new InvalidDataException("Missing rounds.");
            if (rounds.Length == 0 || rounds.Any(r => r is null || string.IsNullOrWhiteSpace(r.Id) || string.IsNullOrWhiteSpace(r.Question) || r.Multiplier < 1 || r.MaxStrikes < 1 || r.Answers is null || r.Answers.Length == 0 || r.Answers.Any(a => a is null || string.IsNullOrWhiteSpace(a.Id) || string.IsNullOrWhiteSpace(a.Text) || a.Points < 0) || r.Answers.Select(a => a.Id).Distinct().Count() != r.Answers.Length) || rounds.Select(r => r.Id).Distinct().Count() != rounds.Length)
                throw new InvalidDataException("Rounds and answers require unique IDs, text, valid points, multiplier and strike limit.");
        }
        catch (Exception ex) when (ex is JsonException or IOException or InvalidDataException) { throw new InvalidDataException($"Invalid Family Feud content '{path}': {ex.Message}", ex); }
        teams = teamIds.ToHashSet(StringComparer.Ordinal);
        if (teams.Count != 2) throw new ArgumentException("Family Feud requires two teams.");
    }
    public void Restore(FeudState state) => State = state;
    private void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    private void Team(string id) => Require(teams.Contains(id), "Unknown team.");
    public void RevealQuestion() { Require(State.Phase == "Introduction", "Question is already revealed."); State = State with { Phase = "FaceOff" }; }
    public void SelectTeam(string team) { Team(team); Require(State.Phase == "FaceOff", "Select the face-off winner first."); State = State with { ActiveTeam = team, Phase = "Guessing" }; }
    public void Reveal(string id)
    {
        Require(State.Phase == "Guessing", "Answers can only be revealed while guessing.");
        var answer = Current.Answers.FirstOrDefault(a => a.Id == id) ?? throw new ArgumentException("Unknown answer.");
        Require(!State.Revealed.Contains(id), "Answer already revealed.");
        var revealed = State.Revealed.Append(id).ToArray();
        State = State with { Revealed = revealed, Pool = checked(State.Pool + answer.Points), Phase = revealed.Length == Current.Answers.Length ? "Result" : "Guessing", Winner = revealed.Length == Current.Answers.Length ? State.ActiveTeam : null };
    }
    public void Strike() { Require(State.Phase == "Guessing" && State.Strikes < Current.MaxStrikes, "Cannot add a strike now."); var n = State.Strikes + 1; State = State with { Strikes = n, Phase = n == Current.MaxStrikes ? "Steal" : "Guessing" }; }
    public void RemoveStrike() { Require((State.Phase == "Guessing" || State.Phase == "Steal") && State.Strikes > 0, "No strike can be removed now."); State = State with { Strikes = State.Strikes - 1, Phase = "Guessing" }; }
    public void Steal(string? answerId)
    {
        Require(State.Phase == "Steal", "No steal is in progress.");
        if (answerId is null) { State = State with { Phase = "Result", Winner = State.ActiveTeam }; return; }
        var answer = Current.Answers.FirstOrDefault(a => a.Id == answerId) ?? throw new ArgumentException("Unknown answer.");
        Require(!State.Revealed.Contains(answerId), "Answer already revealed.");
        State = State with { Phase = "Result", Winner = teams.Single(t => t != State.ActiveTeam), Pool = checked(State.Pool + answer.Points), Revealed = State.Revealed.Append(answerId).ToArray() };
    }
    public void RevealRemaining() { Require(State.Phase == "Result", "Round must be over first."); State = State with { Revealed = Current.Answers.Select(a => a.Id).ToArray() }; }
    public void OverrideWinner(string team) { Team(team); Require(State.Phase == "Result" && !State.Awarded, "Winner can only be changed before awarding points."); State = State with { Winner = team }; }
    public void Award(GameshowSession session)
    {
        Require(State.Phase == "Result" && !State.Awarded && State.Winner is not null, "Round cannot be awarded.");
        var points = checked(State.Pool * Current.Multiplier);
        session.AdjustScore(State.Winner!, points);
        State = State with { Awarded = true };
    }
    public void Next() { Require(State.Phase == "Result" && State.Awarded && State.RoundIndex + 1 < rounds.Length, "No next round is available."); State = NewRound(State.RoundIndex + 1); }
    public void SelectRound(int round)
    {
        Require(round >= 1 && round <= rounds.Length, "Unknown round.");
        Require(round - 1 != State.RoundIndex, "This round is already active.");
        State = NewRound(round - 1);
    }
    public PublicFeud Public() => new(State.RoundIndex + 1, rounds.Length, State.Phase, State.Phase == "Introduction" ? null : Current.Question, Current.Multiplier, Current.MaxStrikes, State.ActiveTeam, State.Strikes, State.Pool, State.Winner, State.Awarded, Current.Answers.Select((a, i) => State.Revealed.Contains(a.Id) ? new PublicAnswer(i + 1, a.Text, a.Points) : new PublicAnswer(i + 1, null, null)).ToArray());
    public HostFeud Host() => new(Public(), Current.Question, Current.Answers.Select(a => new HostAnswer(a.Id, a.Text, a.Points, State.Revealed.Contains(a.Id))).ToArray());
}
