using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using Microsoft.Win32;

namespace StudyTimer
{
    /// <summary>Puts Study Timer on this PC for the current user only, so it never needs an administrator.</summary>
    public sealed class Installer
    {
        public string Folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", Product.Name);
        public string StartMenu = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        public string Desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        public string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\StudyTimer";

        public string App { get { return Path.Combine(Folder, "StudyTimer.exe"); } }
        public string Uninstaller { get { return Path.Combine(Folder, "Uninstall.exe"); } }
        public string StartMenuLink { get { return Path.Combine(StartMenu, Product.Name + ".lnk"); } }
        public string DesktopLink { get { return Path.Combine(Desktop, Product.Name + ".lnk"); } }

        /// <summary>Installs or updates. A shortcut that isn't wanted is removed if an earlier install made it.</summary>
        public void Install(Stream app, string setupProgram, bool startMenu, bool desktop)
        {
            Directory.CreateDirectory(Folder);
            using (var target = new FileStream(App, FileMode.Create, FileAccess.Write)) app.CopyTo(target);
            File.Copy(setupProgram, Uninstaller, true);

            SetLink(StartMenuLink, startMenu);
            SetLink(DesktopLink, desktop);

            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(UninstallKey))
            {
                key.SetValue("DisplayName", Product.Name);
                key.SetValue("DisplayVersion", Product.Version);
                key.SetValue("DisplayIcon", App);
                key.SetValue("Publisher", "Piziota");
                key.SetValue("InstallLocation", Folder);
                key.SetValue("UninstallString", "\"" + Uninstaller + "\" /uninstall");
                key.SetValue("NoModify", 1);
                key.SetValue("NoRepair", 1);
            }
        }

        /// <summary>Removes everything except the study history and the uninstaller, which is still running.</summary>
        public void Uninstall()
        {
            File.Delete(App); // First, because it fails while the app is open, and then nothing has changed yet.
            File.Delete(StartMenuLink);
            File.Delete(DesktopLink);
            Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false);
        }

        void SetLink(string path, bool wanted)
        {
            if (!wanted)
            {
                File.Delete(path);
                return;
            }

            var link = (IShellLink)new ShellLink();
            link.SetPath(App);
            link.SetDescription("Track how long you study");

            var key = new PropertyKey { Set = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), Id = 5 }; // AppUserModel.ID
            var value = new PropVariant { Type = 31, Text = Marshal.StringToCoTaskMemUni(Product.AppId) }; // VT_LPWSTR
            try
            {
                var store = (IPropertyStore)link;
                store.SetValue(ref key, ref value);
                store.Commit();
            }
            finally
            {
                Marshal.FreeCoTaskMem(value.Text);
            }
            ((IPersistFile)link).Save(path, true);
        }

        [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
        class ShellLink { }

        // Methods must stay in this order to match Windows' own definition. The underscored ones aren't used.
        [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellLink
        {
            void _GetPath(); void _GetIDList(); void _SetIDList(); void _GetDescription();
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
            void _GetWorkingDirectory(); void _SetWorkingDirectory(); void _GetArguments(); void _SetArguments();
            void _GetHotkey(); void _SetHotkey(); void _GetShowCmd(); void _SetShowCmd();
            void _GetIconLocation(); void _SetIconLocation(); void _SetRelativePath(); void _Resolve();
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
        }

        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPropertyStore
        {
            void _GetCount(); void _GetAt(); void _GetValue();
            void SetValue(ref PropertyKey key, ref PropVariant value);
            void Commit();
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        struct PropertyKey { public Guid Set; public int Id; }

        [StructLayout(LayoutKind.Explicit, Size = 24)]
        struct PropVariant { [FieldOffset(0)] public ushort Type; [FieldOffset(8)] public IntPtr Text; }
    }
}
