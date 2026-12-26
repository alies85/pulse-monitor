using System;
using System.IO;
using PulseDesk;

static void Require(bool condition, string name)
{
    if (!condition)
        throw new InvalidOperationException(name);
}

Engine.Dir = Path.Combine(Path.GetTempPath(), "PulseChecks-" + Guid.NewGuid().ToString("N"));
try
{
    var engine = new Engine();
    int alerts = 0;
    engine.Notice = _ => alerts++;
    engine.Check("Browser", 19_999_999, 0);
    Require(alerts == 0, "below threshold");
    engine.Check("Browser", 1, 9999);
    engine.Check("Browser", 21_000_000, 10000);
    Require(alerts == 1, "burst and cooldown");
    engine.Check("Editor", 20_000_000, 10000);
    Require(alerts == 2, "per-process cooldown");
    engine.Check("Browser", 20_000_000, 129999);
    Require(alerts == 3, "cooldown expiry");
    engine.DB.Speed = 100;
    engine.Check("Transfer", 60_000_000, 0);
    engine.Check("Transfer", 40_000_000, 59999);
    Require(alerts == 4, "one-minute threshold");
    for (int i = 0; i < 95; i++)
        engine.DB.Days[DateTime.Today.AddDays(-i).ToString("yyyy-MM-dd")] = new Day();
    engine.Today.Total.Add(123, 456);
    engine.Save();
    var restored = new Engine();
    Require(restored.DB.Days.Count == 90 && restored.Today.Total.Sum == 579, "retention and totals");
    Console.WriteLine("Pulse checks passed.");
}
finally
{
    if (Directory.Exists(Engine.Dir))
        Directory.Delete(Engine.Dir, true);
}
