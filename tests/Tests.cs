using System;
using System.IO;
using System.Linq;
using StudyTimer;

static class Tests
{
    static int failures;

    static void Check(string what, bool ok)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    static StudyClock Study(StudyClock clock, DateTime from, int seconds)
    {
        clock.Start(from);
        for (int i = 1; i <= seconds; i++) clock.Tick(from.AddSeconds(i));
        clock.Pause(from.AddSeconds(seconds));
        return clock;
    }

    static int Main()
    {
        var noon = new DateTime(2026, 3, 10, 12, 0, 0);

        var clock = Study(new StudyClock(), noon, 90);
        Study(clock, noon.AddHours(1), 30);
        Check("time spent paused is not counted", clock.Total == TimeSpan.FromSeconds(120));

        clock = new StudyClock();
        clock.Start(noon);
        clock.Tick(noon.AddSeconds(1));
        clock.Tick(noon.AddHours(8));
        clock.Tick(noon.AddHours(8).AddSeconds(1));
        Check("time asleep is not counted", clock.Total == TimeSpan.FromSeconds(2));

        clock.Tick(noon);
        clock.Tick(noon.AddSeconds(1));
        Check("setting the PC clock back never removes time", clock.Total == TimeSpan.FromSeconds(3));

        var parts = Study(new StudyClock(), noon.Date.AddSeconds(-60), 180).PartsFor("Maths");
        Check("studying past midnight counts towards both days", parts.Count == 2
            && parts[0].Start.Date == noon.Date.AddDays(-1) && parts[1].Start.Date == noon.Date
            && parts.Sum(p => p.Length.TotalSeconds) == 180);

        Check("a session under a second is dropped", new StudyClock().PartsFor("x").Count == 0);

        string folder = Path.Combine(Path.GetTempPath(), "StudyTimerTests-" + Guid.NewGuid());
        string file = Path.Combine(folder, "sessions.csv");
        try
        {
            const string awkward = "History, \"1789\" \u00e9t\u00e9";
            var store = new SessionStore(folder);
            store.Add(Study(new StudyClock(), noon, 90).PartsFor(awkward));
            store.Add(Study(new StudyClock(), noon.AddHours(2), 60).PartsFor(""));
            store = new SessionStore(folder);
            Check("sessions survive a restart", store.Sessions.Count() == 2
                && store.Sessions.First().Subject == awkward
                && store.Sessions.First().Length == TimeSpan.FromSeconds(90));

            File.AppendAllText(file, "edited by hand\r\n");
            store = new SessionStore(folder);
            store.Remove(store.Sessions.Last());
            Check("delete removes one session and keeps unreadable lines",
                new SessionStore(folder).Sessions.Single().Subject == awkward
                && File.ReadAllText(file).Contains("edited by hand"));

            store.SaveRecovery(Study(new StudyClock(), noon.AddDays(1), 45).PartsFor("Physics"));
            Check("an interrupted session is recovered", new SessionStore(folder).Sessions.Last().Subject == "Physics");
            Check("and recovered only once", new SessionStore(folder).Sessions.Count() == 2);

            store = new SessionStore(folder);
            bool failed = false;
            using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                try { store.Add(Study(new StudyClock(), noon, 5).PartsFor("Locked")); }
                catch (IOException) { failed = true; }
                catch (UnauthorizedAccessException) { failed = true; }
            }
            Check("a failed save is reported and changes nothing", failed && store.Sessions.Count() == 2
                && new SessionStore(folder).Sessions.Count() == 2);
        }
        finally
        {
            Directory.Delete(folder, true);
        }

        Check("clock format", Show.Clock(new TimeSpan(1, 2, 3, 4)) == "26:03:04");
        Check("length format", Show.Length(TimeSpan.FromSeconds(59)) == "59s"
            && Show.Length(TimeSpan.FromMinutes(59)) == "59m" && Show.Length(TimeSpan.FromMinutes(85)) == "1h 25m");

        Console.WriteLine(failures == 0 ? "All tests passed." : failures + " failed.");
        return failures;
    }
}
