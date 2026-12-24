using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

[assembly: AssemblyTitle("Study Timer")]
[assembly: AssemblyProduct("Study Timer")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8")]

namespace StudyTimer
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            string folder = Path.GetFullPath(args.Length > 0 ? args[0] : Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "StudyTimer"));

            bool first;
            using (new Mutex(true, "StudyTimer " + folder.ToUpperInvariant().Replace('\\', '/'), out first))
            {
                // Two copies using the same folder would overwrite each other's history.
                if (!first)
                {
                    MessageBox.Show("Study Timer is already open.", "Study Timer");
                    return;
                }

                SessionStore store = null;
                string problem = MainWindow.Try(() => store = new SessionStore(folder));
                if (problem != null)
                {
                    MessageBox.Show("Study Timer couldn't open your study history in " + folder + ".\n\n" + problem,
                        "Study Timer", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
                new Application().Run(new MainWindow(store).Window);
            }
        }
    }

    sealed class HistoryRow
    {
        public Session Session { get; set; }
        public string Subject { get; set; }
        public string When { get; set; }
        public string Length { get; set; }
    }

    sealed class MainWindow
    {
        const int Days = 7;
        const double TallestBar = 72;

        public readonly Window Window;

        readonly SessionStore store;
        StudyClock clock = new StudyClock();
        int shownSeconds;
        DateTime shownDay;

        readonly TextBox subject;
        readonly TextBlock clockText, todayTotal, weekTotal, emptyHistory;
        readonly System.Windows.Shapes.Path highlight;
        readonly ScaleTransform highlightScale;
        readonly Button primary, finish;
        readonly ListBox history;
        readonly Grid[] columns = new Grid[Days];
        readonly Border[] bars = new Border[Days];
        readonly TextBlock[] barLabels = new TextBlock[Days];
        readonly TextBlock[] dayNames = new TextBlock[Days];

        public MainWindow(SessionStore store)
        {
            this.store = store;
            using (Stream xaml = Assembly.GetExecutingAssembly().GetManifestResourceStream("MainWindow.xaml"))
                Window = (Window)XamlReader.Load(xaml);

            subject = Find<TextBox>("Subject");
            clockText = Find<TextBlock>("Clock");
            todayTotal = Find<TextBlock>("TodayTotal");
            weekTotal = Find<TextBlock>("WeekTotal");
            emptyHistory = Find<TextBlock>("EmptyHistory");
            highlight = Find<System.Windows.Shapes.Path>("Highlight");
            highlightScale = Find<ScaleTransform>("HighlightScale");
            primary = Find<Button>("Primary");
            finish = Find<Button>("Finish");
            history = Find<ListBox>("History");

            Session latest = store.Sessions.OrderBy(s => s.Start).LastOrDefault();
            if (latest != null) subject.Text = latest.Subject;

            primary.Click += delegate { StartOrPause(); };
            finish.Click += delegate { FinishSession(); };
            history.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler(DeleteSession));
            Window.Closing += (sender, e) =>
            {
                if (clock.Active && !FinishSession()) e.Cancel = true;
            };

            BuildWeek();
            ShowState();
            ShowHistory();

            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
            timer.Tick += delegate { Tick(); };
            timer.Start();
        }

        T Find<T>(string name) where T : class
        {
            return (T)Window.FindName(name);
        }

        /// <summary>Runs a file operation. Returns what went wrong, or null if it worked.</summary>
        public static string Try(Action action)
        {
            try { action(); return null; }
            catch (IOException e) { return e.Message; }
            catch (UnauthorizedAccessException e) { return e.Message; }
        }

        void StartOrPause()
        {
            if (clock.Running)
            {
                clock.Pause(DateTime.Now);
                SaveRecovery();
            }
            else
            {
                clock.Start(DateTime.Now);
            }
            ShowState();
        }

        /// <summary>Saves the session. If that fails the time stays on the clock, so it can be tried again.</summary>
        bool FinishSession()
        {
            clock.Pause(DateTime.Now);
            ShowState();

            string problem = Try(() => store.Add(clock.PartsFor(subject.Text.Trim())));
            if (problem != null)
            {
                ShowSaveProblem("Your session wasn't saved. It's still on the clock, so you can finish it again.", problem);
                return false;
            }

            Try(store.ClearRecovery);
            clock = new StudyClock();
            ShowState();
            ShowHistory();
            return true;
        }

        void DeleteSession(object sender, RoutedEventArgs e)
        {
            var button = e.OriginalSource as Button;
            var row = button == null ? null : button.DataContext as HistoryRow;
            if (row == null) return;

            var answer = MessageBox.Show(Window,
                "Delete this session?\n\n" + row.Subject + ", " + row.Length + "\n" + row.When + "\n\nThis can't be undone.",
                "Delete session", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
            if (answer != MessageBoxResult.Yes) return;

            string problem = Try(() => store.Remove(row.Session));
            if (problem != null) ShowSaveProblem("The session wasn't deleted.", problem);
            ShowTotals();
            ShowHistory();
        }

        void ShowSaveProblem(string outcome, string problem)
        {
            MessageBox.Show(Window,
                outcome + "\n\nIf sessions.csv is open in another program, such as Excel, close it there first.\n\n" + problem,
                "Study Timer", MessageBoxButton.OK, MessageBoxImage.Error);
        }

        // Only a safety net for crashes and power cuts, so a failure here shouldn't interrupt studying.
        void SaveRecovery()
        {
            Try(() => store.SaveRecovery(clock.PartsFor(subject.Text.Trim())));
        }

        void Tick()
        {
            clock.Tick(DateTime.Now);
            bool newDay = DateTime.Today != shownDay;
            if (!newDay && (int)clock.Total.TotalSeconds == shownSeconds) return;

            ShowTotals();
            if (newDay) ShowHistory();
            if (clock.Running && shownSeconds % 10 == 0) SaveRecovery();
        }

        void ShowState()
        {
            primary.Content = clock.Running ? "Pause" : clock.Active ? "Resume" : "Start";
            primary.IsDefault = !clock.Active; // Enter in the subject box starts, but never pauses by accident.
            finish.IsEnabled = clock.Active;

            highlight.Fill = (Brush)Window.FindResource(clock.Running ? "Highlighter" : "Line");
            double width = clock.Active ? 1 : 0;
            highlightScale.BeginAnimation(ScaleTransform.ScaleXProperty,
                new DoubleAnimation(width, TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation ? 260 : 0))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                });
            ShowTotals();
        }

        void ShowTotals()
        {
            shownSeconds = (int)clock.Total.TotalSeconds;
            shownDay = DateTime.Today;
            clockText.Text = Show.Clock(clock.Total);
            Window.Title = clock.Active
                ? Show.Clock(clock.Total) + (clock.Running ? "" : " (paused)") + " - Study Timer"
                : "Study Timer";

            var totals = new TimeSpan[Days];
            foreach (Session s in store.Sessions.Concat(clock.Parts))
            {
                int day = Days - 1 - (shownDay - s.Start.Date).Days;
                if (day >= 0 && day < Days) totals[day] += s.Length;
            }

            todayTotal.Text = Show.Length(totals[Days - 1]);
            weekTotal.Text = Show.Length(new TimeSpan(totals.Sum(t => t.Ticks)));

            TimeSpan longest = totals.Max();
            // Bars fill the chart from one hour up, so a two-minute day doesn't look like a big one.
            double scale = TallestBar / Math.Max(longest.TotalHours, 1);
            for (int i = 0; i < Days; i++)
            {
                DateTime date = shownDay.AddDays(i - Days + 1);
                bool any = totals[i] > TimeSpan.Zero;
                bars[i].Height = any ? Math.Max(totals[i].TotalHours * scale, 3) : 0;
                barLabels[i].Text = any && i == Array.IndexOf(totals, longest) ? Show.Length(totals[i]) : "";
                dayNames[i].Text = date.ToString("ddd");
                string summary = date.ToString("dddd d MMMM") + ": " + (any ? Show.Length(totals[i]) : "no study time");
                columns[i].ToolTip = summary;
                AutomationProperties.SetName(dayNames[i], summary);
            }
        }

        void ShowHistory()
        {
            var rows = store.Sessions.OrderByDescending(s => s.Start).Select(s => new HistoryRow
            {
                Session = s,
                Subject = s.Subject.Length > 0 ? s.Subject : "No subject",
                When = DayName(s.Start) + ", " + s.Start.ToString("t"),
                Length = Show.Length(s.Length)
            }).ToList();
            history.ItemsSource = rows;
            emptyHistory.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        static string DayName(DateTime when)
        {
            int ago = (DateTime.Today - when.Date).Days;
            if (ago == 0) return "Today";
            if (ago == 1) return "Yesterday";
            return when.ToString(when.Year == DateTime.Today.Year ? "ddd d MMM" : "d MMM yyyy");
        }

        void BuildWeek()
        {
            var week = Find<UniformGrid>("Week");
            for (int i = 0; i < Days; i++)
            {
                bool today = i == Days - 1;
                bars[i] = new Border
                {
                    Width = 24,
                    CornerRadius = new CornerRadius(4, 4, 0, 0),
                    Background = (Brush)Window.FindResource(today ? "Ink" : "PastDay")
                };
                barLabels[i] = new TextBlock
                {
                    FontSize = 12,
                    Margin = new Thickness(0, 0, 0, 3),
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                dayNames[i] = new TextBlock
                {
                    FontSize = 12,
                    Margin = new Thickness(0, 5, 0, 0),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    FontWeight = today ? FontWeights.SemiBold : FontWeights.Normal,
                    Foreground = (Brush)Window.FindResource(today ? "Ink" : "Muted")
                };

                var bar = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom };
                bar.Children.Add(barLabels[i]);
                bar.Children.Add(bars[i]);
                var baseline = new Border
                {
                    Height = TallestBar + 20,
                    BorderThickness = new Thickness(0, 0, 0, 1),
                    BorderBrush = (Brush)Window.FindResource("Line"),
                    Child = bar
                };
                var column = new StackPanel();
                column.Children.Add(baseline);
                column.Children.Add(dayNames[i]);

                // Transparent, not empty, so the tooltip works over the whole column and not just the bar.
                columns[i] = new Grid { Background = Brushes.Transparent };
                columns[i].Children.Add(column);
                week.Children.Add(columns[i]);
            }
        }
    }
}
