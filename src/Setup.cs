using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

[assembly: AssemblyTitle("Study Timer Setup")]

namespace StudyTimer
{
    static class SetupProgram
    {
        [STAThread]
        static void Main(string[] args)
        {
            var installer = new Installer();
            if (args.Contains("/uninstall")) Uninstall(installer);
            else Ui.StartApp().Run(SetupWindow(installer));
        }

        public static Window SetupWindow(Installer installer)
        {
            var window = Ui.Load<Window>("Setup.xaml");
            var startMenu = (CheckBox)window.FindName("StartMenu");
            var desktop = (CheckBox)window.FindName("Desktop");
            var taskbar = (CheckBox)window.FindName("Taskbar");

            using (Stream icon = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"))
                ((Image)window.FindName("Logo")).Source = BitmapDecoder.Create(
                    icon, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames.OrderBy(f => f.PixelWidth).Last();

            // When updating, start from the choices made last time.
            if (File.Exists(installer.App))
            {
                startMenu.IsChecked = File.Exists(installer.StartMenuLink);
                desktop.IsChecked = File.Exists(installer.DesktopLink);
                taskbar.IsChecked = false;
            }

            // Windows only pins apps that are in the Start menu.
            taskbar.Checked += delegate { startMenu.IsChecked = true; };
            startMenu.Unchecked += delegate { taskbar.IsChecked = false; };

            ((Button)window.FindName("Install")).Click += delegate
            {
                string problem = Ui.Try(() =>
                {
                    using (Stream app = Assembly.GetExecutingAssembly().GetManifestResourceStream("StudyTimer.exe"))
                        installer.Install(app, Assembly.GetExecutingAssembly().Location,
                            startMenu.IsChecked == true, desktop.IsChecked == true);
                });
                if (problem != null)
                {
                    MessageBox.Show(window, "Study Timer wasn't installed.\n\nIf it's open, close it and try again.\n\n" + problem,
                        "Study Timer Setup", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
                Process.Start(installer.App, taskbar.IsChecked == true ? "/pin" : "");
                window.Close();
            };
            return window;
        }

        public static void Uninstall(Installer installer)
        {
            if (MessageBox.Show("Remove Study Timer from this PC?\n\nYour study history will be kept.", "Remove Study Timer",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

            string problem = Ui.Try(installer.Uninstall);
            if (problem != null)
            {
                MessageBox.Show("Study Timer wasn't removed.\n\nIf it's open, close it and try again.\n\n" + problem,
                    "Remove Study Timer", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            MessageBox.Show("Study Timer was removed.\n\nIf its icon is still on the taskbar, right-click it and choose Unpin from taskbar.",
                "Remove Study Timer");
            // A running program can't delete itself. rmdir without /s leaves the folder alone if you keep files in it.
            Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 >nul & del \"" + installer.Uninstaller
                + "\" & rmdir \"" + installer.Folder + "\"")
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                WorkingDirectory = Path.GetTempPath()
            });
        }
    }
}
