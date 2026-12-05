using Gameshow.Core;
using Gameshow.Games.FamilyFeud;
using Gameshow.Games.Jeopardy;
using Gameshow.Games.Trivia;

static void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}
static void Throws<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new Exception($"Expected {typeof(T).Name}");
}

var registry = new GameRegistry([new ExampleModule()]);
var session = new GameshowSession([new Team("online", "Online", "blue"), new Team("local", "Local", "red")], registry);
var initial = session.Snapshot;
Check(initial.Stage == PresentationStage.Welcome && !session.CanUndo, "Initial state");
session.SelectGame("example", 1);
session.SetStage(PresentationStage.ActiveGame);
session.AdjustScore("online", 50);
Check(session.Snapshot.Teams[0].Score == 50 && initial.Teams[0].Score == 0, "Score and snapshot isolation");
session.Undo();
Check(session.Snapshot.Teams[0].Score == 0, "Undo score");
session.Undo();
Check(session.Snapshot.Stage == PresentationStage.Welcome, "Undo stage");
Throws<KeyNotFoundException>(() => session.SelectGame("missing", 1));
Throws<ArgumentOutOfRangeException>(() => session.SelectGame("example", 0));
Throws<KeyNotFoundException>(() => session.AdjustScore("missing", 1));
Throws<ArgumentException>(() => new GameRegistry([new ExampleModule(), new ExampleModule()]));
Throws<ArgumentException>(() => new GameshowSession([new Team("x", "X", "red"), new Team("x", "Y", "blue")], registry));
Check(session.Snapshot.ActiveFormatId == "example", "Invalid commands do not change state");
var game = new FamilyFeudGame(Path.Combine(AppContext.BaseDirectory, "rehearsal.json"), ["online", "local"]);
Check(game.Public().Question is null && game.Public().Answers.All(a => a.Text is null && a.Points is null), "Public secrets hidden");
Throws<InvalidOperationException>(() => game.Reveal("baubles"));
game.RevealQuestion(); game.SelectTeam("online"); game.Reveal("baubles");
Check(game.State.Pool == 35, "Correct answer points");
Throws<InvalidOperationException>(() => game.Reveal("baubles"));
game.Strike(); game.Strike(); game.Strike();
Check(game.State.Phase == "Steal" && game.State.Strikes == 3, "Maximum strikes");
Throws<InvalidOperationException>(() => game.Strike());
game.Steal("lights");
Check(game.State.Winner == "local" && game.State.Pool == 65, "Successful steal");
var feudSession = new GameshowSession([new Team("online", "Online", "blue"), new Team("local", "Local", "red")], registry);
game.Award(feudSession);
Check(feudSession.Snapshot.Teams[1].Score == 65, "Award points");
Throws<InvalidOperationException>(() => game.Award(feudSession));
game.RevealRemaining(); Check(game.State.Pool == 65 && feudSession.Snapshot.Teams[1].Score == 65, "Reveal remaining does not score");
game.Next(); game.RevealQuestion(); game.SelectTeam("online"); game.Reveal("snowman"); game.Strike(); game.Strike(); game.Strike(); game.Steal(null);
Check(game.State.Winner == "online" && game.State.Pool == 40, "Unsuccessful steal"); game.Award(feudSession); game.Next();
game.RevealQuestion(); game.SelectTeam("online"); game.Reveal("potatoes"); game.Strike(); game.Strike(); game.Strike(); game.Steal(null); game.Award(feudSession);
Check(feudSession.Snapshot.Teams[0].Score == 100, "Multiplier");
var imported = new FamilyFeudGame(Path.Combine(AppContext.BaseDirectory, "imported.json"), ["online", "local"]);
Check(imported.Host().Answers.Length == 6 && imported.Host().Answers[0].Text == "Kerstballen" && imported.Public().Answers.All(a => a.Text is null && a.Points is null), "Imported answers load and stay private");
var jeopardy = new JeopardyGame(Path.Combine(AppContext.BaseDirectory, "jeopardy.json"), ["online", "local"]);
var quizScores = new GameshowSession([new Team("online", "Online", "blue"), new Team("local", "Local", "red")], registry);
Check(!System.Text.Json.JsonSerializer.Serialize(jeopardy.Public()).Contains("Snow"), "Unselected clues stay private");
jeopardy.Select("winter-100");
Check(jeopardy.Public().Current?.Answer is null && jeopardy.Host().Answer == "Snow", "Answer is private");
jeopardy.Score(quizScores, "online", false);
Check(quizScores.Snapshot.Teams[0].Score == -100, "Incorrect answer deducts value");
Throws<InvalidOperationException>(() => jeopardy.Score(quizScores, "online", false));
jeopardy.Score(quizScores, "local", true);
Check(quizScores.Snapshot.Teams[1].Score == 100 && jeopardy.Public().Current?.Answer == "Snow", "Correct answer scores and reveals");
Throws<InvalidOperationException>(() => jeopardy.Score(quizScores, "local", true));
jeopardy.Close();
Throws<InvalidOperationException>(() => jeopardy.Select("winter-100"));
var triviaPath = Path.Combine(AppContext.BaseDirectory, "trivia.json");
var trivia = new TriviaGame(triviaPath, ["online", "local"]);
trivia.Configure(4, 10, 30, "online");
trivia.Roll("blue");
Check(trivia.Public().Answer is null && trivia.Host().Answer == "Paris", "Trivia answer remains private");
trivia.Answer(true);
Check(trivia.State.Pieces[0].Contains("blue") && trivia.State.ActiveTeam == "online", "Correct answer earns a piece and keeps turn");
trivia.Roll("blue"); trivia.Answer(false);
Check(trivia.State.Pieces[0].Length == 0 && trivia.State.ActiveTeam == "local", "Incorrect repeat loses piece and passes turn");
trivia.Roll("green"); trivia.Answer(true); trivia.Roll("pink"); trivia.Answer(true);
Check(trivia.State.Phase == "Complete" && trivia.State.Winner == "local", "Question limit selects leader");
var triviaScores = new GameshowSession([new Team("online", "Online", "blue", 100), new Team("local", "Local", "red", 20)], registry);
trivia.Award(triviaScores);
Check(triviaScores.Snapshot.Teams[1].Score == 50 && trivia.State.AwardedPoints == 30, "Trailing winner receives catch-up bonus");
Throws<InvalidOperationException>(() => trivia.Award(triviaScores));
var tied = new TriviaGame(triviaPath, ["online", "local"]); tied.Configure(2, 10, 30, "online"); tied.Roll("blue"); tied.Answer(false); tied.Roll("green"); tied.Answer(false);
Check(tied.State.Tie && tied.State.Winner is null && tied.State.Phase == "Complete", "Tied piece totals end in a tie");
Throws<InvalidOperationException>(() => tied.Award(triviaScores));
var sweep = new TriviaGame(triviaPath, ["online", "local"]);
foreach (var color in new[] { "blue", "pink", "yellow", "purple", "green", "orange" }) { sweep.Roll(color); sweep.Answer(true); }
Check(sweep.State.Phase == "Complete" && sweep.State.Winner == "online" && sweep.State.Answered == 6, "Six colors win immediately");
var leadingScores = new GameshowSession([new Team("online", "Online", "blue", 100), new Team("local", "Local", "red", 20)], registry);
sweep.Award(leadingScores); Check(leadingScores.Snapshot.Teams[0].Score == 110, "Leading winner receives smaller bonus");
Console.WriteLine("Shared engine and game logic checks passed.");

sealed class ExampleModule : IGameModule { public string FormatId => "example"; }

