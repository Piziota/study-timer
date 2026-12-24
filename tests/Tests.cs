using System;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Win32;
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

    static void TestMissedTime()
    {
        var now = new DateTime(2026, 3, 10, 21, 30, 40);
        DateTime end;
        TimeSpan length;
        Check("missed time: length alone is enough", MissedTime.Read("", "45", now.Date, now.ToString("t"), now, out end, out length) == null
            && length == TimeSpan.FromMinutes(45) && end == new DateTime(2026, 3, 10, 21, 30, 0));
        Check("missed time: 90 minutes is fine", MissedTime.Read("1", "90", now.Date, "20:00", now, out end, out length) == null
            && length == TimeSpan.FromMinutes(150));
        Check("missed time: nonsense is refused",
            new[] { "-1", "1.5", "abc", "" }.All(m => MissedTime.Read("", m, now.Date, "20:00", now, out end, out length) != null)
            && MissedTime.Read("25", "", now.Date, "20:00", now, out end, out length) != null
            && new[] { "", "25:00", "soon", "2026-03-10 20:00" }.All(f => MissedTime.Read("1", "", now.Date, f, now, out end, out length) != null)
            && MissedTime.Read("1", "", null, "20:00", now, out end, out length) != null);
        Check("missed time: the future is refused", MissedTime.Read("1", "", now.Date, "21:31", now, out end, out length) != null
            && MissedTime.Read("1", "", now.Date.AddDays(1), "08:00", now, out end, out length) != null);

        var parts = Session.EndingAt(new DateTime(2026, 3, 10, 0, 20, 0), TimeSpan.FromMinutes(50), "Maths");
        Check("missed time past midnight counts towards both days", parts.Count == 2
            && parts[0].Start == new DateTime(2026, 3, 9, 23, 30, 0) && parts[0].Length == TimeSpan.FromMinutes(30)
            && parts[1].Start == new DateTime(2026, 3, 10) && parts[1].Length == TimeSpan.FromMinutes(20));
        Check("missed time ending at midnight stays on one day",
            Session.EndingAt(new DateTime(2026, 3, 10), TimeSpan.FromHours(1), "").Single().Start.Day == 9);
    }

    // Everything goes into a temporary folder and registry key, never the real desktop or Start menu.
    static void TestInstaller()
    {
        string id = "StudyTimerTests-" + Guid.NewGuid();
        string root = Path.Combine(Path.GetTempPath(), id);
        string setup = Path.Combine(root, "setup.bin");
        var installer = new Installer
        {
            Folder = Path.Combine(root, "\u0416 app"),
            StartMenu = root,
            Desktop = Path.Combine(root, "desktop"),
            UninstallKey = @"Software\" + id
        };
        Directory.CreateDirectory(installer.Desktop);
        File.WriteAllText(setup, "setup");
        try
        {
            installer.Install(new MemoryStream(new byte[] { 1, 2, 3 }), setup, true, true);
            byte[] bytes = File.ReadAllBytes(installer.StartMenuLink);
            // Text inside a shortcut can start at an odd or an even byte.
            string link = Encoding.Unicode.GetString(bytes) + Encoding.Unicode.GetString(bytes, 1, bytes.Length - 1);
            Check("install copies the app and adds both shortcuts", File.ReadAllBytes(installer.App).Length == 3
                && File.Exists(installer.Uninstaller) && File.Exists(installer.DesktopLink));
            Check("shortcut points at the app and carries its id", link.Contains(installer.App) && link.Contains(Product.AppId));
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(installer.UninstallKey))
                Check("install is listed in Windows' installed apps", key != null
                    && (string)key.GetValue("UninstallString") == "\"" + installer.Uninstaller + "\" /uninstall");

            installer.Install(new MemoryStream(new byte[] { 1 }), setup, true, false);
            Check("updating replaces the app and drops an unticked shortcut", File.ReadAllBytes(installer.App).Length == 1
                && File.Exists(installer.StartMenuLink) && !File.Exists(installer.DesktopLink));

            bool blocked = false;
            using (new FileStream(installer.App, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                try { installer.Uninstall(); }
                catch (IOException) { blocked = true; }
                catch (UnauthorizedAccessException) { blocked = true; }
            }
            Check("uninstall changes nothing while the app is open", blocked && File.Exists(installer.StartMenuLink));

            installer.Uninstall();
            Check("uninstall removes the app, shortcuts and listing", !File.Exists(installer.App)
                && !File.Exists(installer.StartMenuLink) && Registry.CurrentUser.OpenSubKey(installer.UninstallKey) == null);
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(installer.UninstallKey, false);
            Directory.Delete(root, true);
        }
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

        TestMissedTime();
        TestInstaller();

        Check("clock format", Show.Clock(new TimeSpan(1, 2, 3, 4)) == "26:03:04");
        Check("length format", Show.Length(TimeSpan.FromSeconds(59)) == "59s"
            && Show.Length(TimeSpan.FromMinutes(59)) == "59m" && Show.Length(TimeSpan.FromMinutes(85)) == "1h 25m");

        Console.WriteLine(failures == 0 ? "All tests passed." : failures + " failed.");
        return failures;
    }
}
