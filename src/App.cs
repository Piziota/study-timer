using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Windows.Foundation;
using Windows.UI.Shell;

[assembly: AssemblyTitle("Study Timer")]

namespace StudyTimer
{
    static class Program
    {
        const string PinRequest = "/pin"; // Passed by the installer when "Taskbar" was ticked.

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SetCurrentProcessExplicitAppUserModelID(string id);

        [STAThread]
        static void Main(string[] args)
        {
            SetCurrentProcessExplicitAppUserModelID(Product.AppId);
            string folder = Path.GetFullPath(args.FirstOrDefault(a => a != PinRequest) ?? Path.Combine(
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
                string problem = Ui.Try(() => store = new SessionStore(folder));
                if (problem != null)
                {
                    MessageBox.Show("Study Timer couldn't open your study history in " + folder + ".\n\n" + problem,
                        "Study Timer", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
                Application app = Ui.StartApp();
                var main = new MainWindow(store, folder);
                if (args.Contains(PinRequest)) main.AskToPin();
                app.Run(main.Window);
            }
        }
    }

    sealed class HistoryRow
    {
        public Session Session { get; set; }
        public string Heading { get; set; }
        public string Detail { get; set; }
        public string Length { get; set; }
    }

    sealed class MainWindow
    {
        const int Days = 7;
        const double TallestBar = 60;

        public readonly Window Window;

        readonly SessionStore store;
        readonly DoNotDisturb doNotDisturb;
        readonly string allowNotifications; // This file exists when "Do not disturb" is unticked.
        StudyClock clock = new StudyClock();
        int shownSeconds;
        DateTime shownDay;

        readonly TextBox subject, title;
        readonly TextBlock clockText, todayTotal, weekTotal, emptyHistory;
        readonly System.Windows.Shapes.Path highlight;
        readonly ScaleTransform highlightScale;
        readonly Button primary, finish;
        readonly CheckBox quiet;
        readonly ListBox history;
        readonly Grid[] columns = new Grid[Days];
        readonly Border[] bars = new Border[Days];
        readonly TextBlock[] barLabels = new TextBlock[Days];
        readonly TextBlock[] dayNames = new TextBlock[Days];

        public MainWindow(SessionStore store, string folder)
        {
            this.store = store;
            Window = Ui.Load<Window>("MainWindow.xaml");
            // Laptops with a small or enlarged screen have less room than the window would like.
            Window.MinHeight = Math.Min(Window.MinHeight, SystemParameters.WorkArea.Height);
            Window.Height = Math.Min(Window.Height, SystemParameters.WorkArea.Height);

            subject = Find<TextBox>("Subject");
            title = Find<TextBox>("SessionTitle");
            clockText = Find<TextBlock>("Clock");
            todayTotal = Find<TextBlock>("TodayTotal");
            weekTotal = Find<TextBlock>("WeekTotal");
            emptyHistory = Find<TextBlock>("EmptyHistory");
            highlight = Find<System.Windows.Shapes.Path>("Highlight");
            highlightScale = Find<ScaleTransform>("HighlightScale");
            primary = Find<Button>("Primary");
            finish = Find<Button>("Finish");
            quiet = Find<CheckBox>("Quiet");
            history = Find<ListBox>("History");

            Session latest = store.Sessions.OrderBy(s => s.Start).LastOrDefault();
            if (latest != null) subject.Text = latest.Subject;

            doNotDisturb = new DoNotDisturb(folder);
            allowNotifications = Path.Combine(folder, "allow-notifications");
            quiet.IsChecked = !File.Exists(allowNotifications);
            quiet.Visibility = doNotDisturb.Available ? Visibility.Visible : Visibility.Collapsed;
            // Not Click, which screen readers don't trigger.
            quiet.Checked += delegate { QuietChanged(); };
            quiet.Unchecked += delegate { QuietChanged(); };

            primary.Click += delegate { StartOrPause(); };
            finish.Click += delegate { FinishSession(); };
            Find<Button>("AddMissed").Click += delegate { AddMissedTime(); };
            history.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler(RowButtonClicked));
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

        void QuietChanged()
        {
            doNotDisturb.Set(clock.Running && quiet.IsChecked == true);
            Ui.Try(() =>
            {
                if (quiet.IsChecked == true) File.Delete(allowNotifications);
                else File.WriteAllText(allowNotifications, "");
            });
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

            string problem = Ui.Try(() => store.Add(clock.PartsFor(subject.Text.Trim(), title.Text.Trim())));
            if (problem != null)
            {
                ShowSaveProblem("Your session wasn't saved. It's still on the clock, so you can finish it again.", problem);
                return false;
            }

            Ui.Try(store.ClearRecovery);
            clock = new StudyClock();
            title.Text = ""; // The next session is probably the same subject, but not the same work.
            ShowState();
            ShowHistory();
            return true;
        }

        void RowButtonClicked(object sender, RoutedEventArgs e)
        {
            var button = e.OriginalSource as Button;
            var row = button == null ? null : button.DataContext as HistoryRow;
            if (row == null) return;
            if (button.Name == "EditRow") EditSession(row);
            else DeleteSession(row);
        }

        void EditSession(HistoryRow row)
        {
            var dialog = Ui.Load<Window>("EditSession.xaml");
            dialog.Owner = Window;
            var newTitle = (TextBox)dialog.FindName("EditTitle");
            var newSubject = (TextBox)dialog.FindName("EditSubject");
            ((TextBlock)dialog.FindName("Which")).Text = DayName(row.Session.Start) + ", " + row.Session.Start.ToString("t")
                + " \u00b7 " + row.Length;
            newTitle.Text = row.Session.Title;
            newSubject.Text = row.Session.Subject;
            newTitle.SelectAll();

            ((Button)dialog.FindName("Save")).Click += delegate
            {
                string problem = Ui.Try(() => store.Describe(row.Session, newSubject.Text.Trim(), newTitle.Text.Trim()));
                if (problem != null) ShowSaveProblem("The change wasn't saved.", problem);
                else dialog.Close();
            };
            dialog.ShowDialog();
            ShowHistory();
        }

        void DeleteSession(HistoryRow row)
        {
            var answer = MessageBox.Show(Window,
                "Delete this session?\n\n" + row.Heading + ", " + row.Length + "\n" + row.Detail + "\n\nThis can't be undone.",
                "Delete session", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
            if (answer != MessageBoxResult.Yes) return;

            string problem = Ui.Try(() => store.Remove(row.Session));
            if (problem != null) ShowSaveProblem("The session wasn't deleted.", problem);
            ShowTotals();
            ShowHistory();
        }

        void AddMissedTime()
        {
            var dialog = Ui.Load<Window>("AddTime.xaml");
            dialog.Owner = Window;
            var hours = (TextBox)dialog.FindName("Hours");
            var minutes = (TextBox)dialog.FindName("Minutes");
            var day = (DatePicker)dialog.FindName("Day");
            var finishedAt = (TextBox)dialog.FindName("FinishedAt");
            var missedSubject = (TextBox)dialog.FindName("MissedSubject");
            var missedTitle = (TextBox)dialog.FindName("MissedTitle");

            // With the timer already going, the missed time came before it. Otherwise it ended just now.
            Session current = clock.Parts.FirstOrDefault();
            DateTime end = current == null ? DateTime.Now : current.Start;
            day.SelectedDate = end.Date;
            finishedAt.Text = end.ToString("t");
            missedSubject.Text = subject.Text;

            ((Button)dialog.FindName("Add")).Click += delegate
            {
                TimeSpan length;
                string mistake = MissedTime.Read(hours.Text, minutes.Text, day.SelectedDate, finishedAt.Text,
                    DateTime.Now, out end, out length);
                ((TextBlock)dialog.FindName("Problem")).Text = mistake ?? "";
                if (mistake != null) return;

                string problem = Ui.Try(() => store.Add(
                    Session.EndingAt(end, length, missedSubject.Text.Trim(), missedTitle.Text.Trim())));
                if (problem != null) ShowSaveProblem("The time wasn't added.", problem);
                else dialog.Close();
            };
            dialog.ShowDialog();
            ShowTotals();
            ShowHistory();
        }

        /// <summary>
        /// Asks Windows to pin the app, which Windows then confirms with you. Only the app itself may ask, and only while
        /// it is in front. For a few seconds after installing, Windows refuses or fails, so it is asked again.
        /// </summary>
        public void AskToPin()
        {
            int tries = 0;
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            Action failed = () =>
            {
                if (++tries < 15) timer.Start();
                else ShowHowToPin();
            };
            timer.Tick += delegate
            {
                if (!Window.IsActive) return;
                timer.Stop();
                try { RequestPin(failed); }
                catch (Exception) { failed(); } // Older versions of Windows fail here in several different ways.
            };
            timer.Start();
        }

        void RequestPin(Action failed)
        {
            TaskbarManager taskbar = TaskbarManager.GetDefault();
            if (!taskbar.IsPinningAllowed)
            {
                failed();
                return;
            }
            // Answering No is not a failure, so it isn't asked again.
            taskbar.RequestPinCurrentAppAsync().Completed = (request, status) =>
            {
                if (status == AsyncStatus.Error) Window.Dispatcher.BeginInvoke(failed);
            };
        }

        void ShowHowToPin()
        {
            MessageBox.Show(Window, "Windows didn't let Study Timer add itself to the taskbar.\n\n"
                + "To add it yourself, right-click the Study Timer icon on the taskbar and choose Pin to taskbar.", "Study Timer");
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
            Ui.Try(() => store.SaveRecovery(clock.PartsFor(subject.Text.Trim(), title.Text.Trim())));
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
            doNotDisturb.Set(clock.Running && quiet.IsChecked == true);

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
            var rows = store.Sessions.OrderByDescending(s => s.Start).Select(s =>
            {
                string when = DayName(s.Start) + ", " + s.Start.ToString("t");
                bool both = s.Title.Length > 0 && s.Subject.Length > 0;
                return new HistoryRow
                {
                    Session = s,
                    Heading = s.Title.Length > 0 ? s.Title : s.Subject.Length > 0 ? s.Subject : "No subject",
                    Detail = both ? s.Subject + " \u00b7 " + when : when,
                    Length = Show.Length(s.Length)
                };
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
