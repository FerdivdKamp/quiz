using Gameshow.Core;
using Gameshow.Games.FamilyFeud;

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
Console.WriteLine("Shared engine and Family Feud checks passed.");

sealed class ExampleModule : IGameModule { public string FormatId => "example"; }
