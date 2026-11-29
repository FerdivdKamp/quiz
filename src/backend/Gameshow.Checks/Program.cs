using Gameshow.Core;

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
Console.WriteLine("Shared engine checks passed.");

sealed class ExampleModule : IGameModule { public string FormatId => "example"; }
