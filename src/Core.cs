using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace StudyTimer
{
    public sealed class Session
    {
        public DateTime Start;
        public TimeSpan Length;
        public string Subject = "";

        /// <summary>A session entered by hand, split at midnight like the clock does.</summary>
        public static List<Session> EndingAt(DateTime end, TimeSpan length, string subject)
        {
            var parts = new List<Session>();
            for (DateTime start = end - length; start < end; )
            {
                DateTime midnight = start.Date.AddDays(1);
                DateTime stop = midnight < end ? midnight : end;
                parts.Add(new Session { Start = start, Length = stop - start, Subject = subject });
                start = stop;
            }
            return parts;
        }
    }

    /// <summary>What was typed into "Add missed time".</summary>
    public static class MissedTime
    {
        /// <summary>Returns what to correct, or null when end and length are good to use.</summary>
        public static string Read(string hours, string minutes, DateTime? day, string finishedAt, DateTime now,
            out DateTime end, out TimeSpan length)
        {
            end = now;
            length = TimeSpan.Zero;

            int h, m;
            if (!ReadNumber(hours, out h) || !ReadNumber(minutes, out m)) return "Use whole numbers for hours and minutes.";
            length = new TimeSpan(h, m, 0);
            if (length == TimeSpan.Zero) return "Enter how long you studied.";
            if (length.TotalHours > 24) return "Add at most 24 hours at a time.";

            DateTime time;
            if (day == null) return "Choose a day.";
            if (!DateTime.TryParse(finishedAt, CultureInfo.CurrentCulture, DateTimeStyles.NoCurrentDateDefault, out time)
                || time.Date != DateTime.MinValue)
                return "Enter the finish time like " + now.ToString("t") + ".";
            end = day.Value.Date + time.TimeOfDay;
            if (end > now) return "That's in the future. Check the day and finish time.";
            return null;
        }

        static bool ReadNumber(string text, out int number)
        {
            number = 0;
            return text.Trim().Length == 0
                || int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out number);
        }
    }

    /// <summary>Adds up study time in small steps, so pauses are never counted.</summary>
    public sealed class StudyClock
    {
        // A longer gap between ticks means the PC was asleep or its clock was changed: not study time.
        static readonly TimeSpan LongestStep = TimeSpan.FromSeconds(30);

        // One part per calendar day, so studying past midnight counts towards both days.
        readonly List<Session> parts = new List<Session>();
        DateTime last;

        public bool Running { get; private set; }
        public bool Active { get { return Running || parts.Count > 0; } }
        public IEnumerable<Session> Parts { get { return parts; } }
        public TimeSpan Total { get { return new TimeSpan(parts.Sum(p => p.Length.Ticks)); } }

        public void Start(DateTime now)
        {
            last = now;
            Running = true;
        }

        public void Pause(DateTime now)
        {
            Tick(now);
            Running = false;
        }

        public void Tick(DateTime now)
        {
            if (!Running) return;
            TimeSpan step = now - last;
            last = now;
            if (step <= TimeSpan.Zero || step > LongestStep) return;

            if (parts.Count == 0 || parts[parts.Count - 1].Start.Date != now.Date)
                parts.Add(new Session { Start = now });
            parts[parts.Count - 1].Length += step;
        }

        public List<Session> PartsFor(string subject)
        {
            return parts
                .Where(p => p.Length.TotalSeconds >= 1)
                .Select(p => new Session { Start = p.Start, Length = p.Length, Subject = subject })
                .ToList();
        }
    }

    /// <summary>Keeps sessions in sessions.csv, plus a recovery file for the session in progress.</summary>
    public sealed class SessionStore
    {
        const string Header = "start,seconds,subject";

        readonly string file;
        readonly string recovery;
        // Lines edited by hand into something we can't read are kept and written back, not thrown away.
        readonly List<string> unreadable = new List<string>();
        readonly List<Session> sessions;

        public IEnumerable<Session> Sessions { get { return sessions; } }

        public SessionStore(string folder)
        {
            Directory.CreateDirectory(folder);
            file = Path.Combine(folder, "sessions.csv");
            recovery = Path.Combine(folder, "in-progress.csv");
            sessions = Read(file, unreadable);

            // Left behind only if the app or the PC stopped before the session was finished.
            if (File.Exists(recovery))
            {
                Add(Read(recovery, new List<string>()));
                ClearRecovery();
            }
        }

        // Add and Remove write the file first, so a failed save leaves the list in memory unchanged.
        public void Add(IList<Session> added)
        {
            Write(file, unreadable, sessions.Concat(added));
            sessions.AddRange(added);
        }

        public void Remove(Session session)
        {
            Write(file, unreadable, sessions.Where(s => s != session));
            sessions.Remove(session);
        }

        public void SaveRecovery(IEnumerable<Session> parts)
        {
            Write(recovery, new string[0], parts);
        }

        public void ClearRecovery()
        {
            File.Delete(recovery);
        }

        static List<Session> Read(string path, List<string> unreadable)
        {
            var result = new List<Session>();
            if (!File.Exists(path)) return result;

            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var reader = new StreamReader(stream, Encoding.UTF8))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.Trim().Length == 0 || line == Header) continue;
                    Session session = Parse(line);
                    if (session != null) result.Add(session);
                    else unreadable.Add(line);
                }
            }
            return result;
        }

        static Session Parse(string line)
        {
            string[] cells = line.Split(new[] { ',' }, 3);
            DateTime start;
            int seconds;
            if (cells.Length < 3
                || !DateTime.TryParseExact(cells[0], "s", CultureInfo.InvariantCulture, DateTimeStyles.None, out start)
                || !int.TryParse(cells[1], NumberStyles.None, CultureInfo.InvariantCulture, out seconds))
                return null;

            string subject = cells[2];
            if (subject.Length >= 2 && subject[0] == '"' && subject[subject.Length - 1] == '"')
                subject = subject.Substring(1, subject.Length - 2).Replace("\"\"", "\"");
            return new Session { Start = start, Length = TimeSpan.FromSeconds(seconds), Subject = subject };
        }

        static void Write(string path, IEnumerable<string> extraLines, IEnumerable<Session> sessions)
        {
            var lines = new List<string> { Header };
            lines.AddRange(sessions.Select(s => string.Format(CultureInfo.InvariantCulture, "{0:s},{1},\"{2}\"",
                s.Start, (int)s.Length.TotalSeconds, s.Subject.Replace("\"", "\"\""))));
            lines.AddRange(extraLines);

            // Swap in a complete file, so a crash halfway through can't damage the history.
            string temp = path + ".tmp";
            File.WriteAllLines(temp, lines, new UTF8Encoding(true));
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }
    }

    public static class Show
    {
        public static string Clock(TimeSpan t)
        {
            return string.Format("{0}:{1:00}:{2:00}", (int)t.TotalHours, t.Minutes, t.Seconds);
        }

        public static string Length(TimeSpan t)
        {
            if (t.TotalMinutes < 1) return t.Seconds + "s";
            if (t.TotalHours < 1) return t.Minutes + "m";
            return string.Format("{0}h {1}m", (int)t.TotalHours, t.Minutes);
        }
    }
}
