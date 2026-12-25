using System;
using System.IO;
using System.Runtime.InteropServices;

namespace StudyTimer
{
    /// <summary>
    /// Turns on Windows' Do not disturb and puts it back afterwards. Windows only offers a documented way to apps that
    /// Microsoft has approved, so this uses the internal switch behind Windows' own button. A future version of Windows
    /// may remove it, so any failure just means the feature isn't available.
    /// </summary>
    public sealed class DoNotDisturb
    {
        public const string Off = "Microsoft.QuietHoursProfile.Unrestricted";
        public const string On = "Microsoft.QuietHoursProfile.PriorityOnly";

        readonly string marker; // This file exists while Do not disturb is on because of us.
        readonly Func<string> read;
        readonly Action<string> write;

        public bool Available { get; private set; }

        public DoNotDisturb(string folder)
            : this(folder, () => Windows().GetUserSelectedProfile(), profile => Windows().SetUserSelectedProfile(profile)) { }

        public DoNotDisturb(string folder, Func<string> read, Action<string> write)
        {
            marker = Path.Combine(folder, "do-not-disturb-on");
            this.read = read;
            this.write = write;
            Available = Try(() => read());
            Set(false); // Left on only if the app or the PC stopped while the timer was running.
        }

        public void Set(bool on)
        {
            if (Available) Try(() => { if (on) TurnOn(); else TurnOff(); });
        }

        void TurnOn()
        {
            if (read() != Off) return; // You already turned it on yourself, so it isn't ours to turn off later.
            File.WriteAllText(marker, ""); // First, so that it can always be undone.
            write(On);
        }

        void TurnOff()
        {
            if (!File.Exists(marker)) return;
            if (read() == On) write(Off);
            File.Delete(marker);
        }

        static bool Try(Action action)
        {
            try { action(); return true; }
            catch (Exception) { return false; } // Undocumented, so there is no list of what it can throw.
        }

        static IQuietHoursSettings Windows()
        {
            return (IQuietHoursSettings)new QuietHoursSettings();
        }

        [ComImport, Guid("F53321FA-34F8-4B7F-B9A3-361877CB94CF")]
        class QuietHoursSettings { }

        // Only the first two methods, in this order. Interface worked out by Rafael Rivera:
        // https://gist.github.com/riverar/085d98ffb1343e92225a10817109b2e3
        [ComImport, Guid("6BFF4732-81EC-4FFB-AE67-B6C1BC29631F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IQuietHoursSettings
        {
            [return: MarshalAs(UnmanagedType.LPWStr)] string GetUserSelectedProfile();
            void SetUserSelectedProfile([MarshalAs(UnmanagedType.LPWStr)] string profile);
        }
    }
}
