using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Markup;

namespace StudyTimer
{
    static class Ui
    {
        public static Application StartApp()
        {
            return new Application { Resources = Load<ResourceDictionary>("Theme.xaml") };
        }

        public static T Load<T>(string xaml)
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(xaml))
                return (T)XamlReader.Load(stream);
        }

        /// <summary>Runs a file operation. Returns what went wrong, or null if it worked.</summary>
        public static string Try(Action action)
        {
            try { action(); return null; }
            catch (IOException e) { return e.Message; }
            catch (UnauthorizedAccessException e) { return e.Message; }
        }
    }
}
